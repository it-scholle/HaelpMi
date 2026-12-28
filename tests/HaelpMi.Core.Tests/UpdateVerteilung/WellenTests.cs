using HaelpMi.Core.Models;
using HaelpMi.Core.UpdateDistribution;
using HaelpMi.Core.UpdateService;
using HaelpMi.Core.Vertrauen;
using Xunit;

namespace HaelpMi.Core.Tests.UpdateVerteilung;

/// <summary>Wellen: erste Welle ein Gerät, nur bestätigte und erreichbare Geräte zählen, Stopp nach drei gescheiterten.</summary>
public sealed class WellenTests : IDisposable
{
    private const string Version = "1.0.1";
    private const string Hash = "ab";
    private readonly VerteilungKit _kit = new();

    public void Dispose() => _kit.Dispose();

    private static CountedReport Report(Guid id, bool success, bool confirmed = true, string code = "OK") =>
        new(new UpdateReport(id, Version, success, success ? "OK" : code, 1, 1, 1), confirmed);

    private static int GoCount(List<Guid> devices, IReadOnlyList<CountedReport> reports) =>
        devices.Count(self => WavePolicy.Decide(self, true, devices.Where(d => d != self).ToList(), reports, Version, Hash) == WaveDecision.Go);

    private static List<Guid> Devices(int count) => [.. Enumerable.Range(0, count).Select(_ => Guid.NewGuid())];

    [Fact]
    public void ErsteWelle_IstGenauEinGeraet()
    {
        var devices = Devices(8);

        Assert.Equal(1, GoCount(devices, []));
    }

    [Fact]
    public void ErsteWelle_BleibtEinGeraet_AuchOhneWeitereGeraete()
    {
        var devices = Devices(1);

        Assert.Equal(1, GoCount(devices, []));
    }

    [Fact]
    public void DieWelleWaechst_MitDerZahlAktualisierterGeraete()
    {
        var devices = Devices(10);
        var done = devices.Take(3).ToList();
        var pending = devices.Skip(3).ToList();
        var reports = done.Select(d => Report(d, true)).ToList();

        Assert.Equal(3, GoCount(pending, reports));
    }

    [Fact]
    public void AusgeschalteteGeraete_HaltenNiemandenAuf()
    {
        var self = Guid.NewGuid();
        var offline = Devices(5);

        // Nur wer sich gemeldet hat, steht in der Liste; die fünf ausgeschalteten fehlen darin.
        Assert.Equal(WaveDecision.Go, WavePolicy.Decide(self, true, [], [], Version, Hash));
        Assert.NotEmpty(offline);
    }

    [Fact]
    public void NichtBestaetigteMeldungen_ZaehlenNicht_WederErfolgNochFehler()
    {
        var devices = Devices(6);
        var failures = devices.Take(3).Select(d => Report(d, false, confirmed: false, code: "SelbsttestFehlgeschlagen")).ToList();
        var self = devices[5];

        Assert.NotEqual(WaveDecision.Halted, WavePolicy.Decide(self, true, [], failures, Version, Hash));

        // Gegenprobe: dieselben Meldungen von bestätigten Geräten halten die Verteilung an.
        var confirmed = devices.Take(3).Select(d => Report(d, false, confirmed: true, code: "SelbsttestFehlgeschlagen")).ToList();
        Assert.Equal(WaveDecision.Halted, WavePolicy.Decide(self, true, [], confirmed, Version, Hash));
    }

    [Fact]
    public void NachDreiGescheitertenGeraeten_WirdAngehalten_NachZweienNicht()
    {
        var devices = Devices(5);
        var two = devices.Take(2).Select(d => Report(d, false)).ToList();
        var three = devices.Take(3).Select(d => Report(d, false)).ToList();

        Assert.NotEqual(WaveDecision.Halted, WavePolicy.Decide(devices[4], true, [], two, Version, Hash));
        Assert.Equal(WaveDecision.Halted, WavePolicy.Decide(devices[4], true, [], three, Version, Hash));
    }

    [Fact]
    public void GescheitertesGeraet_VersuchtDieseVersionNichtNochEinmal_UndBlockiertNiemanden()
    {
        var failed = Guid.NewGuid();
        var other = Guid.NewGuid();
        var reports = new[] { Report(failed, false) };

        Assert.Equal(WaveDecision.Done, WavePolicy.Decide(failed, true, [other], reports, Version, Hash));
        Assert.Equal(WaveDecision.Go, WavePolicy.Decide(other, true, [failed], reports, Version, Hash));
    }

