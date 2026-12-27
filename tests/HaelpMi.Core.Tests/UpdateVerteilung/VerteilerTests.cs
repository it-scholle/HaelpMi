using System.Text;
using HaelpMi.Core.Konfiguration;
using HaelpMi.Core.Models;
using HaelpMi.Core.UpdateDistribution;
using HaelpMi.Core.UpdateService;
using HaelpMi.Core.Vertrauen;
using Xunit;

namespace HaelpMi.Core.Tests.UpdateVerteilung;

/// <summary>Ist der freigebende Admin-PC aus, springt ein anderer bestätigter Admin-PC ein, nie ein User-PC.</summary>
public sealed class VerteilerTests : IDisposable
{
    private readonly VerteilungKit _kit = new();
    private readonly Node _other;
    private readonly Node _issuer;
    private readonly Node _user;
    private readonly AdminPassBook _book;

    public VerteilerTests()
    {
        _other = _kit.AdminNode();
        _issuer = _kit.AdminNode();
        _user = _kit.UserNode();
        _book = new AdminPassBook(Path.Combine(_issuer.Dir, "admins.json"), _issuer.TrustSync.CurrentList);
        _other.StartServer();
    }

    public void Dispose() => _kit.Dispose();

    private static CancellationToken Ct => CancellationToken.None;

    private AngenommeneKonfiguration Directory(Action<SharedConfig>? change = null)
    {
        var config = new SharedConfig { ConfigVersion = 1 };
        foreach (var node in new[] { _other, _issuer, _user })
        {
            config.DeviceDirectory[node.Id] = node.Device.Fingerabdruck.ToString();
        }

        change?.Invoke(config);
        var content = Encoding.UTF8.GetString(KonfigurationsInhalt.Schreibe(new KonfigurationsInhalt
        {
            Formatversion = KonfigurationsInhalt.AktuelleFormatversion,
            Zeitpunkt = DateTimeOffset.UtcNow,
            Epoche = 1,
            Konfiguration = config,
        }));
        var envelope = _kit.Trust.Signiere(UmschlagArt.Konfiguration, _issuer.AdminKey!, content);
        var trust = new KonfigurationsVertrauen(_issuer.TrustSync.CurrentList()!, null!, _ => _issuer.AdminKey!.Ausweis);
        return trust.PruefeEmpfangene(envelope, null).Wert!;
    }

    private IReadOnlyList<Fingerabdruck> Distributors(AngenommeneKonfiguration? configuration) =>
        AdminPassBook.Distributors(_issuer.Device.Fingerabdruck, _issuer.Id, _book.AdminDevices(), configuration);

    [Fact]
    public async Task FreigebenderAus_AndererAdminPcBestaetigt_DienstNimmtAn()
    {
        var files = _kit.PackageFiles("1.0.1");
        Assert.True(_book.Accept((await _issuer.Client.GetAdminPassAsync(_other.Endpoint, Ct))!));
        _issuer.InstalledVersion = "1.0.1";
        var issued = _issuer.Issuer!.Issue(
            new ApprovalRequest(ApprovalScope.AllDevices, null, [files.Approved], Distributors(Directory())));
        Assert.True(issued.Success, issued.Failure?.ToString());
        var envelope = issued.Envelope!;
        // Ab hier ist der freigebende PC aus: Nur der andere Admin-PC bedient den User-PC.
        Assert.True(_other.Approvals.Offer(envelope).Ok);
        Assert.True(_user.Approvals.Offer(envelope).Ok);
        _other.Sync.MarkAlone();

        await using var package = File.OpenRead(files.PackageFile);
        var reply = await _user.Service.InstallAsync(
            File.ReadAllBytes(files.ManifestFile), envelope, package,
            async (challenge, ct) => (await _user.Client.RequestFreshnessAsync(
                _other.Endpoint, challenge, _user.Approvals.Current()!.ContentSha256, ct)).Payload,
            () => Task.FromResult(false), Ct);

        Assert.True(reply.Ok);
        Assert.Equal(["1.0.1"], _user.Service.Installed);
    }

    [Fact]
    public void NichtAdminPc_IstNieVerteiler()
    {
        // Der Geräteausweis eines User-PCs ist kein Beleg, auch wenn der PC bestätigt im Verzeichnis steht.
        Assert.False(_book.Accept(_user.Device.Ausweis));
        Assert.True(_book.Accept(_other.AdminKey!.Ausweis));

        var distributors = Distributors(Directory());

        Assert.Equal([_issuer.Device.Fingerabdruck, _other.Device.Fingerabdruck], distributors);
        Assert.DoesNotContain(_user.Device.Fingerabdruck, distributors);
    }

    [Fact]
    public void UnbestaetigterGesperrterOderOhneKonfiguration_BleibtNurDerFreigebende()
    {
        Assert.True(_book.Accept(_other.AdminKey!.Ausweis));

        Assert.Single(Distributors(null));
        Assert.Single(Distributors(Directory(c => c.DeviceDirectory.Remove(_other.Id))));
        Assert.Single(Distributors(Directory(c => c.DeviceStatus[_other.Id] = new DeviceStatus { Blocked = true })));
    }
}
