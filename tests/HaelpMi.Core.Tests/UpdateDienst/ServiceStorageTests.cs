using HaelpMi.Core.Updates;
using HaelpMi.Core.UpdateService;
using HaelpMi.Core.Vertrauen;
using Xunit;

namespace HaelpMi.Core.Tests.UpdateDienst;

public sealed class ServiceStateStoreTests : IDisposable
{
    private readonly UpdateKit _kit = new();

    public void Dispose() => _kit.Dispose();

    [Fact]
    public void HoechsterStand_UeberlebtNeustart_UndNiedrigererAendertNichts()
    {
        _kit.State.RecordApproval(new FreigabeStand(1, 5, false));
        _kit.State.RecordApproval(new FreigabeStand(1, 3, false));
        _kit.State.RecordApproval(new FreigabeStand(1, 5, false));

        Assert.Equal(new FreigabeStand(1, 5, false), new ServiceStateStore(_kit.Paths.StateFile).Load().HighestApproval);
    }

    [Fact]
    public void Stopp_BeiGleicherNummer_GewinntUndBleibt()
    {
        _kit.State.RecordApproval(new FreigabeStand(1, 5, false));
        _kit.State.RecordApproval(new FreigabeStand(1, 5, true));
        _kit.State.RecordApproval(new FreigabeStand(1, 5, false));

        Assert.True(_kit.State.Load().ApprovalStopped);
    }

    [Fact]
    public void BeschaedigteDatei_FuehrtZumFehler_NieZumLeerenZustand()
    {
        _kit.State.RecordApproval(new FreigabeStand(1, 5, false));
        File.WriteAllText(_kit.Paths.StateFile, "{ kaputt");

        Assert.Throws<InvalidDataException>(() => new ServiceStateStore(_kit.Paths.StateFile).Load());
    }

    [Fact]
    public void GescheiterteVersion_WirdNurEinmalGemerkt()
    {
        _kit.State.RecordFailedVersion("1.0.1");
        _kit.State.RecordFailedVersion("1.0.1");

        Assert.Equal(["1.0.1"], _kit.State.Load().FailedVersions);
    }
}

public sealed class ServiceAuditLogTests : IDisposable
{
    private readonly UpdateKit _kit = new();

    public void Dispose() => _kit.Dispose();

    private void Fill()
    {
        _kit.Audit.Append("UpdateService", "update.started", "1.0.1", "0.48.28", "1.0.1", "OK");
        _kit.Audit.Append("UpdateHelper", "update.installed", "1.0.1", "0.48.28", "1.0.1", "OK");
        _kit.Audit.Append("UpdateHelper", "update.rolledback", "1.0.2", "1.0.1", "1.0.1", "SelbsttestFehlgeschlagen");
    }

    [Fact]
    public void UnveraenderteKette_IstGueltig_AuchUeberNeueInstanzenHinweg()
    {
        Fill();
        new ServiceAuditLog(_kit.Paths.AuditLogFile).Append("UpdateService", "update.rejected", "1.0.3", "-", "-", "manifest:SignaturUngueltig");

        Assert.Null(new ServiceAuditLog(_kit.Paths.AuditLogFile).FindFirstBrokenLine());
    }

    [Fact]
    public void GeaenderteZeile_WirdErkannt()
    {
        Fill();
        var lines = File.ReadAllLines(_kit.Paths.AuditLogFile);
        lines[1] = lines[1].Replace("update.installed", "update.harmless");
        File.WriteAllLines(_kit.Paths.AuditLogFile, lines);

        Assert.Equal(2, _kit.Audit.FindFirstBrokenLine());
    }

    [Fact]
    public void EntfernteZeile_WirdErkannt_AuchDieErste()
    {
        Fill();
        var lines = File.ReadAllLines(_kit.Paths.AuditLogFile);
        File.WriteAllLines(_kit.Paths.AuditLogFile, [lines[0], lines[2]]);
        Assert.Equal(2, _kit.Audit.FindFirstBrokenLine());

        File.WriteAllLines(_kit.Paths.AuditLogFile, lines[1..]);
        Assert.Equal(1, _kit.Audit.FindFirstBrokenLine());
    }

    [Fact]
    public void KeineSchluesselUndKeinePaketinhalteImProtokoll()
    {
        Fill();
        var text = File.ReadAllText(_kit.Paths.AuditLogFile);

        Assert.DoesNotContain("PRIVATE", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("update.rolledback", text);
    }
}

public sealed class AgentHandshakeTests : IDisposable
{
    private readonly UpdateKit _kit = new();
    private readonly AgentHandshake _handshake;
    private static readonly AgentSelfTestReport Good = new("1.0.1", true, true, true);

    public AgentHandshakeTests() => _handshake = new AgentHandshake(_kit.Paths.ExpectedAgentsFile, _kit.Paths.ReadyAgentsFile);

    public void Dispose() => _kit.Dispose();

