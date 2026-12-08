using HaelpMi.Core.UpdateService;
using Xunit;

namespace HaelpMi.Core.Tests.UpdateDienst;

public sealed class DirectoryMirrorTests : IDisposable
{
    private readonly UpdateKit _kit = new();

    public void Dispose() => _kit.Dispose();

    private string Make(string name, params (string Path, string Content)[] files)
    {
        var root = Path.Combine(_kit.Directory, name);
        foreach (var (path, content) in files)
        {
            var full = Path.Combine(root, path);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, content);
        }

        Directory.CreateDirectory(root);
        return root;
    }

    [Fact]
    public void Spiegeln_KopiertAlles_UeberschreibtAendertes_UndEntferntWasInDerQuelleFehlt()
    {
        var source = Make("quelle", ("a.txt", "neu"), (Path.Combine("sub", "b.txt"), "b"));
        var target = Make("ziel", ("a.txt", "alt"), ("extra.txt", "x"), (Path.Combine("extraordner", "c.txt"), "c"));

        DirectoryMirror.Mirror(source, target);

        Assert.Equal("neu", File.ReadAllText(Path.Combine(target, "a.txt")));
        Assert.Equal("b", File.ReadAllText(Path.Combine(target, "sub", "b.txt")));
        Assert.False(File.Exists(Path.Combine(target, "extra.txt")));
        Assert.False(Directory.Exists(Path.Combine(target, "extraordner")));
    }

    [Fact]
    public void Spiegeln_LeereQuelle_LeertDasZiel()
    {
        var target = Make("ziel", ("a.txt", "alt"));

        DirectoryMirror.Mirror(Make("quelle"), target);

        Assert.Empty(Directory.GetFileSystemEntries(target));
    }

    [Fact]
    public void Groesse_ZaehltAlleDateien() =>
        Assert.Equal(3 + 5, DirectoryMirror.Size(Make("x", ("a", "abc"), (Path.Combine("d", "b"), "12345"))));

    [Fact]
    public void Umleitung_ImOrdner_WirdNichtVerfolgt_SondernBrichtAb()
    {
        if (OperatingSystem.IsWindows())
        {
            return; // Windows-Variante mit Junction: WindowsUpdateTests
        }

        var outside = Make("aussen", ("geheim.txt", "x"));
        var source = Make("quelle", ("a.txt", "a"));
        Directory.CreateSymbolicLink(Path.Combine(source, "link"), outside);

        Assert.Throws<InvalidOperationException>(() => DirectoryMirror.Mirror(source, Path.Combine(_kit.Directory, "ziel")));
        Assert.False(File.Exists(Path.Combine(_kit.Directory, "ziel", "link", "geheim.txt")));
    }
}