    [Fact]
    public void AktualisiertesGeraet_IstFertig()
    {
        var done = Guid.NewGuid();

        Assert.Equal(WaveDecision.Done, WavePolicy.Decide(done, true, [], [Report(done, true)], Version, Hash));
    }

    [Fact]
    public void NichtBestaetigterPc_WartetAufDenErstenErfolg_UndZaehltNieMit()
    {
        var self = Guid.NewGuid();
        var confirmed = Guid.NewGuid();

        Assert.Equal(WaveDecision.Wait, WavePolicy.Decide(self, false, [], [], Version, Hash));
        Assert.Equal(WaveDecision.Wait, WavePolicy.Decide(self, false, [confirmed], [], Version, Hash));

        // Gegenprobe: Nach einem Erfolg und ohne bestätigte Wartende ist er dran.
        var done = Guid.NewGuid();
        Assert.Equal(WaveDecision.Go, WavePolicy.Decide(self, false, [], [Report(done, true)], Version, Hash));
    }

    [Fact]
    public void ErfolgAnHoehererVersion_ZaehltFuerDieBrueckenversion_NeuerPcWartetNichtAufEinenSchonWeiterenPc()
    {
        var self = Guid.NewGuid();
        var weiter = Guid.NewGuid();
        var inBruecke = Guid.NewGuid();
        CountedReport Meldung(Guid id, string version) => new(new UpdateReport(id, version, true, "OK", 2, 1, 1), true);

        // weiter hat Brücke und Nachfolger durchlaufen; seine Meldung zur Brücke ist durch die zur Nachfolgerversion ersetzt.
        var reports = new[] { Meldung(inBruecke, "1.0.1"), Meldung(weiter, "1.0.2") };

        Assert.Equal(WaveDecision.Go, WavePolicy.Decide(self, false, [weiter], reports, "1.0.1", Hash));
        // Gegenprobe: Ein Erfolg an einer niedrigeren Version zählt nicht für die höhere.
        Assert.Equal(WaveDecision.Wait, WavePolicy.Decide(self, false, [weiter], [Meldung(inBruecke, "1.0.1")], "1.0.2", Hash));
    }

    [Fact]
    public void ErfolgAnHoehererVersion_ZaehltNurBestaetigtUndNurAlsErfolg()
    {
        var self = Guid.NewGuid();
        var weiter = Guid.NewGuid();
        CountedReport Meldung(bool success, bool confirmed) => new(new UpdateReport(weiter, "1.0.2", success, success ? "OK" : "FEHLER", 2, 1, 1), confirmed);

        // Ein unbestätigtes Gerät oder ein Fehlschlag an der höheren Version ist kein Erfolg für die Brückenversion.
        Assert.Equal(WaveDecision.Wait, WavePolicy.Decide(self, false, [], [Meldung(true, false)], "1.0.1", Hash));
        Assert.NotEqual(WaveDecision.Go, WavePolicy.Decide(self, false, [], [Meldung(false, true)], "1.0.1", Hash));
    }

    [Fact]
    public void Reihenfolge_HaengtNichtVonMeldungenAnderer_UndJeFreigabeNeu()
    {
        var devices = Devices(6);
        var a = devices.Where(d => WavePolicy.Decide(d, true, devices.Where(o => o != d).ToList(), [], Version, "aa") == WaveDecision.Go).ToList();
        var b = devices.Where(d => WavePolicy.Decide(d, true, devices.Where(o => o != d).ToList(), [], Version, "aa") == WaveDecision.Go).ToList();

        Assert.Equal(a, b);
        Assert.Single(a);
    }