    [Fact]
    public void BereitMitDemEinmalwert_WirdAngenommen_UndMitFalschemNicht()
    {
        var token = AgentHandshake.NewToken();
        _handshake.Expect([new ExpectedAgent(2, AgentHandshake.HashOf(token))]);

        Assert.False(_handshake.TryAccept(4711, AgentHandshake.NewToken(), Good));
        Assert.Empty(_handshake.Ready());
        Assert.True(_handshake.TryAccept(4711, token, Good));
        Assert.Equal([new ReadyAgent(4711, 2, "1.0.1")], _handshake.Ready());
    }

    [Fact]
    public void FehlenderOderKaputterEinmalwert_WirdAbgelehnt()
    {
        _handshake.Expect([new ExpectedAgent(2, AgentHandshake.HashOf(AgentHandshake.NewToken()))]);

        Assert.False(_handshake.TryAccept(1, null, Good));
        Assert.False(_handshake.TryAccept(1, "kein base64!", Good));
        Assert.False(_handshake.TryAccept(1, Convert.ToBase64String(new byte[5]), Good));
    }

    [Fact]
    public void BestandenerSelbsttestIstPflicht_JederEinzelneBefund()
    {
        var token = AgentHandshake.NewToken();
        _handshake.Expect([new ExpectedAgent(2, AgentHandshake.HashOf(token))]);

        Assert.False(_handshake.TryAccept(1, token, Good with { ConfigReadable = false }));
        Assert.False(_handshake.TryAccept(1, token, Good with { SigningWorks = false }));
        Assert.False(_handshake.TryAccept(1, token, Good with { ListenerBound = false }));
        Assert.True(_handshake.TryAccept(1, token, Good));
    }

    [Fact]
    public void NeueRunde_VerwirftAlteMeldungen()
    {
        var token = AgentHandshake.NewToken();
        _handshake.Expect([new ExpectedAgent(2, AgentHandshake.HashOf(token))]);
        _handshake.TryAccept(1, token, Good);

        _handshake.Expect([]);

        Assert.Empty(_handshake.Ready());
        Assert.False(_handshake.TryAccept(1, token, Good));
    }
}

public sealed class AttemptLimiterTests
{
    [Fact]
    public void NachDerGrenze_WirdAbgelehnt_NachDemFensterWiederErlaubt()
    {
        var clock = new TestClock(DateTimeOffset.UnixEpoch);
        var limiter = new AttemptLimiter(clock, 3, TimeSpan.FromMinutes(10));

        Assert.True(limiter.TryAcquire());
        Assert.True(limiter.TryAcquire());
        Assert.True(limiter.TryAcquire());
        Assert.False(limiter.TryAcquire());

        clock.Advance(TimeSpan.FromMinutes(11));
        Assert.True(limiter.TryAcquire());
    }
}

public sealed class TrustListAndAnchorTests : IDisposable
{
    private readonly UpdateKit _kit = new();

    public void Dispose() => _kit.Dispose();

    private TrustListStore Store(string? installed = null) =>
        new(_kit.Paths.TrustListFile, installed ?? Path.Combine(_kit.Paths.ProgramFolder, "vertrauensliste.bin"), _kit.Trust.Anker);

    [Fact]
    public void NeueListe_WirdAngenommen_Gespeichert_UndUeberlebtNeustart()
    {
        var store = Store();
        Assert.Null(store.Submit(_kit.Trust.ListeBytes(nummer: 2)));

        Assert.Equal(2, Store().Current()!.Nummer);
    }

    [Fact]
    public void AlteListe_Replay_WirdAbgelehnt_DieNeueBleibt()
    {
        var store = Store();
        store.Submit(_kit.Trust.ListeBytes(nummer: 3));

        Assert.Equal(Ablehnungsgrund.Veraltet, store.Submit(_kit.Trust.ListeBytes(nummer: 2)));
        Assert.Equal(3, store.Current()!.Nummer);
    }

    [Fact]
    public void ListeDesInstallersImProgrammordner_DientAlsAnfang_EineHoehereEigeneGewinnt()
    {
        File.WriteAllBytes(Path.Combine(_kit.Paths.ProgramFolder, "vertrauensliste.bin"), _kit.Trust.ListeBytes(nummer: 1));
        File.WriteAllBytes(_kit.Paths.TrustListFile, _kit.Trust.ListeBytes(nummer: 4));

        Assert.Equal(4, Store().Current()!.Nummer);
    }

    [Fact]
    public void RueckwegDesProgrammordners_DrehtDieListeNichtZurueck()
    {
        Store().Submit(_kit.Trust.ListeBytes(nummer: 5));
        File.WriteAllBytes(Path.Combine(_kit.Paths.ProgramFolder, "vertrauensliste.bin"), _kit.Trust.ListeBytes(nummer: 1));

        Assert.Equal(5, Store().Current()!.Nummer);
    }

