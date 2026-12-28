using HaelpMi.Core.Konfiguration;
using Xunit;

namespace HaelpMi.Core.Tests;

public sealed class EntfernteAuswahlTests
{
    private readonly List<Guid> _freigegeben = [];

    [Fact]
    public void VerschwundenerEintrag_GibtSeineSperreGenauEinmalFrei()
    {
        var entfernt = Guid.NewGuid();
        Guid? sperre = entfernt;

        Assert.True(EntfernteAuswahl.Verwerfen(entfernt, ref sperre, [Guid.NewGuid()], _freigegeben.Add));
        Assert.True(EntfernteAuswahl.Verwerfen(entfernt, ref sperre, [], _freigegeben.Add));

        Assert.Null(sperre);
        Assert.Equal([entfernt], _freigegeben);
    }

    [Fact]
    public void VorhandenerEintrag_BehaeltSeineSperre()
    {
        var da = Guid.NewGuid();
        Guid? sperre = da;

        Assert.False(EntfernteAuswahl.Verwerfen(da, ref sperre, [da], _freigegeben.Add));
        Assert.False(EntfernteAuswahl.Verwerfen(null, ref sperre, [da], _freigegeben.Add));

        Assert.Equal(da, sperre);
        Assert.Empty(_freigegeben);
    }
}
