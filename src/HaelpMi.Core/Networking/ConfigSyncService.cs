using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using HaelpMi.Core.Diagnostics;
using HaelpMi.Core.Konfiguration;
using HaelpMi.Core.Models;
using HaelpMi.Core.Networking.Protocol;
using HaelpMi.Core.Storage;

namespace HaelpMi.Core.Networking;

/// <summary>
/// Config-Sync hot-reload (Teil 2, Abschnitt 10): "Speichern + Verbreiten automatisch
/// bei Blur eines gültig ausgefüllten Pflichtfelds, kein Save-Button." An Admin-
/// Dashboard calls <see cref="PublishAsync"/> after every such field commit; every
/// device (Admin and User role alike) listens for the resulting UDP announce and, if it
/// carries a newer <see cref="SharedConfig.ConfigVersion"/> than what's already applied,
/// pulls the full config directly from the announcing device over TCP and hot-reloads
/// it in-process - never a parallel-instance swap, that mechanism is reserved for
/// program updates (Abschnitt 11).
/// </summary>
public sealed class ConfigSyncService : IAsyncDisposable
{
    private readonly Func<LiveIdentity> _identityProvider;
    private readonly Func<List<DeviceEntry>> _deviceListProvider;
    private readonly SharedConfigStore _configStore = new();
    private readonly ConfigHistoryStore _historyStore = new();
    private readonly SettingsStore _settingsStore = new();
    private readonly DeviceStore _deviceStore = new();
    private readonly RemovedDeviceStore _removedDeviceStore = new();
    private readonly Action<string>? _audit;
    private readonly SemaphoreSlim _applyLock = new(1, 1);

    private UdpClient? _udpSocket;
    private TcpListener? _tcpListener;
    private CancellationTokenSource? _cts;
    private Task? _udpReceiveLoop;
    private Task? _tcpAcceptLoop;

    /// <summary>Raised after a newer config has been pulled and applied - callers should re-register hotkeys, refresh UI, etc.</summary>
    public event EventHandler<SharedConfig>? ConfigApplied;

    /// <summary>
    /// Die gerade gespeicherten eigenen Einstellungen (Config-Version, Raum, Signalton), direkt vor <see cref="ConfigApplied"/>.
    /// Wer Einstellungen im Speicher hält, übernimmt sie hier; sonst meldet das Gerät weiter die alte Config-Version,
    /// und ein neues Gerät holt sich die Config nicht von ihm.
    /// </summary>
    public event EventHandler<OwnSettings>? SettingsApplied;

    /// <summary>Der signierte Gerätestatus nennt eine Deaktivierung für dieses Gerät, direkt nach <see cref="SettingsApplied"/>.</summary>
    public event EventHandler<OwnLicenseOverrideInfo>? OwnLicenseOverrideObserved;

    /// <summary>Der signierte Gerätestatus nennt „deinstalliert“ oder „gelöscht“ für dieses Gerät.</summary>
    public event EventHandler<OwnDeviceRemovedInfo>? OwnDeviceRemovedObserved;

    public ConfigSyncService(Func<LiveIdentity> identityProvider, Func<List<DeviceEntry>> deviceListProvider, Action<string>? audit = null)
    {
        _identityProvider = identityProvider;
        _deviceListProvider = deviceListProvider;
        _audit = audit;
    }

    // tcpPort-Override (06.08.2026) nur für Tests gedacht - ein Fixport ohne Override
    // ließe sich nicht kollisionsfrei testen (Konflikt mit einem echten, auf demselben
    // Entwicklungsrechner laufenden Agent), gleiches Muster wie beim port-Parameter der
    // drei Geschwisterklassen (AlarmTcpListener/AlarmFeedbackChannel/EditLockService).
    public void Start(int? tcpPort = null)
    {
        if (_udpSocket is not null)
        {
            return;
        }

        var resolvedTcpPort = tcpPort ?? AppConstants.ConfigSyncTcpPort;

        _udpSocket = new UdpClient { EnableBroadcast = true };
        _udpSocket.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        _udpSocket.Client.Bind(new IPEndPoint(IPAddress.Any, AppConstants.ConfigSyncUdpPort));

        _cts = new CancellationTokenSource();
        _udpReceiveLoop = UdpReceiveLoopAsync(_udpSocket, _cts.Token);

        try
        {
            _tcpListener = new TcpListener(IPAddress.Any, resolvedTcpPort);
            _tcpListener.Start();
            _tcpAcceptLoop = TcpAcceptLoopAsync(_tcpListener, _cts.Token);
        }
        catch (SocketException ex)
        {
            // Entdeckt 04.08.2026 ("Dashboard startet nicht", zweite Ursache nach dem
            // DeviceId-Fund): der Agent-Prozess läuft praktisch immer schon (Autostart) und
            // hält diesen TCP-Port bereits für DIESELBE Geräte-ID. Ein zweiter
            // ConfigSyncService im selben Config.exe-Prozess (Admin-Dashboard) kann ihn
            // dann nicht zusätzlich belegen - TcpListener kennt (anders als der UDP-Socket
            // oben) kein Mehrfach-Binden. Das ist kein Fehlerfall: der bereits laufende
            // Agent bedient eingehende Config-Pull-Anfragen für dieses Gerät schon; Senden
            // (AnnounceAsync/PublishAsync) läuft unabhängig über den UDP-Socket weiter.
            _tcpListener = null;
            if (PortBindung.AntwortetLokal(resolvedTcpPort, TimeSpan.FromMilliseconds(500)))
            {
                PortBindung.MeldeBelegtMitPrimary("Konfigurationsabgleich", resolvedTcpPort, ex.SocketErrorCode);
            }
            else
            {
                PortBindung.MeldeBelegtOhneAntwort("Konfigurationsabgleich", resolvedTcpPort, ex.SocketErrorCode, 1);
            }

            _audit?.Invoke($"configsync: lokaler TCP-Port {resolvedTcpPort} bereits belegt (vermutlich durch den laufenden Agent) - dieser Prozess sendet weiterhin, nimmt aber keine eingehenden Pull-Anfragen an: {ex.Message}");
        }
    }