    [Fact]
    public void ListeEinerFremdenKundengruppe_UndMuell_WirdAbgelehnt()
    {
        var foreign = new VertrauenTestUmgebung();

        Assert.NotNull(Store().Submit(foreign.ListeBytes()));
        Assert.NotNull(Store().Submit(new byte[] { 1, 2, 3 }));
        Assert.Null(Store().Current());
    }

    [Fact]
    public void OhneAnker_WirdKeineListeAngenommen() =>
        Assert.NotNull(new TrustListStore(_kit.Paths.TrustListFile, "x", anchor: null).Submit(_kit.Trust.ListeBytes()));
}

public sealed class AnchorStoreTests : IDisposable
{
    private readonly UpdateKit _kit = new();

    public void Dispose() => _kit.Dispose();

    private void WriteDeployment(byte[]? root, bool test = false, string[]? testKeys = null) =>
        HaelpMi.Core.Storage.JsonFileStore.Save(
            Path.Combine(_kit.Paths.ProgramFolder, "deployment.json"),
            new HaelpMi.Core.Models.DeploymentInfo
            {
                CustomerGroupId = _kit.Trust.Anker.Kundengruppe,
                CustomerNumber = 10001,
                Role = HaelpMi.Core.Models.Role.User,
                LicensePublicKeyHex = new string('0', 64),
                KundenwurzelHex = root is null ? null : Convert.ToHexString(root),
                IsTestInstaller = test,
                TestAnbieterSchluessel = testKeys,
            });

    [Fact]
    public void ErsterStart_UebernimmtDieWurzelAusDemProgrammordner_WennSeineRechteStimmen()
    {
        WriteDeployment(_kit.Trust.Wurzel.Der);

        var anchor = new AnchorStore(_kit.Paths, _ => null).Load();

        Assert.Equal(_kit.Trust.Anker.Kundengruppe, anchor!.Kundengruppe);
        Assert.True(File.Exists(_kit.Paths.AnchorFile));
    }

    [Fact]
    public void UnsichererProgrammordner_UebernimmtNichts()
    {
        WriteDeployment(_kit.Trust.Wurzel.Der);

        Assert.Null(new AnchorStore(_kit.Paths, _ => "Users darf ändern").Load());
        Assert.False(File.Exists(_kit.Paths.AnchorFile));
    }

    [Fact]
    public void EigeneKopie_GiltWeiter_AuchWennDieDateiImProgrammordnerSichAendert()
    {
        WriteDeployment(_kit.Trust.Wurzel.Der);
        new AnchorStore(_kit.Paths, _ => null).Load();

        var other = new VertrauenTestUmgebung();
        WriteDeployment(other.Wurzel.Der);

        Assert.Equal(_kit.Trust.Anker.Kundengruppe, new AnchorStore(_kit.Paths, _ => "egal").Load()!.Kundengruppe);
    }

    [Fact]
    public void OhneWurzelOderMitMuell_GibtEsKeinenAnker()
    {
        WriteDeployment(null);
        Assert.Null(new AnchorStore(_kit.Paths, _ => null).Load());

        WriteDeployment([1, 2, 3]);
        Assert.Null(new AnchorStore(_kit.Paths, _ => null).Load());
    }

    [Fact]
    public void GeraeteIdKommtAusDemGeprueftenAusweis_NieVonAussen()
    {
        WriteDeployment(_kit.Trust.Wurzel.Der, test: true);
        new Ausweisablage(_kit.Paths.ProgramFolder).Speichere(_kit.Own.Ausweis, null);

        var device = UpdateDeviceReader.Read(_kit.Paths, _kit.Trust.Anker, "0.48.28");

        Assert.Equal(_kit.Own.Id, device.DeviceId);
        Assert.True(device.Properties.IstTestgeraet);
        Assert.Equal("0.48.28", device.Properties.InstallierteVersion);
    }

    [Fact]
    public void DefekterTestAnbieterSchluessel_FuehrtNichtZumAbsturz_EsGeltenDieEingebautenSchluessel()
    {
        WriteDeployment(_kit.Trust.Wurzel.Der, test: true, testKeys: ["kein-base64!"]);

        var keys = UpdateDeviceReader.ReadProviderKeys(_kit.Paths);

        Assert.Same(Anbieterschluesselsatz.Eingebaut, keys);
    }

    [Fact]
    public void AusweisEinerFremdenWurzel_WirdAlsGeraeteIdNichtAkzeptiert()
    {
        WriteDeployment(_kit.Trust.Wurzel.Der);
        var other = new VertrauenTestUmgebung();
        new Ausweisablage(_kit.Paths.ProgramFolder).Speichere(other.Geraet(HaelpMi.Core.Models.Role.User).Ausweis, null);

        Assert.Throws<InvalidOperationException>(() => UpdateDeviceReader.Read(_kit.Paths, _kit.Trust.Anker, "0.48.28"));
    }
}
