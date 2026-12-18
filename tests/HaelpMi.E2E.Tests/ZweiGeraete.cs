using HaelpMi.Core.Konfiguration;
using HaelpMi.Core.Licensing;
using HaelpMi.Core.Models;
using HaelpMi.Core.Networking;
using HaelpMi.Core.Runtime;
using HaelpMi.Core.Storage;
using HaelpMi.Core.Vertrauen;
using Xunit;

namespace HaelpMi.E2E.Tests;

/// <summary>
/// Gemeinsame Schritte für T4/T5. Jedes Gerät führt seinen Teil selbst aus und stimmt sich
/// über <see cref="Rendezvous"/> ab; die Testmethoden stehen in GeraetATests/GeraetBTests,
/// weil xUnit die Reihenfolge von Klassen innerhalb einer Sammlung nicht festlegt.
/// </summary>
internal static class ZweiGeraete
{
    /// <summary>Wert des Traits "Teil"; ein Lauf mit nur einer VM filtert diese Tests per "Teil!=ZweiGeraete" heraus.</summary>
    public const string Teil = "ZweiGeraete";

    public static readonly TimeSpan GegenseiteTimeout = TimeSpan.FromMinutes(30);
    public static readonly TimeSpan DiscoveryTimeout = TimeSpan.FromSeconds(60);

    /// <summary>Für Marken innerhalb eines Tests; kurz genug, dass ein Fehlschlag auf der Gegenseite nicht den ganzen Lauf aufhält.</summary>
    public static readonly TimeSpan SchrittTimeout = TimeSpan.FromMinutes(3);

    /// <summary>T17: Zuschlag beim Warten auf die Fertig-Marke, weil die Gegenseite davor noch <see cref="Artefakte.SammleSofort"/> ausführen kann; ohne ihn bliebe die abgelaufene Lizenz für die Folgetests liegen.</summary>
    public static readonly TimeSpan DiagnoseReserve = TimeSpan.FromMinutes(2);

    // A und B schreiben dieselbe shared-config.json, deshalb feste Werte statt Zufall.
    public static readonly Guid ProfilId =new("e2e00000-0000-4000-8000-000000000005");

    private const HotkeyModifiers StrgAltUmschalt = HotkeyModifiers.Control | HotkeyModifiers.Alt | HotkeyModifiers.Shift;

    /// <summary>Strg+Alt+Umschalt+F11, kollidiert mit keinem Windows-Standardkürzel.</summary>
    public static readonly HotkeyDefinition AlarmHotkey = new(StrgAltUmschalt, 0x7A);

    // Jedes Profil bekommt eine eigene, neue Kombination: Auf Ständen vor v0.48.10 erreicht eine schon
    // registrierte das Tastenkürzel-Feld im Dashboard nicht.
    public static readonly HotkeyDefinition HotkeyP1 = new(StrgAltUmschalt, 0x78);
    public static readonly HotkeyDefinition HotkeyP2 = new(StrgAltUmschalt, 0x79);
    /// <summary>Mit der Taste ^ (deutsches Layout), damit T7 auch Erfassung und Anzeige einer Sondertaste prüft.</summary>
    public static readonly HotkeyDefinition HotkeyP2Neu = new(StrgAltUmschalt, 0xDC);

    public const string GruppeName = "E2E-G-A";
    public const string P1Name = "E2E-P1";
    public const string P2Name = "E2E-P2";
    public const string P2NameNeu = "E2E-P2b";

    // Die Dateien schreibt der Agent bzw. das Dashboard nebenher; ein halb geschriebener Stand zählt als "noch nicht".
    public static SharedConfig? LiesConfig() => Lies(() => JsonFileStore.Load<SharedConfig>(AppPaths.SharedConfigFilePath));

    public static OwnSettings? LiesEinstellungen() => Lies(() => JsonFileStore.Load<OwnSettings>(AppPaths.SettingsFilePath));

    public static List<DeviceEntry> LiesGeraete() => Lies(() => new DeviceStore().Load()) ?? new List<DeviceEntry>();

    private static T? Lies<T>(Func<T?> laden) where T : class
    {
        try
        {
            return laden();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            return null;
        }
    }

    /// <summary>Wartet bis <paramref name="bedingung"/> gilt und liefert die Wartezeit.</summary>
    public static async Task<TimeSpan> WarteMitDauerAsync(Func<bool> bedingung, TimeSpan timeout, Func<string> meldung)
    {
        var start = DateTime.UtcNow;
        await HaelpMiApp.WarteBisAsync(bedingung, timeout, meldung);
        return DateTime.UtcNow - start;
    }