    /// <summary>
    /// Applies <paramref name="mutate"/> to a working copy of the current config, saves
    /// it, records a history entry (for Undo), and broadcasts the version bump. Only
    /// ever called from an Admin-Dashboard - a User-role device has no path that calls this.
    /// </summary>
    public async Task<SharedConfig> PublishAsync(
        Func<SharedConfig, SharedConfig> mutate,
        EditScopeKind scopeKind,
        Guid scopeId,
        string fieldPath,
        string? oldValueDisplay,
        string? newValueDisplay,
        CancellationToken ct = default,
        Guid? revertsEntryId = null)
    {
        var updated = Speichere(mutate, out var previousSnapshotJson, out var epoche);

        var identity = _identityProvider();
        var history = _historyStore.Load();
        ConfigHistoryStore.Append(history, new ConfigHistoryEntry
        {
            ScopeKind = scopeKind,
            ScopeId = scopeId,
            ChangedAtUtc = DateTimeOffset.UtcNow,
            ChangedByUser = identity.User,
            ChangedByDeviceId = identity.DeviceId,
            FieldPath = fieldPath,
            OldValue = oldValueDisplay,
            NewValue = newValueDisplay,
            ResultingConfigVersion = updated.ConfigVersion,
            PreviousConfigSnapshotJson = previousSnapshotJson,
            RevertsEntryId = revertsEntryId,
        });
        _historyStore.Save(history);

        ApplyToSelf(updated, epoche);
        await AnnounceAsync(updated.ConfigVersion, epoche, ct);

        return updated;
    }

    /// <summary>
    /// Zulassen, Sperren, Wieder-Zulassen oder „Neues Gerät zulassen“: ändert Verzeichnis und Sperre, hängt den Protokolleintrag an
    /// und signiert beides in einem Schritt. Gelingt es nicht, ändert sich nichts; der Versuch steht dann im lokalen Audit-Log und
    /// im Betriebs-Log (nicht im signierten Protokoll, denn es gibt keine Signatur, die ihn tragen könnte).
    /// </summary>
    /// <exception cref="GeraeteZulassungException">Die Anfrage ist nicht zulässig.</exception>
    /// <exception cref="System.Security.Cryptography.CryptographicException">Dieser PC darf nicht signieren; der Text nennt den Lösungsweg.</exception>
    public async Task<SharedConfig> PublishDeviceApprovalAsync(GeraeteZulassungAnfrage anfrage, CancellationToken ct = default)
    {
        // Wer handelt, bestimmt dieser PC, nicht der Aufrufer: sonst ließen sich Akteur und Selbstzulassungs-Sperre vortäuschen.
        var identity = _identityProvider();
        anfrage = anfrage with { AdminGeraeteId = identity.DeviceId, AdminGeraetename = identity.ComputerName, AdminBenutzer = string.Empty };
        try
        {
            return await PublishDeviceDataAsync(c => GeraeteZulassung.Anwenden(c, anfrage, DateTimeOffset.UtcNow), ct);
        }
        catch (Exception ex) when (ex is GeraeteZulassungException or CryptographicException)
        {
            var grund = ex.GetType().Name;
            _audit?.Invoke($"geraetezulassung fehlgeschlagen aktion={anfrage.Aktion} geraet={anfrage.GeraeteId} admin={anfrage.AdminGeraeteId} grund={grund}");
            BetriebsLog.Warnung("Konfiguration", $"Geräteaktion {anfrage.Aktion} nicht ausgeführt ({grund}).", ex, anfrage.GeraeteId.ToString());
            throw;
        }
    }

