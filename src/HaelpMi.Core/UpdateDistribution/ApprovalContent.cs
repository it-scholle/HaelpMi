using System.Text.Json;
using HaelpMi.Core.UpdateService;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.Core.UpdateDistribution;

/// <summary>Schreibt den Inhalt einer Freigabe so, wie <see cref="UpdateApproval.Parse"/> ihn liest.</summary>
public static class ApprovalContent
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static byte[] Serialize(
        ApprovalScope scope, Guid? deviceId, IEnumerable<ApprovedPackage> packages, long epoch, long number, bool stopped,
        IEnumerable<Fingerabdruck> distributors) =>
        JsonSerializer.SerializeToUtf8Bytes(
            new
            {
                scope = scope == ApprovalScope.ThisDevice ? "device" : "all",
                deviceId = scope == ApprovalScope.ThisDevice ? deviceId : null,
                packages = packages.Select(p => new { version = p.Version, manifestSha256 = p.ManifestSha256, packageSha256 = p.PackageSha256 }),
                epoch,
                number,
                stopped,
                distributors = distributors.Select(d => d.ToString()),
                required = Array.Empty<string>(),
            },
            Options);

    public static byte[] From(UpdateApproval approval, long epoch, long number, bool stopped) =>
        Serialize(approval.Scope, approval.DeviceId, approval.Packages, epoch, number, stopped, approval.Distributors);
}
