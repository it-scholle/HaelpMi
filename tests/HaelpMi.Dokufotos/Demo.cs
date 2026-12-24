using System.Security.Cryptography;
using System.Text;
using HaelpMi.Core.Licensing;
using HaelpMi.Core.Models;
using HaelpMi.Core.Networking;
using HaelpMi.Core.Runtime;
using HaelpMi.Core.UpdateArea;
using HaelpMi.Core.Vertrauen;
using HaelpMi.UI.ViewModels;

namespace HaelpMi.Dokufotos;

/// <summary>Ausschließlich erfundene, neutrale Daten.</summary>
internal static class Demo
{
    public static readonly string Version = LiveIdentityFactory.CurrentProgramVersion;
    private static readonly DateTimeOffset Jetzt = DateTimeOffset.Now;

    private static Guid Id(string s) => new(MD5.HashData(Encoding.UTF8.GetBytes(s)));

    public static Fingerabdruck Abdruck(string s) =>
        Fingerabdruck.TryParse(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(s))), out var f) ? f : throw new InvalidOperationException();

    private static DeviceEntry Geraet(string name, string nutzer, string raum, string nummer, Role rolle = Role.User) => new()
    {
        DeviceId = Id(name), ComputerName = name, User = nutzer, RoomName = raum, RoomNumber = nummer, Role = rolle,
        IsNew = false, IpAddress = "192.168.10.20", ProgramVersion = Version, FirstSeenUtc = Jetzt.AddDays(-40), LastSeenUtc = Jetzt.AddMinutes(-3),
    };

    public static readonly DeviceEntry Admin = Geraet("PC-Verwaltung", "verwaltung", "Büro 1", "101", Role.Admin);
    public static readonly DeviceEntry Empfang = Geraet("PC-Empfang", "empfang", "Empfang", "001");
    public static readonly DeviceEntry Buero2 = Geraet("PC-Buero-2", "buero2", "Büro 2", "102");
    public static readonly DeviceEntry Besprechung = Geraet("PC-Besprechung", "besprechung", "Besprechung", "201");
    public static readonly DeviceEntry Post = Geraet("PC-Poststelle", "poststelle", "Poststelle", "003");
    public static readonly DeviceEntry Archiv = Geraet("PC-Archiv", "archiv", "Archiv", "004");

    private static DeviceEntry[] Fremde => [Empfang, Buero2, Besprechung, Post, Archiv];
    private static DeviceEntry[] Alle => [Admin, .. Fremde];

    private static EntityRef Ref(DeviceEntry d) => new(EntityKind.Device, d.DeviceId);

    public static readonly DeviceGroup GruppeAlle = new() { Id = HaelpMi.Core.Models.AppConstants.AllDevicesGroupId, Name = "Alle" };
    public static readonly DeviceGroup GruppeVerwaltung = new() { Id = Id("g-v"), Name = "Verwaltung", DeviceIds = { Admin.DeviceId, Buero2.DeviceId, Archiv.DeviceId } };
    public static readonly DeviceGroup GruppeEmpfang = new() { Id = Id("g-e"), Name = "Empfang", DeviceIds = { Empfang.DeviceId, Post.DeviceId } };

    private const HotkeyModifiers Kuerzel = HotkeyModifiers.Control | HotkeyModifiers.Alt;

    public static readonly AlarmProfile Hilfe = new()
    {
        Id = Id("p-h"), Name = "Hilfe am Empfang", Text = "Bitte Hilfe am Empfang", Hotkey = new(Kuerzel, 0x48), ResponseThreshold = 2,
        RecipientAssignments = { new RecipientAssignment { Sender = Ref(Empfang), Recipients = { Ref(Admin), Ref(Buero2), Ref(Besprechung) } } },
    };

    public static readonly AlarmProfile Stoerer = new()
    {
        Id = Id("p-s"), Name = "Aufdringlicher Besucher", Text = "Bitte sofort dazukommen", Hotkey = new(Kuerzel, 0x42), ResponseThreshold = 1,
        RecipientAssignments = { new RecipientAssignment { Sender = Ref(Buero2), Recipients = { Ref(Admin), Ref(Empfang) } } },
    };

    public static SharedConfig Konfiguration()
    {
        var k = new SharedConfig { ConfigVersion = 12, DeviceGroups = { GruppeAlle, GruppeVerwaltung, GruppeEmpfang }, AlarmProfiles = { Hilfe, Stoerer } };
        foreach (var d in new[] { Empfang, Buero2, Besprechung, Post })
        {
            k.DeviceDirectory[d.DeviceId] = Abdruck(d.ComputerName).ToString();
        }

        var nummer = 1;
        foreach (var (d, tage) in new[] { (Empfang, 20), (Buero2, 20), (Besprechung, 12), (Post, 5) })
        {
            k.DeviceApprovalLog.Entries.Add(new DeviceApprovalEntry
            {
                Sequence = nummer++, AtUtc = Jetzt.AddDays(-tage), Action = DeviceApprovalAction.Approve, DeviceId = d.DeviceId, DeviceName = d.ComputerName,
                Fingerprint = Abdruck(d.ComputerName).ToString(), ActorDeviceId = Admin.DeviceId, ActorDeviceName = Admin.ComputerName, ActorUser = Admin.User,
            });
        }

        return k;
    }

    private static IReadOnlyList<ConfigHistoryEntry> Verlauf()
    {
        ConfigHistoryEntry E(EditScopeKind art, Guid id, string feld, string? alt, string? neu, int tage, int minute) => new()
        {
            ScopeKind = art, ScopeId = id, FieldPath = feld, OldValue = alt, NewValue = neu, ChangedByUser = Admin.User,
            ChangedByDeviceId = Admin.DeviceId, ChangedAtUtc = Jetzt.AddDays(-tage).AddMinutes(minute), PreviousConfigSnapshotJson = "{}",
        };
        return
        [
            E(EditScopeKind.Profile, Hilfe.Id, "Alarm-Profil angelegt", null, Hilfe.Name, 19, 0),
            E(EditScopeKind.Profile, Hilfe.Id, "Alarm-Profil - Anzeigetext", "", Hilfe.Text, 19, 2),
            E(EditScopeKind.Group, GruppeVerwaltung.Id, "Gruppe angelegt", null, "Verwaltung", 11, -2),
            E(EditScopeKind.Group, GruppeEmpfang.Id, "Gruppe angelegt", null, "Empfang", 11, 0),
            E(EditScopeKind.Profile, Stoerer.Id, "Alarm-Profil angelegt", null, Stoerer.Name, 8, 0),
            E(EditScopeKind.Profile, Hilfe.Id, "Alarm-Profil - Schwellwert", "1", "2", 2, 0),
        ];
    }

    /// <param name="ablaufTage">Tage bis zum Ablauf der Demo-Lizenz.</param>
    /// <param name="plaetze">Kontingent; unter der Gerätezahl erscheint das Kontingent-Banner.</param>
    public static AdminDashboardContext Dashboard(Func<UpdateAreaSnapshot> stand, int ablaufTage = 300, int plaetze = 10)
    {
        var lizenz = new License(Id("kunde"), LicenseTier.Custom, plaetze, DateTime.UtcNow.AddDays(-60), DateTime.UtcNow.AddDays(ablaufTage), "");
        var gesperrt = Alle.Skip(plaetze).Select(d => d.DeviceId).ToHashSet();
        return new AdminDashboardContext
        {
            LoadConfig = Konfiguration,
            LoadDevices = () => [.. Fremde.Select(d => MitVersion(d, stand()))],
            LoadOwnDevice = () => Admin,
            Publish = (_, _, _, _, _, _) => Task.FromResult(Konfiguration()),
            Undo = (_, _) => Task.FromResult(false),
            AcquireLock = (_, _) => Task.FromResult(new EditLockAcquireResult { Outcome = EditLockAcquireOutcome.Granted }),
            ReleaseLock = (_, _) => { },
            SuspendAlarmHotkeys = () => Task.FromResult<IDisposable?>(null),
            ExportUserInstaller = () => Task.FromResult(new UserInstallerExportResult(false, null, null)),
            SendUpdateArea = _ => Task.FromResult<UpdateAreaReply?>(new UpdateAreaReply(UpdateAreaCode.Ok, stand())),
            GetSupportContact = () => null,
            GetLicenseStatus = () => new LicenseCheckResult(LicenseStatus.Valid, lizenz),
            GetPendingLicense = () => null,
            ImportLicenseKeyText = _ => new LicenseImportDiagnosis(default(LicenseImportOutcome), lizenz),
            NotifyLicenseRenewed = () => { },
            GetDisabledDeviceIds = () => gesperrt,
            GetBlockReasons = () => gesperrt.ToDictionary(id => id, _ => LicenseBlockReason.LimitExceeded),
            GetLicenseSeatLimit = () => plaetze,
            AcknowledgeLicenseLimitWarning = _ => { },
            SetDeviceLicenseOverride = (_, _) => { },
            SetOwnLicenseOverride = _ => { },
            SetDeviceRemoved = (_, _) => { },
            DeleteDevice = _ => { },
            SetDeviceNote = (_, _) => { },
            KannZulassen = () => true,
            HoleGeraeteschluessel = d => Task.FromResult<Fingerabdruck?>(Abdruck(d.ComputerName)),
            FuehreZulassungAus = _ => Task.CompletedTask,
            LadeAnsicht = () => PruefAnsicht.Woerter,
            SpeichereAnsicht = _ => { },
            LadeVerlauf = Verlauf,
            LadeGesperrtenUnterzeichner = () => null,
            RequestSearchAgain = () => Task.FromResult(true),
        };
    }

    private static DeviceEntry MitVersion(DeviceEntry d, UpdateAreaSnapshot s)
    {
        var kopie = d.WithAddress(d.IpAddress, d.TcpPort);
        kopie.ProgramVersion = s.Rows.FirstOrDefault(z => z.DeviceId == d.DeviceId)?.Version ?? Version;
        return kopie;
    }

    private static PcRow Zeile(DeviceEntry d, string version, PcState zustand, string? fehler = null) =>
        new(d.DeviceId, d.ComputerName, $"{d.RoomName} ({d.RoomNumber})", version, zustand, fehler, Jetzt.AddMinutes(-5), d == Admin);

    public static UpdateAreaSnapshot Stand(UpdateTask aufgabe, string neueste, IReadOnlyList<PcRow> zeilen, bool eigenesLaeuft = false) => new()
    {
        CreatedAt = Jetzt, IsAdminPc = true, CanAdminister = true, Task = aufgabe, OwnName = Admin.ComputerName, OwnRoom = "Büro 1 (101)",
        InstalledVersion = Version, Imported = [new ImportedUpdate(neueste, Version, 78_000_000, new string('a', 64), new string('b', 64))],
        NewestImported = neueste, Rows = zeilen, TotalPcs = zeilen.Count, ConfirmedPcs = zeilen.Count,
        UpToDatePcs = zeilen.Count(z => z.State == PcState.Current), HaltThreshold = 2, AdminPcCount = 1, Syncing = false,
        ServiceReachable = true, OwnUpdateRunning = eigenesLaeuft, TechnicalLines = [],
    };

    public static string Vorige => Teil(-1);
    public static string Naechste => Teil(1);

    private static string Teil(int plus)
    {
        var v = System.Version.Parse(LiveIdentityFactory.CurrentProgramVersion);
        return $"{v.Major}.{v.Minor}.{v.Build + plus}";
    }


    /// <summary>Dieser PC ist schon auf dem neuen Stand, die anderen noch nicht.</summary>
    public static UpdateAreaSnapshot Normal() => Stand(UpdateTask.ApproveAll, Version,
        [.. Alle.Select(d => d == Admin ? Zeile(d, Version, PcState.Current) : Zeile(d, Vorige, PcState.NoRelease))]);

    /// <summary>Nächstes Update: Nur dieser PC lässt sich als eigener aktualisieren, deshalb eine eigene Version.</summary>
    public static UpdateAreaSnapshot EigenesUpdateLaeuft() => Stand(UpdateTask.UpdateThisPc, Naechste,
        [.. Alle.Select(d => Zeile(d, Version, PcState.NoRelease))], eigenesLaeuft: true);

    public static UpdateAreaSnapshot Verteilung() => Stand(UpdateTask.Running, Version,
    [
        Zeile(Admin, Version, PcState.Current),
        Zeile(Empfang, Version, PcState.Current),
        Zeile(Buero2, Vorige, PcState.Pending),
        Zeile(Besprechung, Vorige, PcState.Offline),
        Zeile(Post, Vorige, PcState.Failed, "SelbsttestFehlgeschlagen"),
        Zeile(Archiv, Vorige, PcState.Pending),
    ]);

    /// <summary>Ohne eingelesenes Update: alle aktuell.</summary>
    public static UpdateAreaSnapshot Ruhig() => Stand(UpdateTask.ReadFiles, Version, [.. Alle.Select(d => Zeile(d, Version, PcState.Current))]);
}