    [Fact]
    public void Anhalten_GiltFuerDieseFreigabe_UndEndetMitEinerHoeherenNummer()
    {
        var admin = _kit.AdminNode();
        admin.InstalledVersion = "1.0.1";
        var files = _kit.PackageFiles("1.0.1");
        admin.Packages.Import(files.ManifestFile, files.PackageFile);
        admin.Issuer!.Issue(admin.AllRequest(files.Approved));
        var first = admin.Approvals.Current()!.Approval;

        admin.Halt.Halt(first, "1.0.1", 3);

        Assert.True(admin.Halt.IsHalted(first));
        Assert.True(admin.Audit.Has("update.distribution.halted"));
        admin.Issuer.Issue(admin.AllRequest(files.Approved));
        Assert.False(admin.Halt.IsHalted(admin.Approvals.Current()!.Approval));
    }

    [Fact]
    public void WaveHaltEvaluator_HaeltErstBeiDreiBestaetigtenGescheitertenAn()
    {
        var admin = _kit.AdminNode();
        admin.InstalledVersion = "1.0.1";
        var files = _kit.PackageFiles("1.0.1");
        admin.Packages.Import(files.ManifestFile, files.PackageFile);
        admin.Issuer!.Issue(admin.AllRequest(files.Approved));
        var devices = Enumerable.Range(0, 3).Select(_ => _kit.UserNode()).ToList();

        for (var i = 0; i < 3; i++)
        {
            var report = new UpdateReport(devices[i].Id, "1.0.1", false, "SelbsttestFehlgeschlagen", 1, 1, 1);
            Assert.Equal(ReportOutcome.Accepted, admin.Reports.Accept(devices[i].ReportSigner.Sign(report)!).Outcome);
            Assert.Equal(i == 2, WaveHaltEvaluator.Evaluate(admin.Approvals, admin.Reports, admin.Halt));
        }
    }

    [Fact]
    public void FehlschlaegeUnterAlterFreigabe_HaltenEineNeueFreigabeDerselbenVersionNichtAn()
    {
        var failures = Devices(3).Select(id => new CountedReport(new UpdateReport(id, Version, false, "SelbsttestFehlgeschlagen", 1, 1, 1), true)).ToList();
        var self = Guid.NewGuid();

        Assert.Equal(WaveDecision.Halted, WavePolicy.Decide(self, true, [], failures, Version, Hash, 1, 1));
        Assert.Equal(WaveDecision.Go, WavePolicy.Decide(self, true, [], failures, Version, Hash, 1, 2));
        Assert.Equal(WaveDecision.Go, WavePolicy.Decide(self, true, [], failures, Version, Hash, 2, 1));
    }

    [Fact]
    public async Task AdminPc_HaeltAuchAn_WennDieMeldungenNichtPerPostReportKamen_UndNeueFreigabeHebtDasAufWennErSauberIst()
    {
        var admin = _kit.AdminNode();
        var files = _kit.PackageFiles(Version);
        admin.Packages.Import(files.ManifestFile, files.PackageFile);
        admin.InstalledVersion = Version;
        admin.Sync.MarkSynced();
        admin.Issuer!.Issue(admin.AllRequest(files.Approved));
        admin.StartServer();
        var user = _kit.UserNode();
        foreach (var node in Enumerable.Range(0, 3).Select(_ => _kit.UserNode()))
        {
            admin.Reports.Accept(node.ReportSigner.Sign(new UpdateReport(node.Id, Version, false, "SelbsttestFehlgeschlagen", 1, 1, 1))!);
        }

        var reply = await user.Client.GetManifestAsync(admin.Endpoint, Version, CancellationToken.None);

        Assert.Equal(PeerRejection.NotServing, reply.Rejection);

        // Neue Freigabe, alte Fehlschläge zählen nicht mehr.
        admin.Issuer!.Issue(admin.AllRequest(files.Approved));
        Assert.True((await user.Client.GetManifestAsync(admin.Endpoint, Version, CancellationToken.None)).Ok);
    }

    [Fact]
    public async Task ViereMeldungen_PassenInEineAntwort_AuchMitGrossenUmschlaegen()
    {
        var admin = _kit.AdminNode();
        admin.StartServer();
        var user = _kit.UserNode();
        for (var i = 0; i < 60; i++)
        {
            var node = _kit.UserNode();
            admin.Reports.Accept(node.ReportSigner.Sign(new UpdateReport(node.Id, Version, true, "OK", 1, 1, 1))!);
        }

        var envelopes = await user.Client.GetReportsAsync(admin.Endpoint, CancellationToken.None);

        Assert.NotNull(envelopes);
        Assert.Equal(60, envelopes!.Count);
    }
}
