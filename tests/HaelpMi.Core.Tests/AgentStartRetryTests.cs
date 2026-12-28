using HaelpMi.Core.UpdateService;
using Xunit;

namespace HaelpMi.Core.Tests;

public class AgentStartRetryTests
{
    [Fact]
    public void Verschwundener_Agent_wird_neu_gestartet()
    {
        var ids = new Queue<int?>([100, 101]);
        var retries = new List<(int, int)>();

        var result = AgentStartRetry.Start(ids.Dequeue, id => id == 101, () => { }, 3, (a, id) => retries.Add((a, id)));

        Assert.Equal(101, result);
        Assert.Equal([(1, 100)], retries);
    }

    [Fact]
    public void Laufender_Agent_wird_nicht_wiederholt()
    {
        var starts = 0;

        var result = AgentStartRetry.Start(() => ++starts, _ => true, () => { }, 3);

        Assert.Equal(1, result);
        Assert.Equal(1, starts);
    }

    [Fact]
    public void Nach_dem_letzten_Versuch_kommt_die_letzte_ID_zurueck()
    {
        var starts = 0;

        var result = AgentStartRetry.Start(() => ++starts, _ => false, () => { }, 3);

        Assert.Equal(3, result);
        Assert.Equal(3, starts);
    }

    [Fact]
    public void Niemand_angemeldet_endet_ohne_Wiederholung()
    {
        var starts = 0;

        var result = AgentStartRetry.Start(() => { starts++; return null; }, _ => false, () => { }, 3);

        Assert.Null(result);
        Assert.Equal(1, starts);
    }
}