    /// <summary>
    /// Wie <see cref="PublishAsync"/>, aber ohne Eintrag in der Änderungshistorie: für Gerätestatus und Geräteverzeichnis, die
    /// keiner Gruppe und keinem Alarm-Profil gehören.
    /// </summary>
    /// <exception cref="System.Security.Cryptography.CryptographicException">
    /// Dieser PC darf nicht signieren; der Text nennt den Lösungsweg.
    /// </exception>
    public async Task<SharedConfig> PublishDeviceDataAsync(Func<SharedConfig, SharedConfig> mutate, CancellationToken ct = default)
    {
        var updated = Speichere(mutate, out _, out var epoche);
        ApplyToSelf(updated, epoche);
        await AnnounceAsync(updated.ConfigVersion, epoche, ct);
        return updated;
    }

    /// <summary>
    /// Ob die nächste Veröffentlichung eine bisher unsignierte Konfiguration zum ersten Mal signiert. Das geschieht auf einem PC mit
    /// Admin-Schlüssel still und mit Eintrag im Änderungsprotokoll (<see cref="ErsteSignaturKonfiguration"/>).
    /// </summary>
    public static bool ErsteSignaturAusstehend => KonfigurationsVertrauen.Aktuell is not null && !SharedConfigStore.HatSignierte;

    /// <summary>
    /// Die bisher unsignierte Konfiguration, die die nächste Veröffentlichung zum ersten Mal signiert; <c>null</c>, wenn nichts
    /// zu übernehmen ist (schon signiert, keine Kundenwurzel oder nichts Eigenes enthalten).
    /// </summary>
    public static SharedConfig? ErsteSignaturKonfiguration()
    {
        if (!ErsteSignaturAusstehend)
        {
            return null;
        }

        var alt = JsonFileStore.Load<SharedConfig>(AppPaths.SharedConfigFilePath);
        if (alt is null)
        {
            return null;
        }

        var gruppen = alt.DeviceGroups.Count(g => g.Id != AppConstants.AllDevicesGroupId);
        var inhalt = gruppen + alt.AlarmProfiles.Count + alt.DeviceAssignments.Count + alt.DeviceStatus.Count + alt.DeviceDirectory.Count;
        return inhalt == 0 ? null : alt;
    }

    private void ProtokolliereErsteSignatur(SharedConfig alt, int neueVersion)
    {
        var identity = _identityProvider();
        var history = _historyStore.Load();
        ConfigHistoryStore.Append(history, new ConfigHistoryEntry
        {
            ScopeKind = EditScopeKind.UpdateRollout,
            ScopeId = Guid.Empty,
            ChangedAtUtc = DateTimeOffset.UtcNow,
            ChangedByUser = identity.User,
            ChangedByDeviceId = identity.DeviceId,
            FieldPath = "Vorhandene Einstellungen übernommen",
            NewValue = $"{alt.DeviceGroups.Count(g => g.Id != AppConstants.AllDevicesGroupId)} Gruppen, {alt.AlarmProfiles.Count} Alarmarten, {alt.DeviceAssignments.Count} Zuordnungen",
            ResultingConfigVersion = neueVersion,
            PreviousConfigSnapshotJson = string.Empty,
        });
        _historyStore.Save(history);
    }

    private SharedConfig Speichere(Func<SharedConfig, SharedConfig> mutate, out string previousSnapshotJson, out long epoche)
    {
        var vertrauen = KonfigurationsVertrauen.Aktuell;
        var erstUebernahme = vertrauen is null ? null : ErsteSignaturKonfiguration();

        epoche = 0;
        var bekannt = vertrauen is null ? null : _configStore.LadeSigniert();
        var current = _configStore.LoadOrCreate();
        previousSnapshotJson = System.Text.Json.JsonSerializer.Serialize(current);

        var updated = mutate(current);
        GeraeteZulassung.PruefeProtokollpflicht(System.Text.Json.JsonSerializer.Deserialize<SharedConfig>(previousSnapshotJson)!, updated);
        var hoechster = Math.Max(current.ConfigVersion, bekannt?.Stand.Zaehler ?? 0);
        if (hoechster >= int.MaxValue - 1)
        {
            throw new CryptographicException("Der Konfigurationszähler ist ausgeschöpft. Bitte den Support kontaktieren.");
        }

        updated.ConfigVersion = (int)hoechster + 1;
        if (vertrauen is null)
        {
            _configStore.Save(updated);
        }
        else
        {
            var signiert = vertrauen.Signiere(updated, DateTimeOffset.UtcNow, bekannt);
            _configStore.Speichere(signiert);
            epoche = signiert.Stand.Epoche;
            if (erstUebernahme is not null)
            {
                ProtokolliereErsteSignatur(erstUebernahme, updated.ConfigVersion);
            }
        }

        return updated;
    }

