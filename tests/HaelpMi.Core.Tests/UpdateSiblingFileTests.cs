using HaelpMi.Core.UpdateArea;
using Xunit;

namespace HaelpMi.Core.Tests;

public class UpdateSiblingFileTests
{
    [Fact]
    public void Exe_liefert_Manifest_im_selben_Ordner()
    {
        var dir = Path.Combine(Path.GetTempPath(), "upd");
        var chosen = Path.Combine(dir, "HaelpMi-Update-1.0.6.exe");
        var pair = UpdateSiblingFile.Pair(chosen);
        Assert.Equal((chosen, Path.Combine(dir, "HaelpMi-Update-1.0.6.manifest")), pair);
    }

    [Fact]
    public void Manifest_liefert_Exe_im_selben_Ordner_unabhaengig_von_Gross_Klein()
    {
        var dir = Path.Combine(Path.GetTempPath(), "upd");
        var chosen = Path.Combine(dir, "HaelpMi-Update-1.0.6.MANIFEST");
        var pair = UpdateSiblingFile.Pair(chosen);
        Assert.Equal((Path.Combine(dir, "HaelpMi-Update-1.0.6.exe"), chosen), pair);
    }

    [Theory]
    [InlineData("update.zip")]
    [InlineData("update")]
    public void Andere_Dateien_haben_keine_Schwesterdatei(string name)
    {
        Assert.Null(UpdateSiblingFile.Pair(Path.Combine(Path.GetTempPath(), name)));
        Assert.False(UpdateSiblingFile.IsUpdateFile(name));
    }
}