    /// <summary>
    /// Frist vom Hotkey bis A „Empfangen: 1 von 1“ zeigt: die erste Welle wartet höchstens AlarmAckTimeout (5 s)
    /// auf die Quittung, dazu Spielraum für Banner und UI-Automation. Damit besteht auch eine Quittung erst der
    /// zweiten Welle (ab etwa 5 s); vor dem Fix zu #238 kam sie erst nach 20 s und mehr.
    /// </summary>
    public static readonly TimeSpan QuittungFrist = TimeSpan.FromSeconds(8);

    // Hotkeys und Boot-Call kommen erst nach dem Prozessstart im Hintergrund (StartBackgroundServices).
    public static readonly TimeSpan AgentAnlaufzeit = TimeSpan.FromSeconds(10);

    /// <summary><see cref="HaelpMiApp.AgentNeustartAsync"/> plus <see cref="AgentAnlaufzeit"/>, danach empfängt und sendet der Agent.</summary>
    public static async Task AgentNeustartMitAnlaufAsync()
    {
        await HaelpMiApp.AgentNeustartAsync();
        await Task.Delay(AgentAnlaufzeit);
    }

    public static Guid EigeneDeviceId() =>
        JsonFileStore.Load<OwnSettings>(AppPaths.SettingsFilePath)?.DeviceId
        ?? throw new InvalidOperationException($"{AppPaths.SettingsFilePath} fehlt, T1 lief nicht.");

    /// <param name="geraet">"a", "b" oder "c"; T1 legt die DeviceId als Inhalt der Marke "&lt;geraet&gt;-installiert" ab.</param>
    public static async Task<Guid> DeviceIdDerGegenseiteAsync(string geraet) =>
        Guid.Parse((await Rendezvous.WaitForAsync($"{geraet}-installiert", GegenseiteTimeout)).Trim());

    /// <summary>Wartet, bis devices.json das Gerät mit Adresse enthält.</summary>
    public static async Task<DeviceEntry> WarteAufGeraetAsync(Guid deviceId, TimeSpan timeout)
    {
        var frist = DateTime.UtcNow + timeout;
        while (true)
        {
            var eintrag = new DeviceStore().Load().FirstOrDefault(d => d.DeviceId == deviceId && !string.IsNullOrEmpty(d.IpAddress));
            if (eintrag is not null)
            {
                return eintrag;
            }

            if (DateTime.UtcNow > frist)
            {
                Assert.Fail($"{AppPaths.DevicesFilePath} enthält Gerät {deviceId} nach {timeout} nicht (Boot-Call nicht angekommen, siehe netzwerk.txt).");
            }

            await Task.Delay(1000);
        }
    }

    /// <summary>
    /// Agent stoppen, Profil A→B (Schwelle 1, <see cref="AlarmHotkey"/>) auf alle beteiligten Geräte bringen, Agent neu starten.
    /// Siehe <see cref="BereiteAlarmprofilVorAsync(Guid, IReadOnlyList{Guid}, int, int, string, bool)"/>.
    /// </summary>
    /// <param name="version">Nur bei <paramref name="vorErsterSignatur"/> die ConfigVersion der geschriebenen Datei.</param>
    public static Task BereiteAlarmprofilVorAsync(Guid sender, Guid empfaenger, int version = 1000, bool vorErsterSignatur = false) =>
        BereiteAlarmprofilVorAsync(sender, new[] { empfaenger }, version, 1, "E2E-Alarm A an B", vorErsterSignatur);