    /// <summary>
    /// Nimmt die letzte noch nicht zurückgenommene Änderung an genau dieser Gruppe bzw. diesem Alarm-Profil zurück. Alles andere
    /// bleibt auf dem aktuellen Stand, auch wenn es später geändert wurde.
    /// </summary>
    public async Task<bool> UndoLastChangeAsync(EditScopeKind scopeKind, Guid scopeId, CancellationToken ct = default)
    {
        var history = _historyStore.Load();
        var reverted = history.Where(e => e.RevertsEntryId is not null).Select(e => e.RevertsEntryId!.Value).ToHashSet();
        var lastForScope = ConfigHistoryStore.ForScope(history, scopeKind, scopeId)
            .FirstOrDefault(e => e.RevertsEntryId is null && !reverted.Contains(e.Id));
        if (lastForScope is null || string.IsNullOrEmpty(lastForScope.PreviousConfigSnapshotJson))
        {
            return false;
        }

        var before = System.Text.Json.JsonSerializer.Deserialize<SharedConfig>(lastForScope.PreviousConfigSnapshotJson);
        if (before is null)
        {
            return false;
        }

        Action<SharedConfig> restore;
        switch (scopeKind)
        {
            case EditScopeKind.Group:
                restore = c => RestoreEntry(c.DeviceGroups, before.DeviceGroups, g => g.Id == scopeId);
                break;
            case EditScopeKind.Profile:
                restore = c => RestoreEntry(c.AlarmProfiles, before.AlarmProfiles, p => p.Id == scopeId);
                break;
            default:
                return false;
        }

        await PublishAsync(current =>
        {
            restore(current);
            return current;
        }, scopeKind, scopeId, $"Undo: {lastForScope.FieldPath}", lastForScope.NewValue, lastForScope.OldValue, ct, lastForScope.Id);
        return true;
    }

    private static void RestoreEntry<T>(List<T> current, List<T> before, Predicate<T> isTarget)
    {
        var index = current.FindIndex(isTarget);
        var previousIndex = before.FindIndex(isTarget);
        if (previousIndex < 0)
        {
            current.RemoveAll(isTarget);
        }
        else if (index >= 0)
        {
            current[index] = before[previousIndex];
        }
        else
        {
            current.Insert(Math.Min(previousIndex, current.Count), before[previousIndex]);
        }
    }

    private async Task AnnounceAsync(int configVersion, long epoche, CancellationToken ct)
    {
        if (_udpSocket is null)
        {
            return;
        }

        var identity = _identityProvider();
        var announce = new ConfigSyncAnnounceMessage(identity.CustomerGroupId, identity.DeviceId, configVersion, DateTimeOffset.UtcNow, epoche);
        var payload = NetworkSerializer.ToUtf8Json(announce);
        var broadcastEndpoint = new IPEndPoint(IPAddress.Broadcast, AppConstants.ConfigSyncUdpPort);
        await _udpSocket.SendAsync(payload, payload.Length, broadcastEndpoint).WaitAsync(ct);
    }

    private void ApplyToSelf(SharedConfig config, long epoche)
    {
        var settings = _settingsStore.Load();
        settings.AppliedConfigVersion = config.ConfigVersion;
        settings.AppliedConfigEpoche = epoche;

        // Nur mit Kundenwurzel gibt es eine signierte Sperre; ohne sie bleibt sie wirkungslos wie vor 1.0.
        if (KonfigurationsVertrauen.Aktuell is not null)
        {
            settings.Blocked = config.DeviceStatus.TryGetValue(settings.DeviceId, out var eigenerStatus) && eigenerStatus.Blocked;
        }

        if (config.DeviceAssignments.TryGetValue(settings.DeviceId, out var assignment))
        {
            settings.RoomName = assignment.RoomName;
            settings.RoomNumber = assignment.RoomNumber;

            // Explicit per-device override wins; if none is set, leave whatever sound was
            // already set (kein Gruppen-Standardton - siehe EditScope.cs für den Hintergrund).
            settings.IncomingSoundId = assignment.IncomingSoundId ?? settings.IncomingSoundId;
        }

        _settingsStore.Save(settings);
        var (eigenerOverride, eigenesRemoved) = ApplyStatus(config, settings.DeviceId);
        SettingsApplied?.Invoke(this, settings);
        if (eigenerOverride is not null)
        {
            OwnLicenseOverrideObserved?.Invoke(this, eigenerOverride);
        }

        if (eigenesRemoved is not null)
        {
            OwnDeviceRemovedObserved?.Invoke(this, eigenesRemoved);
        }

        ConfigApplied?.Invoke(this, config);
    }

    /// <summary>Trägt den signierten Gerätestatus in die Geräteliste ein. Ohne Kundenwurzel gilt weiter der Gossip.</summary>
    private (OwnLicenseOverrideInfo? Override, OwnDeviceRemovedInfo? Removed) ApplyStatus(SharedConfig config, Guid ownDeviceId)
    {
        if (KonfigurationsVertrauen.Aktuell is null)
        {
            return (null, null);
        }

        var devices = _deviceStore.Load();
        var removed = _removedDeviceStore.Load();
        if (GeraeteStatusUebernahme.Anwenden(config.DeviceStatus, devices, removed, ownDeviceId, out var ownOverride, out var ownRemoved))
        {
            _deviceStore.Save(devices);
            _removedDeviceStore.Save(removed);
        }

        return (ownOverride, ownRemoved);
    }

