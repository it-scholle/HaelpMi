using HaelpMi.Core.UpdateDistribution;
using HaelpMi.Core.Updates;
using Xunit;

namespace HaelpMi.Core.Tests.UpdateVerteilung;

public sealed class PaketAblageTests : IDisposable
{
    private readonly VerteilungKit _kit = new();
    private readonly Node _admin;

    public PaketAblageTests() => _admin = _kit.AdminNode();

    public void Dispose() => _kit.Dispose();

    [Fact]
    public void EchtesPaket_WirdEingelesen_UndSteht_ZurVerfuegung()
    {
        var files = _kit.PackageFiles("1.0.1");

        var result = _admin.Packages.Import(files.ManifestFile, files.PackageFile);

        Assert.True(result.Success);
        Assert.True(_admin.Packages.Has("1.0.1"));
        Assert.Equal(["1.0.1"], _admin.Packages.Versions());
    }

    [Fact]
    public void PaketMitVeraenderterDatei_WirdNichtEingelesen()
    {
        var files = _kit.PackageFiles("1.0.1");
        var bytes = File.ReadAllBytes(files.PackageFile);
        bytes[100] ^= 1;
        File.WriteAllBytes(files.PackageFile, bytes);

        var result = _admin.Packages.Import(files.ManifestFile, files.PackageFile);

        Assert.Equal(ImportFailure.PackageDoesNotMatch, result.Failure);
        Assert.False(_admin.Packages.Has("1.0.1"));
    }

    [Fact]
    public void ManifestOhneAnbieterSignatur_WirdNichtEingelesen()
    {
        var files = _kit.PackageFiles("1.0.1");
        var manifest = File.ReadAllBytes(files.ManifestFile);
        manifest[^5] ^= 1;
        File.WriteAllBytes(files.ManifestFile, manifest);

        Assert.Equal(ImportFailure.ManifestInvalid, _admin.Packages.Import(files.ManifestFile, files.PackageFile).Failure);
    }

    [Fact]
    public void DieselbeVersionMitAnderemInhalt_UeberschreibtNie()
    {
        var first = _kit.PackageFiles("1.0.1");
        var second = _kit.PackageFiles("1.0.1", from: "0.48.1");
        _admin.Packages.Import(first.ManifestFile, first.PackageFile);

        Assert.Equal(ImportFailure.AlreadyImportedDifferently, _admin.Packages.Import(second.ManifestFile, second.PackageFile).Failure);
        Assert.Equal(File.ReadAllBytes(first.ManifestFile), _admin.Packages.ReadManifest("1.0.1"));
    }

    [Fact]
    public void Gegenprobe_DieselbeDateiNochEinmalEinlesen_IstErlaubt()
    {
        var files = _kit.PackageFiles("1.0.1");
        _admin.Packages.Import(files.ManifestFile, files.PackageFile);

        Assert.True(_admin.Packages.Import(files.ManifestFile, files.PackageFile).Success);
    }

    [Theory]
    [InlineData("../x")]
    [InlineData("1.0")]
    [InlineData("1.0.1/../../x")]
    [InlineData("")]
    public void UngueltigeVersion_WirdNieZuEinemPfad(string version)
    {
        Assert.Throws<ArgumentException>(() => _admin.Packages.FolderFor(version));
    }

    [Fact]
    public void ManifestMitFalscherVersionImDateinamen_WirdVonDerVersionImManifestBestimmt()
    {
        var files = _kit.PackageFiles("1.0.1");

        var result = _admin.Packages.Import(files.ManifestFile, files.PackageFile);

        Assert.Equal("1.0.1", result.Manifest!.Version);
        Assert.True(Directory.Exists(Path.Combine(_admin.Dir, "pakete", "1.0.1")));
    }
}