    /// <summary>
    /// Wie <see cref="BereiteAlarmprofilVorAsync(Guid, Guid, int, bool)"/>, aber mit mehreren Empfängern; jedes beteiligte Gerät ruft es mit
    /// denselben Werten auf.
    /// Nach der Zulassung (T47) gilt nur noch die signierte Konfiguration: Das Admin-Gerät signiert die Profile mit seinem echten
    /// Admin-Schlüssel (Kern-Weg von Dashboard und Agent), alle anderen Geräte holen sie per Config-Sync und warten darauf.
    /// Nichts davon umgeht die Signaturprüfung; die Konfiguration anderer Geräte wird nie von Hand geschrieben.
    /// </summary>
    /// <param name="schwelle">ResponseThreshold: Anzahl "Bin unterwegs", ab der die Alarmfenster schließbar werden.</param>
    /// <param name="vorErsterSignatur">
    /// Nur für den Altbestand vor der ersten Signatur (T5, Kundenstand 0.46.1 in T42): jedes Gerät schreibt dieselbe unsignierte
    /// shared-config.json mit <paramref name="version"/>. Die Erstbestätigung in T47 übernimmt sie später.
    /// </param>
    public static async Task BereiteAlarmprofilVorAsync(
        Guid sender, IReadOnlyList<Guid> empfaenger, int version, int schwelle, string text, bool vorErsterSignatur = false,
        string profilName = "E2E-Alarm")
    {
        PruefeLizenz();
        HaelpMiApp.BeendeAlles();
        var profile = BaueProfile(sender, empfaenger, schwelle, text, profilName);

        if (vorErsterSignatur)
        {
            Assert.False(SharedConfigStore.HatSignierte,
                "Vorbedingung fehlt: Es gibt schon eine signierte Konfiguration, eine unsignierte würde ignoriert (nur vor T47 und nach Neuinstallation).");
            var config = new SharedConfig { ConfigVersion = version };
            config.AlarmProfiles.AddRange(profile);
            new SharedConfigStore().Save(config);
            await HaelpMiApp.StarteAgentAsync();
            await Task.Delay(AgentAnlaufzeit);
            return;
        }

        Assert.True(SharedConfigStore.HatSignierte,
            "Vorbedingung fehlt: Auf diesem Gerät gibt es keine signierte Konfiguration. T47 (Erstbestätigung und Sammelzulassung) lief nicht oder scheiterte.");
        if (SignierendesGeraet())
        {
            VeroeffentlicheSigniert(profile);
            await HaelpMiApp.StarteAgentAsync();
        }
        else
        {
            await HaelpMiApp.StarteAgentAsync();
            await WarteAufProfileAsync(profile);
        }

        await Task.Delay(AgentAnlaufzeit);
    }

    private static List<AlarmProfile> BaueProfile(Guid sender, IReadOnlyList<Guid> empfaenger, int schwelle, string text, string profilName = "E2E-Alarm") =>
    [
        new AlarmProfile
        {
            Id = ProfilId,
            Name = profilName,
            Text = text,
            Hotkey = AlarmHotkey,
            ResponseThreshold = schwelle,
            RecipientAssignments =
            {
                new RecipientAssignment
                {
                    Sender = new EntityRef(EntityKind.Device, sender),
                    Recipients = empfaenger.Select(id => new EntityRef(EntityKind.Device, id)).ToList(),
                },
            },
        },
    ];

    internal static DeploymentInfo LadeDeployment() =>
        JsonFileStore.Load<DeploymentInfo>(Path.Combine(E2EUmgebung.ProgrammOrdner, "deployment.json"))
        ?? throw new InvalidOperationException($"deployment.json fehlt in {E2EUmgebung.ProgrammOrdner}.");

    private static bool SignierendesGeraet() => LadeDeployment().Role == Role.Admin;

    /// <summary>Die Vertrauensdaten der Installation, wie Agent und Dashboard sie laden; das Test-Programm liegt nicht im Programmordner.</summary>
    internal static KonfigurationsVertrauen LadeVertrauen(DeploymentInfo deployment)
    {
        var anker = deployment.LadeVertrauensanker()
            ?? throw new InvalidOperationException("deployment.json enthält keine Kundenwurzel: Die Installation kennt keine Signaturen.");
        var ablage = new Ausweisablage(E2EUmgebung.ProgrammOrdner);
        var bytes = ablage.LadeVertrauensliste()
            ?? throw new InvalidOperationException($"vertrauensliste.bin fehlt in {E2EUmgebung.ProgrammOrdner}.");
        var liste = Vertrauensliste.Pruefe(bytes, anker, null);
        Assert.True(liste.Gueltig, "Die Vertrauensliste der Installation gilt nicht.");
        return new KonfigurationsVertrauen(liste.Wert, new WindowsSchluesselverwaltung(), ablage.Lade);
    }

    /// <summary>
    /// Signiert die Profile als Admin-Gerät (Agent ist beendet, die Datei also nicht in Benutzung). Alles außer Profilen, Gruppen,
    /// Zuordnungen und Rollout bleibt: Geräteverzeichnis, Gerätestatus und Zulassungsprotokoll sind das Vertrauen dieses Laufs.
    /// </summary>
    private static void VeroeffentlicheSigniert(List<AlarmProfile> profile) =>
        SigniereAlsAdmin(c =>
        {
            c.AlarmProfiles = profile.ToList();
            c.DeviceGroups = c.DeviceGroups.Where(g => g.Id == AppConstants.AllDevicesGroupId).ToList();
            c.DeviceAssignments = new();
            c.UpdateRollout = new();
            return c;
        });