    private const int MaxDatagramBytes = 4 * 1024;

    private async Task UdpReceiveLoopAsync(UdpClient socket, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            UdpReceiveResult result;
            try
            {
                result = await socket.ReceiveAsync(ct);
            }
            catch (OperationCanceledException) { return; }
            catch (ObjectDisposedException) { return; }
            catch (SocketException) { continue; }

            try
            {
                await HandleAnnounceAsync(result, ct);
            }
            catch (Exception)
            {
                // one bad announce must never take down config-sync for the rest of the process's lifetime
            }
        }
    }

    private async Task HandleAnnounceAsync(UdpReceiveResult result, CancellationToken ct)
    {
        if (result.Buffer.Length > MaxDatagramBytes)
        {
            return;
        }

        ConfigSyncAnnounceMessage? announce;
        try
        {
            announce = NetworkSerializer.FromUtf8Json<ConfigSyncAnnounceMessage>(result.Buffer);
        }
        catch (Exception)
        {
            return;
        }

        if (announce is null || announce.OriginDeviceId == Guid.Empty)
        {
            return;
        }

        var identity = _identityProvider();
        if (!CustomerGroupFilter.Matches(announce.CustomerGroupId, identity.CustomerGroupId, "Config-Ankündigung", announce.OriginDeviceId))
        {
            return; // Teil 2, Abschnitt 6
        }

        if (announce.OriginDeviceId == identity.DeviceId)
        {
            return; // our own broadcast looping back
        }

        await EvaluateAndPullAsync(announce.OriginDeviceId, announce.Epoche, announce.ConfigVersion, ct, ausAnkuendigung: true);
    }

    /// <summary>An <see cref="DiscoveryService.PeerConfigVersionObserved"/> hängen (Agent-Verdrahtung).</summary>
    public void OnPeerConfigVersionObserved(object? sender, PeerConfigVersionInfo info) =>
        _ = EvaluateAndPullAsync(info.DeviceId, info.ConfigEpoche, info.ConfigVersion, CancellationToken.None);

    /// <summary>
    /// Gemeinsamer Kern für zwei Auslöser: den dedizierten Config-Sync-Broadcast
    /// (<see cref="HandleAnnounceAsync"/>, ausgelöst bei jeder Admin-Änderung - erreicht
    /// nur Geräte, die zu diesem Zeitpunkt schon liefen) und den Boot-Call-Austausch
    /// (<see cref="OnPeerConfigVersionObserved"/> - schließt die Lücke für ein Gerät, das
    /// erst NACH der letzten Config-Änderung gestartet/frisch installiert wurde und das
    /// damalige Announce nie gehört hat; Fehlerbericht 11.08.2026: drei frisch installierte
    /// Geräte blieben leer, bis der Admin eine weitere Änderung vorgenommen hat).
    /// </summary>
    private async Task EvaluateAndPullAsync(Guid originDeviceId, long remoteEpoche, int remoteConfigVersion, CancellationToken ct, bool ausAnkuendigung = false)
    {
        var settings = _settingsStore.Load();

        var signiert = KonfigurationsVertrauen.Aktuell;

        // Issue #61-Nachtrag ("Löschen deaktiviert nicht wirklich"): ein per Geräte-Tab
        // gelöschtes Gerät bekommt keine Config-Updates mehr, egal wie sie ausgelöst
        // wurden (dedizierter Broadcast oder Boot-Call-Nachzieh-Pull) - siehe
        // DiscoveryService.OwnDeviceRemovedObserved für den Lernpfad.
        // Mit Kundenwurzel braucht auch ein markiertes Gerät die signierte Konfiguration: Nur sie kann die Markierung wieder aufheben,
        // der Gossip dafür gilt dort nicht mehr.
        if (settings.Removed && signiert is null)
        {
            return;
        }

        // Eine beschädigte oder gefälschte signierte Datei zählt als „nichts angewendet“, damit der nächste Abgleich sie ersetzt.
        var signierteBeschaedigt = signiert is not null && SharedConfigStore.HatSignierte && _configStore.LadeSigniert() is null;
        var angewendet = signierteBeschaedigt ? 0 : settings.AppliedConfigVersion;
        var angewendeteEpoche = signierteBeschaedigt ? 0 : settings.AppliedConfigEpoche;

        // Ohne Kundenwurzel zählt wie bei 0.46.1 nur die Version.
        if (signiert is null)
        {
            remoteEpoche = 0;
            angewendeteEpoche = 0;
        }

        // Gleicher Stand: nur eine Ankündigung auslösen lassen (zwei Admins mit gleichem Zähler, Konfliktregel #184).
        // Der Boot-Call-Austausch soll bei gleichem Stand nie einen Abruf auslösen.
        if (IstNichtNeuer(remoteEpoche, remoteConfigVersion, angewendeteEpoche, angewendet, signiert is not null && ausAnkuendigung))
        {
            CatchUpWithOtherProcess(settings);
            return; // already current or stale - nothing to pull
        }

        var originDevice = _deviceListProvider().FirstOrDefault(d => d.DeviceId == originDeviceId);
        if (originDevice is null)
        {
            _audit?.Invoke($"configsync: newer version reported by unknown device={originDeviceId} - awaiting discovery");
            return; // will be retried on the next announce/boot-call once we've learned this device
        }

        await _applyLock.WaitAsync(ct);
        try
        {
            // Re-check under the lock in case a concurrent pull already applied this or a newer version.
            settings = _settingsStore.Load();
            if (!signierteBeschaedigt)
            {
                angewendet = settings.AppliedConfigVersion;
                angewendeteEpoche = signiert is null ? 0 : settings.AppliedConfigEpoche;
            }

            if (IstNichtNeuer(remoteEpoche, remoteConfigVersion, angewendeteEpoche, angewendet, signiert is not null && ausAnkuendigung))
            {
                CatchUpWithOtherProcess(settings);
                return;
            }

            var pulled = await PullFromAsync(originDevice, _identityProvider(), signiert is not null, ct);
            if (signiert is not null)
            {
                UebernehmeSignierte(signiert, pulled?.Umschlag, settings, originDeviceId);
            }
            else if (pulled?.Legacy is { } legacy && legacy.ConfigVersion > settings.AppliedConfigVersion)
            {
                _configStore.Save(legacy);
                ApplyToSelf(legacy, 0);
                _audit?.Invoke($"configsync applied version={legacy.ConfigVersion} from device={originDeviceId}");
            }
        }
        finally
        {
            _applyLock.Release();
        }
    }

    /// <summary>Ob der angebotene Stand nichts zu holen bringt: älter, oder gleich und nicht von einem signierenden Gerät angekündigt.</summary>
    private static bool IstNichtNeuer(long remoteEpoche, int remoteVersion, long eigeneEpoche, int eigeneVersion, bool gleichenStandHolen)
    {
        var vergleich = ConfigStand.Vergleiche(remoteEpoche, remoteVersion, eigeneEpoche, eigeneVersion);
        return vergleich < 0 || (vergleich == 0 && !gleichenStandHolen);
    }

    /// <summary>
    /// Dashboard und Agents weiterer Windows-Sitzungen teilen sich settings.json. Hat einer von ihnen die Config zuerst
    /// übernommen, gibt es hier nichts zu holen, dieser Prozess kennt den neuen Stand aber noch nicht.
    /// </summary>
    private void CatchUpWithOtherProcess(OwnSettings settings)
    {
        var identity = _identityProvider();
        if (ConfigStand.Vergleiche(settings.AppliedConfigEpoche, settings.AppliedConfigVersion, identity.ConfigEpoche, identity.ConfigVersion) > 0)
        {
            SettingsApplied?.Invoke(this, settings);
            ConfigApplied?.Invoke(this, _configStore.LoadOrCreate());
        }
    }

    /// <summary>
    /// Prüft die abgerufene Konfiguration und übernimmt sie. Eine abgelehnte Konfiguration ändert nichts; der Grund steht im
    /// Betriebs-Log, dem Absender wird er nie mitgeteilt.
    /// </summary>
    private void UebernehmeSignierte(KonfigurationsVertrauen vertrauen, byte[]? umschlag, OwnSettings settings, Guid originDeviceId)
    {
        if (umschlag is null)
        {
            _audit?.Invoke($"configsync: device={originDeviceId} lieferte keine signierte Konfiguration");
            return;
        }

        var bekannt = _configStore.LadeSigniert();
        var ergebnis = vertrauen.PruefeEmpfangene(umschlag, bekannt);
        if (!ergebnis.Gueltig)
        {
            // Veraltet ist der Normalfall bei einem Gerät, das einen alten Stand anbietet; alles andere ist ein Hinweis wert.
            if (ergebnis.Grund != Vertrauen.Ablehnungsgrund.Veraltet)
            {
                BetriebsLog.Warnung("Konfiguration", $"Konfiguration abgelehnt ({ergebnis.Grund}).", objektId: originDeviceId.ToString());
            }

            _audit?.Invoke($"configsync: Konfiguration von device={originDeviceId} abgelehnt ({ergebnis.Grund})");
            return;
        }

        // Ohne signierte Konfiguration gilt noch die unsignierte; eine ältere signierte darf sie nicht zurückdrehen.
        if (bekannt is null && !SharedConfigStore.HatSignierte && ConfigStand.Vergleiche(ergebnis.Wert.Stand.Epoche, ergebnis.Wert.Stand.Zaehler, settings.AppliedConfigEpoche, settings.AppliedConfigVersion) <= 0)
        {
            _audit?.Invoke($"configsync: signierte Konfiguration von device={originDeviceId} ist nicht neuer als die vorhandene");
            return;
        }

        PruefeProtokoll(bekannt?.Konfiguration.DeviceApprovalLog, ergebnis.Wert.Konfiguration.DeviceApprovalLog, originDeviceId);
        _configStore.Speichere(ergebnis.Wert);
        ApplyToSelf(ergebnis.Wert.Konfiguration, ergebnis.Wert.Stand.Epoche);
        _audit?.Invoke($"configsync applied version={ergebnis.Wert.Stand.Zaehler} epoche={ergebnis.Wert.Stand.Epoche} from device={originDeviceId}");
    }

    /// <summary>
    /// Meldet eine Kette, die in sich nicht stimmt oder bisherige Einträge nicht fortschreibt. Die Konfiguration ist trotzdem von einem
    /// Admin signiert und bleibt gültig; die Meldung zeigt, dass ein Admin-PC Einträge entfernt oder verändert haben könnte.
    /// </summary>
    private void PruefeProtokoll(DeviceApprovalLog? bisher, DeviceApprovalLog neu, Guid originDeviceId)
    {
        var grund = !GeraeteProtokoll.IstUnversehrt(neu) ? "Kette beschädigt"
            : bisher is not null && !GeraeteProtokoll.SchreibtFort(bisher, neu) ? "bisherige Einträge fehlen oder sind verändert"
            : null;
        if (grund is null)
        {
            return;
        }

        BetriebsLog.Warnung("Konfiguration", $"Protokoll von Verifizieren und Sperren auffällig ({grund}).", objektId: originDeviceId.ToString());
        _audit?.Invoke($"configsync: Protokoll von Verifizieren und Sperren von device={originDeviceId} auffällig ({grund})");
    }

    private sealed record Abruf(SharedConfig? Legacy, byte[]? Umschlag);

    private static async Task<Abruf?> PullFromAsync(DeviceEntry originDevice, LiveIdentity identity, bool signiert, CancellationToken ct)
    {
        try
        {
            if (!IPAddress.TryParse(originDevice.IpAddress, out var address))
            {
                return null;
            }

            using var client = new TcpClient();
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(10));

            await client.ConnectAsync(address, AppConstants.ConfigSyncTcpPort, timeoutCts.Token);
            await using var stream = client.GetStream();

            var request = new ConfigSyncPullRequestMessage(identity.CustomerGroupId, identity.DeviceId, signiert);
            var payload = NetworkSerializer.Encoding.GetBytes(NetworkSerializer.ToJsonLine(request));
            await stream.WriteAsync(payload, timeoutCts.Token);
            await stream.FlushAsync(timeoutCts.Token);

            var line = await BoundedLineReader.ReadLineAsync(
                stream, signiert ? BoundedLineReader.MaxSignierteKonfigurationsZeile : BoundedLineReader.MaxLineBytes, timeoutCts.Token);
            if (line is null)
            {
                return null;
            }

            var response = NetworkSerializer.FromJsonLine<ConfigSyncPullResponseMessage>(line);
            return signiert
                ? new Abruf(null, response?.SignierteKonfiguration is { } text ? Convert.FromBase64String(text) : null)
                : new Abruf(response?.Config, null);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private async Task TcpAcceptLoopAsync(TcpListener listener, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(ct);
            }
            catch (OperationCanceledException) { return; }
            catch (ObjectDisposedException) { return; }
            catch (SocketException) { continue; }

            _ = HandlePullRequestAsync(client, ct);
        }
    }

    private async Task HandlePullRequestAsync(TcpClient client, CancellationToken ct)
    {
        using var _ = client;
        try
        {
            client.ReceiveTimeout = 5000;
            client.SendTimeout = 10000;
            await using var stream = client.GetStream();
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(5));

            var line = await BoundedLineReader.ReadLineAsync(stream, timeoutCts.Token);
            if (line is null)
            {
                return;
            }

            var request = NetworkSerializer.FromJsonLine<ConfigSyncPullRequestMessage>(line);
            if (request is null || request.RequesterDeviceId == Guid.Empty)
            {
                return;
            }

            var identity = _identityProvider();
            if (!CustomerGroupFilter.Matches(request.CustomerGroupId, identity.CustomerGroupId, "Config-Abruf", request.RequesterDeviceId))
            {
                return;
            }

            var response = request.NurAusweis
                ? BaueAusweisAntwort(identity.CustomerGroupId)
                : BaueAntwort(identity.CustomerGroupId, request.Signiert, request.RequesterDeviceId);
            var responseBytes = NetworkSerializer.Encoding.GetBytes(NetworkSerializer.ToJsonLine(response));
            await stream.WriteAsync(responseBytes, ct);
            await stream.FlushAsync(ct);
        }
        catch (Exception)
        {
            // best-effort - the requester just times out and retries on the next announce
        }
    }

    /// <summary>
    /// Gemischter Betrieb (Plan, Abschnitt D): Wer sich als signierend meldet, bekommt nur den Umschlag, jeder andere nur die
    /// alte Form. Nie beides, weil Altgeräte längere Nachrichten ohne Meldung verwerfen. Eine Konfiguration eines inzwischen
    /// gesperrten Admins wird nicht weitergegeben.
    /// </summary>
    private ConfigSyncPullResponseMessage BaueAntwort(Guid customerGroupId, bool anfragerSigniert, Guid anfragerId)
    {
        // Ein gesperrtes Gerät bekommt keine Einstellungen mehr. Die Geräte-ID in der Anfrage ist Selbstauskunft des Anfragers
        // (Alarme und Abrufe sind erst mit AP 10/11 signiert); die Sperre hält ehrliche Geräte und vergisst nichts, ersetzt aber keine Signatur.
        if (KonfigurationsVertrauen.Aktuell is not null && IstGesperrt(anfragerId))
        {
            _audit?.Invoke($"configsync: Abruf eines gesperrten Geräts abgewiesen deviceId={anfragerId}");
            return new ConfigSyncPullResponseMessage(customerGroupId);
        }

        if (KonfigurationsVertrauen.Aktuell is not null && anfragerSigniert)
        {
            return _configStore.LadeSigniert() is { UnterzeichnerGesperrt: false } signiert
                ? new ConfigSyncPullResponseMessage(customerGroupId, SignierteKonfiguration: Convert.ToBase64String(signiert.Umschlag))
                : new ConfigSyncPullResponseMessage(customerGroupId);
        }

        return new ConfigSyncPullResponseMessage(customerGroupId, _configStore.LoadOrCreate().ToLegacyForm());
    }

    private bool IstGesperrt(Guid geraeteId) =>
        _configStore.LoadOrCreate().DeviceStatus.TryGetValue(geraeteId, out var status) && status.Blocked;

    private static ConfigSyncPullResponseMessage BaueAusweisAntwort(Guid customerGroupId) =>
        KonfigurationsVertrauen.Aktuell?.EigenerAusweis() is { } ausweis
            ? new ConfigSyncPullResponseMessage(
                customerGroupId,
                Geraeteausweis: Convert.ToBase64String(ausweis.Geraet.Span),
                Zwischenstelle: Convert.ToBase64String(ausweis.Zwischenstelle.Span))
            : new ConfigSyncPullResponseMessage(customerGroupId);

    /// <summary>
    /// Holt den Geräteausweis eines anderen PCs und prüft ihn gegen die Kundenwurzel. Das Ergebnis sagt nur, dass der Ausweis
    /// echt ist und zur Geräte-ID gehört; bestätigt ist das Gerät erst, wenn ein Admin es mit <see cref="GeraeteDaten.Bestaetige"/>
    /// in das Geräteverzeichnis einträgt.
    /// </summary>
    /// <returns><c>null</c>, wenn das Gerät nicht antwortet oder der Ausweis nicht gilt.</returns>
    public async Task<Vertrauen.Fingerabdruck?> HoleGeraeteschluesselAsync(DeviceEntry geraet, CancellationToken ct = default)
    {
        if (KonfigurationsVertrauen.Aktuell is not { } vertrauen || !IPAddress.TryParse(geraet.IpAddress, out var adresse))
        {
            return null;
        }

        try
        {
            using var client = new TcpClient();
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(10));
            await client.ConnectAsync(adresse, AppConstants.ConfigSyncTcpPort, timeoutCts.Token);
            await using var stream = client.GetStream();

            var identity = _identityProvider();
            var anfrage = new ConfigSyncPullRequestMessage(identity.CustomerGroupId, identity.DeviceId, Signiert: true, NurAusweis: true);
            await stream.WriteAsync(NetworkSerializer.Encoding.GetBytes(NetworkSerializer.ToJsonLine(anfrage)), timeoutCts.Token);
            await stream.FlushAsync(timeoutCts.Token);

            var zeile = await BoundedLineReader.ReadLineAsync(stream, timeoutCts.Token);
            var antwort = zeile is null ? null : NetworkSerializer.FromJsonLine<ConfigSyncPullResponseMessage>(zeile);
            if (antwort?.Geraeteausweis is not { } geraetText || antwort.Zwischenstelle is not { } zwischenText)
            {
                return null;
            }

            var ausweis = new Vertrauen.Ausweis(Convert.FromBase64String(geraetText), Convert.FromBase64String(zwischenText));
            return vertrauen.PruefeFremdenAusweis(ausweis) is { } geprueft && geprueft.GeraeteId == geraet.DeviceId
                ? geprueft.Fingerabdruck
                : null;
        }
        catch (Exception ex) when (ex is SocketException or IOException or OperationCanceledException or FormatException or System.Text.Json.JsonException)
        {
            return null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        _cts?.Cancel();
        _udpSocket?.Dispose();
        _tcpListener?.Stop();
        if (_udpReceiveLoop is not null)
        {
            try { await _udpReceiveLoop; } catch { /* handled inside loop */ }
        }
        if (_tcpAcceptLoop is not null)
        {
            try { await _tcpAcceptLoop; } catch { /* handled inside loop */ }
        }
        _cts?.Dispose();
        _applyLock.Dispose();
    }
}
