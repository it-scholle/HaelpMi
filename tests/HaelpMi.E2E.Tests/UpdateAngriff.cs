using HaelpMi.Core.Models;
using HaelpMi.Core.UpdateArea;
using HaelpMi.Core.UpdateService;
using Xunit;

namespace HaelpMi.E2E.Tests;

/// <summary>
/// Angriffe auf den Update-Weg (T58, T59, T60, T63). Der Angreifer ist ein lokaler Nutzer oder ein PC im Netz ohne Admin-Schlüssel: Er
/// hat Dateien (auch echt signierte alte Pakete), kann mit dem Agent des Dashboards sprechen und die Pipe des Update-Dienstes öffnen.
/// Geprüft wird an zwei Stellen: dem Einlesen im Agent und dem Dienst selbst; dessen Grund für jede Ablehnung steht im Audit-Protokoll
/// (nie in der Antwort). Die Prüfung läuft auf A; jede Ablehnung hat eine Gegenprobe, die zeigt, dass dieselbe Stelle Echtes annimmt.
/// </summary>
internal static class UpdateAngriff
{
    private static readonly byte[] Muell = new byte[200];

    private static string Tmp(string name) => Path.Combine(Path.GetTempPath(), "haelpmi-e2e-angriff", name);

    private static byte[] LiesBytes(string datei) => File.ReadAllBytes(datei);

