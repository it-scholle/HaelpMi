using HaelpMi.Core.Models;
using HaelpMi.Core.Tests.UpdateVerteilung;
using HaelpMi.Core.UpdateArea;
using HaelpMi.Core.UpdateDistribution;
using HaelpMi.Core.UpdateService;

namespace HaelpMi.Core.Tests.UpdateBereich;

/// <summary>Ein Admin-PC mit dem Dienst des Bereichs „Updates“, dazu frei einstellbare andere PCs.</summary>
internal sealed class BereichKit : IDisposable
{
    public BereichKit(string installed = "0.48.28", bool canAdminister = true, bool isAdminPc = true,
        IUpdateServiceLink? link = null, TimeSpan? serviceTimeout = null, TimeSpan? snapshotTimeout = null)
    {
        Kit = new VerteilungKit(installed);
        Admin = Kit.AdminNode("pc-admin");
        CanAdminister = canAdminister;
        IsAdminPc = isAdminPc;
        Service = new UpdateAreaService(new UpdateAreaDeps
        {
            Self = Admin.Id,
            IsAdminPc = () => IsAdminPc,
            CanAdminister = () => CanAdminister,
            Approvals = Admin.Approvals,
            Issuer = Admin.Issuer!,
            Packages = Admin.Packages,
            ProviderKeys = Kit.Update.Keys,
            TrustList = Admin.TrustSync,
            Reports = Admin.Reports,
            Halt = Admin.Halt,
            Confirmed = Kit.Confirmed,
            Service = link ?? Admin.Service,
            Devices = () => Devices,
            OwnName = () => "PC-0815",
            OwnRoom = () => "Empfang",
            InstalledVersion = () => Admin.InstalledVersion,
            OwnRun = _ => OwnPcRunStatus.Build(Admin.InstalledVersion, Admin.LastResult, Kit.Clock.GetUtcNow(), _ => 0),
            Distributors = () => [Admin.Device.Fingerabdruck],
            StartOwnUpdate = (version, _) =>
            {
                Started.Add(version);
                return Task.FromResult(new RunResult(RunStep.HandedToService, version));
            },
            OwnUpdateWaiting = () => Waiting,
            Announce = () => Announced++,
            AdminPcCount = () => 1,
            Synced = () => Synced,
            SupportContact = () => Contact,
            Clock = Kit.Clock,
            ServiceTimeout = serviceTimeout ?? TimeSpan.FromSeconds(5),
            SnapshotTimeout = snapshotTimeout ?? TimeSpan.FromSeconds(20),
        });
    }

    public VerteilungKit Kit { get; }

    public Node Admin { get; }

    public UpdateAreaService Service { get; }

    public bool CanAdminister { get; set; }

    public bool IsAdminPc { get; set; }

    public bool Synced { get; set; } = true;

    public bool Waiting { get; set; }

    public string? Contact { get; set; }

    public int Announced { get; private set; }

    public List<string> Started { get; } = [];

    public List<DeviceView> Devices { get; } = [];

    public DeviceView AddPc(string name, string room, string? version = "0.48.28", bool online = true, bool confirmed = true)
    {
        var pc = new DeviceView(Guid.NewGuid(), name, room, version, confirmed, online);
        Devices.Add(pc);
        return pc;
    }

    public (string Manifest, string Package) Files(string version, string from = "0.48.0")
    {
        var files = Kit.PackageFiles(version, from);
        return (files.ManifestFile, files.PackageFile);
    }

    public Task<UpdateAreaReply> Send(UpdateAreaAction action, string? manifest = null, string? package = null, string? trustList = null) =>
        Service.HandleAsync(new UpdateAreaRequest(action, manifest, package, TrustList: trustList), default);

    public async Task<UpdateAreaSnapshot> Snapshot() => (await Service.SnapshotAsync(default));

    public void Dispose() => Kit.Dispose();
}
