using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HaelpMi.Core.Models;
using HaelpMi.Core.UpdateService;
using HaelpMi.Core.Updates;
using HaelpMi.Core.Vertrauen;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;

namespace HaelpMi.Core.Tests.UpdateDienst;

/// <summary>Zeit, die der Test vorstellt. Eine Sekunde sind 1000 Zeitstempel-Einheiten.</summary>
internal sealed class TestClock(DateTimeOffset start) : TimeProvider
{
    private long _milliseconds;

    public override long TimestampFrequency => 1000;

    public override long GetTimestamp() => _milliseconds;

    public override DateTimeOffset GetUtcNow() => start.AddMilliseconds(_milliseconds);

    public void Advance(TimeSpan time) => _milliseconds += (long)time.TotalMilliseconds;
}

/// <summary>
/// Kundengruppe mit Admin-PC, eigenem PC, Wegwerf-Anbieterschlüssel und Hilfen zum Bauen und Signieren von Manifest, Freigabe und
/// Aktualitätsantwort. Alle Schlüssel sind Wegwerfschlüssel.
/// </summary>
internal sealed class UpdateKit : IDisposable
{
    public const string InstalledVersion = "0.48.28";
    public const string NewVersion = "1.0.1";

    private readonly Ed25519PrivateKeyParameters _providerKey;

    public UpdateKit(byte providerSeed = 7)
    {
        _providerKey = new Ed25519PrivateKeyParameters(Enumerable.Repeat(providerSeed, 32).ToArray(), 0);
        Directory = System.IO.Directory.CreateTempSubdirectory("hm-update-").FullName;
        Paths = new UpdateServicePaths(Directory);
        Trust = new VertrauenTestUmgebung();
        AdminKey = Trust.Geraet(Role.Admin);
        AdminPc = Trust.Geraet(Role.User);
        Own = Trust.Geraet(Role.User);
        List = Trust.Liste();
        Clock = new TestClock(new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero));
        ProviderKey = new AnbieterSchluessel("Update", _providerKey.GeneratePublicKey().GetEncoded());
        Keys = new Anbieterschluesselsatz([ProviderKey]);
        Package = [.. Enumerable.Range(0, 200_000).Select(i => (byte)((i * 31) + 7))];
        System.IO.Directory.CreateDirectory(Paths.DataFolder);
        System.IO.Directory.CreateDirectory(Paths.ProgramFolder);
        State = new ServiceStateStore(Paths.StateFile);
        Audit = new ServiceAuditLog(Paths.AuditLogFile, Clock);
    }

    public string Directory { get; }

    public UpdateServicePaths Paths { get; }

    public VertrauenTestUmgebung Trust { get; }

    public TestGeraet AdminKey { get; }

    /// <summary>Geräteausweis des Admin-PCs (Rolle User): antwortet auf die Challenge.</summary>
    public TestGeraet AdminPc { get; }

    public TestGeraet Own { get; }

    public Vertrauensliste List { get; }

    public TestClock Clock { get; }

    public AnbieterSchluessel ProviderKey { get; }

    public Anbieterschluesselsatz Keys { get; }

    public byte[] Package { get; }

    public ServiceStateStore State { get; }

    public ServiceAuditLog Audit { get; }

    public UpdateDevice Device => new(Own.Id, new UpdateGeraet(UpdateArchitektur.X64, IstTestgeraet: false, InstalledVersion));

    public UpdateManifest Manifest(string version = NewVersion, string from = "0.48.0", byte[]? package = null)
    {
        package ??= Package;
        return new UpdateManifest(UpdateManifest.ProduktName, version, from, UpdateArchitektur.X64, UpdateKanal.Produktiv, package.Length, SHA256.HashData(package));
    }

    public byte[] ManifestFile(UpdateManifest? manifest = null)
    {
        manifest ??= Manifest();
        var signer = new Ed25519Signer();
        signer.Init(true, _providerKey);
        var part = UpdateManifestFormat.SignierterTeil(manifest);
        signer.BlockUpdate(part, 0, part.Length);
        return UpdateManifestFormat.Schreibe(manifest, [new ManifestSignatur(ProviderKey.Kennung, signer.GenerateSignature())]);
    }

    public string ApprovalJson(
        UpdateManifest? manifest = null, byte[]? manifestFile = null, string scope = "all", Guid? deviceId = null, long epoch = 1, long number = 1,
        bool stopped = false, Fingerabdruck[]? distributors = null, string[]? required = null)
    {
        manifest ??= Manifest();
        manifestFile ??= ManifestFile(manifest);
        return JsonSerializer.Serialize(new
        {
            scope,
            deviceId,
            packages = new[]
            {
                new { version = manifest.Version, manifestSha256 = Convert.ToHexStringLower(SHA256.HashData(manifestFile)), packageSha256 = Convert.ToHexStringLower(manifest.PaketSha256) },
            },
            epoch,
            number,
            stopped,
            distributors = (distributors ?? [AdminPc.Fingerabdruck]).Select(f => f.ToString()),
            required = required ?? [],
        });
    }

    public byte[] Approval(string? json = null, TestGeraet? signer = null) =>
        Trust.Signiere(UmschlagArt.Freigabe, signer ?? AdminKey, json ?? ApprovalJson());

    public byte[] Answer(byte[] challenge, string approvalJson, Guid? requester = null, long epoch = 1, long number = 1, TestGeraet? signer = null, string? approvalHash = null) =>
        Trust.Signiere(UmschlagArt.Aktualitaetsantwort, signer ?? AdminPc, JsonSerializer.Serialize(new
        {
            challenge,
            requester = requester ?? Own.Id,
            approvalSha256 = approvalHash ?? Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(approvalJson))),
            epoch,
            number,
        }));

    public UpdateChecker Checker(Vertrauensliste? list = null, TimeSpan? validity = null) =>
        new(() => list ?? List, () => Device, State, new FreshnessVerifier(Clock, validity ?? TimeSpan.FromSeconds(60)), Audit, Keys);

    public void Dispose()
    {
        try
        {
            System.IO.Directory.Delete(Directory, recursive: true);
        }
        catch (IOException)
        {
            // Aufräumen im Temp-Ordner ist best effort.
        }
    }
}