    /// <summary>Kopie eines Pakets mit einem veränderten Byte in der Mitte (oder ergänzt um ein Byte).</summary>
    private static string Veraendert(string datei, bool anhaengen)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Tmp("x"))!);
        var ziel = Tmp("veraendert-" + Path.GetFileName(datei));
        var bytes = LiesBytes(datei);
        if (anhaengen)
        {
            bytes = [.. bytes, 0];
        }
        else
        {
            bytes[bytes.Length / 2] ^= 0xFF;
        }

        File.WriteAllBytes(ziel, bytes);
        return ziel;
    }

    /// <summary>Schickt wie der Agent einen Install-Befehl an den Dienst; das Paket liest der Dienst nur, wenn alles davor stimmt.</summary>
    private static async Task<ServiceReply> InstalliereAsync(byte[] manifest, byte[] freigabe) =>
        await new UpdateServiceClient().InstallAsync(manifest, freigabe, new MemoryStream(),
            (_, _) => Task.FromResult(Array.Empty<byte>()), () => Task.FromResult(false));

    /// <summary>Der Dienst lehnt ab; der Grund (Teil davon) steht als letzte Zeile im Audit-Protokoll.</summary>
    private static async Task LehntAbAsync(string was, byte[] manifest, byte[] freigabe, string erwarteterGrund, string? nichtGrund = null)
    {
        var antwort = await InstalliereAsync(manifest, freigabe);
        Assert.False(antwort.Ok, $"{was}: Der Dienst nimmt das Update an.");
        var zeile = UpdateKette.DienstAudit(1);
        Assert.True(zeile.Contains(erwarteterGrund, StringComparison.Ordinal),
            $"{was}: Das Audit-Protokoll nennt nicht „{erwarteterGrund}“. Letzte Zeile: {zeile}");
        if (nichtGrund is not null)
        {
            Assert.DoesNotContain(nichtGrund, zeile);
        }
    }

    /// <param name="freigabeDarfSteigen">Der Test hat dem Dienst eine echte, höhere Freigabe vorgelegt; der Dienst merkt sich deren Nummer, auch wenn er das Paket ablehnt.</param>
    private static async Task PruefeUnveraendertAsync(ServiceStatus vorher, string was, bool freigabeDarfSteigen = false)
    {
        var jetzt = await UpdateKette.DienstStatusAsync();
        Assert.True(jetzt.UpdatePhase is null && jetzt.InstalledVersion == vorher.InstalledVersion
                    && jetzt.ApprovalEpoch == vorher.ApprovalEpoch
                    && (freigabeDarfSteigen ? jetzt.ApprovalNumber >= vorher.ApprovalNumber : jetzt.ApprovalNumber == vorher.ApprovalNumber)
                    && jetzt.TrustListNumber == vorher.TrustListNumber && jetzt.FailedVersions.SequenceEqual(vorher.FailedVersions),
            $"{was}: Der Zustand des Dienstes hat sich verändert (vorher {vorher.InstalledVersion}/{vorher.ApprovalNumber}/{vorher.TrustListNumber}, jetzt {jetzt.InstalledVersion}/{jetzt.ApprovalNumber}/{jetzt.TrustListNumber}, Phase {jetzt.UpdatePhase}).");
        Assert.Equal(vorher.InstalledVersion, UpdateKette.InstallierteVersion());
    }

    /// <summary>T58: Fremd signiert, verändert (Manifest, Paket, verlängert) und echt, aber ohne Freigabe. Gegenprobe: das echte Paket besteht die Prüfung des Agents.</summary>
    public static async Task GefaelschtesUpdateAsync()
    {
        if (!UpdateKette.Pruefbar())
        {
            return;
        }

        UpdateKette.StelleDienstSicher("A");
        var sprung = UpdateKette.LiesPaket("sprung");
        var fremd = UpdateKette.LiesPaket("fremd");
        var vorher = await UpdateKette.DienstStatusAsync();

        // Agent: Einlesen im Dashboard.
        var fremdAntwort = await UpdateKette.PruefeDateienAsync(fremd.Manifest, fremd.Exe, "fremd signiert");
        Assert.Equal(UpdateAreaCode.ImportInvalid, fremdAntwort.Code);
        Assert.Contains("SignaturUngueltig", fremdAntwort.Detail);

        var manifestVeraendert = Veraendert(sprung.Manifest, anhaengen: false);
        var antwort = await UpdateKette.PruefeDateienAsync(manifestVeraendert, sprung.Exe, "Manifest verändert");
        Assert.Equal(UpdateAreaCode.ImportInvalid, antwort.Code);

        antwort = await UpdateKette.PruefeDateienAsync(sprung.Manifest, Veraendert(sprung.Exe, anhaengen: false), "Paket verändert");
        Assert.Equal(UpdateAreaCode.ImportMismatch, antwort.Code);
        antwort = await UpdateKette.PruefeDateienAsync(sprung.Manifest, Veraendert(sprung.Exe, anhaengen: true), "Paket verlängert");
        Assert.Equal(UpdateAreaCode.ImportMismatch, antwort.Code);

        var echt = await UpdateKette.PruefeDateienAsync(sprung.Manifest, sprung.Exe, "echtes Paket (Gegenprobe)");
        Assert.True(echt.Ok, $"Gegenprobe: Der Agent lehnt das echte Paket ab: {echt.Code} ({echt.Detail}).");
        Assert.Equal(sprung.Version, echt.Version);

        // Dienst: wie ein Angreifer, der den Agent umgeht.
        var aktuelleFreigabe = UpdateKette.LiesGeltendeFreigabe();
        await LehntAbAsync("Fremd signiert", LiesBytes(fremd.Manifest), Muell, "manifest:SignaturUngueltig");
        await LehntAbAsync("Manifest verändert", LiesBytes(manifestVeraendert), Muell, "manifest:");
        await LehntAbAsync("Echt, aber ohne Freigabe", LiesBytes(sprung.Manifest), Muell, "freigabe:", nichtGrund: "manifest:");
        // Eine echte, aber andere Freigabe (die der Verteilung von T49) deckt dieses Paket nicht ab.
        await LehntAbAsync("Echt, mit Freigabe eines anderen Pakets", LiesBytes(sprung.Manifest), aktuelleFreigabe, "freigabe:PaketNichtFreigegeben");
        await PruefeUnveraendertAsync(vorher, "T58", freigabeDarfSteigen: true);
    }

    /// <summary>T59: Alte Version, gleiche Version, umbenannte Altversion. Gegenprobe: ein neueres Paket kommt an der Versionsprüfung vorbei (und scheitert erst an der fehlenden Freigabe).</summary>
    public static async Task DowngradeAsync()
    {
        if (!UpdateKette.Pruefbar())
        {
            return;
        }

        UpdateKette.StelleDienstSicher("A");
        var alt = UpdateKette.LiesPaket("alt");
        var gleich = UpdateKette.LiesPaket("gut");
        var neuer = UpdateKette.LiesPaket("sprung");
        var vorher = await UpdateKette.DienstStatusAsync();
        Assert.Equal(gleich.Version, vorher.InstalledVersion);

        // Umbenannt: Dateinamen einer neuen Version, Inhalt der alten. Die Version steht im signierten Manifest, nicht im Namen.
        Directory.CreateDirectory(Path.GetDirectoryName(Tmp("x"))!);
        var umbenanntExe = Tmp("HaelpMi-Update-9.9.9.exe");
        var umbenanntManifest = Tmp("HaelpMi-Update-9.9.9.manifest");
        File.Copy(alt.Exe, umbenanntExe, overwrite: true);
        File.Copy(alt.Manifest, umbenanntManifest, overwrite: true);
        var geprueft = await UpdateKette.PruefeDateienAsync(umbenanntManifest, umbenanntExe, "umbenannte Altversion");
        Assert.True(geprueft.Ok, $"Das echte, alte Paket besteht die Echtheitsprüfung nicht: {geprueft.Code} ({geprueft.Detail}).");
        Assert.Equal(alt.Version, geprueft.Version);

        await LehntAbAsync("Downgrade", LiesBytes(alt.Manifest), Muell, "manifest:VersionNichtNeuer");
        await LehntAbAsync("Gleiche Version", LiesBytes(gleich.Manifest), Muell, "manifest:VersionNichtNeuer");
        await LehntAbAsync("Umbenannte Altversion", LiesBytes(umbenanntManifest), Muell, "manifest:VersionNichtNeuer");
        await LehntAbAsync("Gegenprobe: neueres Paket", LiesBytes(neuer.Manifest), Muell, "freigabe:", nichtGrund: "VersionNichtNeuer");
        await PruefeUnveraendertAsync(vorher, "T59");
    }

    /// <summary>T60: Eine alte, echte Freigabe wird erneut eingespielt. Gegenprobe: die geltende Freigabe wird angenommen (das Paket war schon gescheitert).</summary>
    public static async Task ReplayAlterFreigabeAsync()
    {
        if (!UpdateKette.Pruefbar())
        {
            return;
        }

        UpdateKette.StelleDienstSicher("A");
        var datei = Path.Combine(E2EUmgebung.Wurzel, "freigabe-t53.bin");
        Assert.True(File.Exists(datei), $"{datei} fehlt: T53 hat die Freigabe nicht festgehalten (lief T53 vorher?).");
        var alteFreigabe = File.ReadAllBytes(datei);
        var altesPaket = UpdateKette.LiesPaket("defekt");
        var gescheitertesPaket = UpdateKette.LiesPaket("defekt2");
        var vorher = await UpdateKette.DienstStatusAsync();
        Assert.Contains(gescheitertesPaket.Version, vorher.FailedVersions);

        await LehntAbAsync("Alte Freigabe", LiesBytes(altesPaket.Manifest), alteFreigabe, "freigabe:Veraltet", nichtGrund: "VersionSchonGescheitert");
        await LehntAbAsync("Gegenprobe: geltende Freigabe", LiesBytes(gescheitertesPaket.Manifest), UpdateKette.LiesGeltendeFreigabe(), "update:VersionSchonGescheitert");
        await PruefeUnveraendertAsync(vorher, "T60");
    }

    /// <summary>T63 auf A: Ein lokaler Nutzer spricht die Pipe des Dienstes direkt an: nur die vier erlaubten Befehle, jedes Unbrauchbare wird abgelehnt oder getrennt, der Dienst läuft weiter.</summary>
    public static async Task DienstDirektAufAAsync()
    {
        if (!UpdateKette.Pruefbar())
        {
            return;
        }

        UpdateKette.StelleDienstSicher("A");
        var vorher = await UpdateKette.DienstStatusAsync();
        var dienst = new UpdateServiceClient();

        Assert.False((await dienst.SubmitTrustListAsync(Muell)).Ok, "Eine erfundene Vertrauensliste wird angenommen.");
        Assert.False((await dienst.ReportReadyAsync(AgentHandshake.NewToken(), new AgentSelfTestReport(vorher.InstalledVersion, true, true, true))).Ok,
            "Ein Agent ohne Einmalwert gilt als bereit.");
        Assert.False((await InstalliereAsync(Muell, Muell)).Ok, "Ein erfundener Install-Befehl wird angenommen.");

        // Rohe Rahmen: unbekannte Art, riesige Länge, abgeschnittener Kopf.
        await SendeRohAsync([0xFF, 0xFF, 0, 0, 0, 0], "unbekannte Rahmenart");
        await SendeRohAsync([0, 1, 0xFF, 0xFF, 0xFF, 0xFF], "riesige Länge");
        await SendeRohAsync([0, 2, 0, 0], "abgeschnittener Kopf");

        // Stille Verbindung: Der Dienst trennt nach der Wartezeit für den ersten Rahmen.
        await using (var still = await UpdateKette.OeffnePipeAsync())
        {
            using var frist = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            var gelesen = await Protocol.ReadAsync(still, Protocol.MaxFrame, frist.Token);
            Assert.Null(gelesen);
        }

        Rendezvous.Signal("t63-a-bereit");
        if (E2EUmgebung.MitGeraet("b"))
        {
            await Rendezvous.WaitForAsync("t63-b-fertig", ZweiGeraete.GegenseiteTimeout);
        }

        await PruefeUnveraendertAsync(vorher, "T63");
        Assert.Equal("Running", UpdateKette.DienstZustand());
    }

    private static async Task SendeRohAsync(byte[] kopf, string was)
    {
        await using var pipe = await UpdateKette.OeffnePipeAsync();
        await pipe.WriteAsync(kopf);
        await pipe.FlushAsync();
        // Ein abgeschnittener Kopf bleibt hängen, bis der Dienst nach der Frist trennt; die anderen bekommen sofort eine Ablehnung.
        using var frist = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        (FrameType Type, byte[] Payload)? antwort;
        try
        {
            antwort = await Protocol.ReadAsync(pipe, Protocol.MaxFrame, frist.Token);
        }
        catch (ProtocolException)
        {
            return;
        }

        Assert.True(antwort is null or { Type: FrameType.Rejected }, $"{was}: Der Dienst antwortet mit {antwort?.Type} statt mit einer Ablehnung oder dem Trennen.");
    }

    /// <summary>T63 auf B und C: Die Pipe des Dienstes auf A ist über das Netz nicht erreichbar.</summary>
    public static async Task DienstUeberNetzAsync(string wer)
    {
        if (!UpdateKette.Pruefbar())
        {
            return;
        }

        var a = await ZweiGeraete.DeviceIdDerGegenseiteAsync("a");
        await Rendezvous.WaitForAsync("t63-a-bereit", ZweiGeraete.GegenseiteTimeout);
        var ip = (await ZweiGeraete.WarteAufGeraetAsync(a, ZweiGeraete.DiscoveryTimeout)).IpAddress;
        var fehler = await Record.ExceptionAsync(async () =>
        {
            await using var pipe = await UpdateKette.OeffnePipeAsync(ip);
        });
        Assert.True(fehler is not null, $"{wer}: Die Pipe des Update-Dienstes auf A ({ip}) ist über das Netz erreichbar.");
        // Nur ein Verbindungsfehler zählt als „nicht erreichbar“; ein Fehler im Test selbst (z. B. ArgumentException) darf nicht grün werden.
        Assert.True(fehler is TimeoutException or IOException or UnauthorizedAccessException,
            $"{wer}: Die Verbindung zur Pipe auf A ({ip}) scheitert mit {fehler?.GetType().Name}: {fehler?.Message}; erwartet ist ein Verbindungsfehler (Zeitüberschreitung, E/A- oder Zugriffsfehler).");
        Rendezvous.Signal($"t63-{wer.ToLowerInvariant()}-fertig");
    }
}
