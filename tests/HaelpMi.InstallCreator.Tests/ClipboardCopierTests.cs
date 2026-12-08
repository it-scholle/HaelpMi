using Xunit;

namespace HaelpMi.InstallCreator.Tests;

public class ClipboardCopierTests
{
    [Theory]
    [InlineData("erfunden", true)]
    [InlineData("erfunden", false)]
    [InlineData("", false)]
    public void Vertrauliches_BleibtAusDemZwischenablageverlauf(string text, bool vertraulich)
    {
        var inhalt = ClipboardCopier.Inhalt(text, vertraulich);

        Assert.Equal(text, inhalt.GetText());
        Assert.Equal(vertraulich, inhalt.GetDataPresent("ExcludeClipboardContentFromMonitorProcessing"));
    }
}