    /// <summary>Wie <see cref="VeroeffentlicheSigniert"/> für eine beliebige Änderung (Agent beendet); nur auf dem Admin-Gerät.</summary>
    internal static void SigniereAlsAdmin(Func<SharedConfig, SharedConfig> aendere)
    {
        var deployment = LadeDeployment();
        using var vertrauen = KonfigurationsVertrauen.UseForTests(LadeVertrauen(deployment));
        var settings = new SettingsStore();
        var dienst = new ConfigSyncService(() => LiveIdentityFactory.Create(settings.Load(), deployment), new DeviceStore().Load);
        try
        {
            // Kein Start(): Der Testprozess öffnet keine Sockets (sonst fragt die Windows-Firewall nach „testhost“ und verdeckt die
            // Oberfläche). Die Ankündigung übernimmt der Agent beim Start; ohne Socket sendet der Dienst nichts.
            dienst.PublishDeviceDataAsync(aendere).GetAwaiter().GetResult();
        }
        finally
        {
            dienst.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
    }

    /// <summary>Wartet auf die Profile, die <see cref="BereiteAlarmprofilVorAsync(Guid, IReadOnlyList{Guid}, int, int, string, bool)"/> mit denselben Werten signiert; ohne den Agent neu zu starten.</summary>
    internal static Task WarteAufAlarmprofilAsync(Guid sender, IReadOnlyList<Guid> empfaenger, int schwelle, string text) =>
        WarteAufProfileAsync(BaueProfile(sender, empfaenger, schwelle, text));

    private static string ProfilSchluessel(IEnumerable<AlarmProfile>? profile) =>
        System.Text.Json.JsonSerializer.Serialize(profile ?? Array.Empty<AlarmProfile>());

    /// <summary>Wartet, bis die per Config-Sync übernommene Konfiguration dieses Geräts genau diese Profile enthält.</summary>
    private static Task WarteAufProfileAsync(List<AlarmProfile> profile)
    {
        var erwartet = ProfilSchluessel(profile);
        return HaelpMiApp.WarteBisAsync(() => ProfilSchluessel(LiesConfig()?.AlarmProfiles) == erwartet, KonfigSyncTimeout,
            () => $"Die signierte Konfiguration von A mit dem Test-Profil ist nach {KonfigSyncTimeout} nicht angekommen " +
                  $"(übernommene Version laut settings.json: {LiesEinstellungen()?.AppliedConfigVersion}; A signiert vor dem Start seines Agents, siehe netzwerk.txt).");
    }

    /// <summary>Config-Sync nach dem Agent-Start des Admin-Geräts: Boot-Call, Ankündigung, Abruf, Prüfung.</summary>
    public static readonly TimeSpan KonfigSyncTimeout = TimeSpan.FromSeconds(120);

    /// <summary>
    /// Wartet, bis die Änderung eines Gerätestatus in der signierten Konfiguration dieses Admin-Geräts steht. Das Dashboard
    /// speichert die Anzeige sofort in devices.json, signiert und verteilt aber danach; wer das Dashboard vorher schließt,
    /// verliert die Änderung für alle anderen Geräte.
    /// </summary>
    public static async Task WarteAufSigniertenStatusAsync(Guid geraet, Func<DeviceStatus, bool> erfuellt, string was)
    {
        await HaelpMiApp.WarteBisAsync(
            () => LiesConfig()?.DeviceStatus.TryGetValue(geraet, out var status) == true && erfuellt(status),
            TimeSpan.FromSeconds(30),
            () => $"Die signierte Konfiguration von A enthält nach 30 s nicht: {was} (Version {LiesConfig()?.ConfigVersion}, Gerät {geraet}).");
        // Die Ankündigung an die anderen Geräte geht erst nach dem Speichern raus und ist von außen nicht zu beobachten.
        await Task.Delay(AnkuendigungsPause);
    }

    private static readonly TimeSpan AnkuendigungsPause = TimeSpan.FromSeconds(3);

    /// <param name="aktiv"><c>true</c> nach dem Aktivieren (kein ForceDisabled), <c>false</c> nach dem Deaktivieren.</param>
    public static Task WarteAufSigniertenStatusAsync(Guid geraet, bool aktiv) =>
        WarteAufSigniertenStatusAsync(geraet, s => (s.LicenseOverride != LicenseOverride.ForceDisabled) == aktiv,
            aktiv ? "Gerät aktiv" : "Gerät deaktiviert");

    /// <summary>Ohne gültige Lizenz gilt für User-Geräte Kontingent 0 (LicenseLimitGuard), B könnte weder senden noch empfangen.</summary>
    private static void PruefeLizenz()
    {
        var ergebnis = Lizenz.Status();
        Assert.True(ergebnis.Status == LicenseStatus.Valid,
            $"Lizenzstatus {ergebnis.Status} statt Valid. Der Workflow erzeugt pro Lauf eine Test-Kundengruppe samt Lizenz " +
            "(HAELPMI_E2E_LIZENZ); ohne sie sperrt LicenseLimitGuard das User-Gerät B.");
    }
}
