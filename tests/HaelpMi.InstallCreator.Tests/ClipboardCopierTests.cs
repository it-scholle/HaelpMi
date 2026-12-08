using Xunit;

namespace HaelpMi.InstallCreator.Tests;

public class ClipboardCopierTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Vertrauliches_BleibtAusDemZwischenablageverlauf(bool vertraulich)
    {
        var inhalt = ClipboardCopier.Inhalt("erfunden", vertraulich);

        Assert.Equal("erfunden", inhalt.GetText());
        Assert.Equal(vertraulich, inhalt.GetDataPresent("ExcludeClipboardContentFromMonitorProcessing"));
    }
}
