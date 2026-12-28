using HaelpMi.Core.Konfiguration;
using HaelpMi.Core.Models;
using HaelpMi.Core.Vertrauen;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>#321: Liste aller Änderungen mit Zulassen/Sperren-Einträgen und die Meldung „Einstellungen für nicht aktualisierte PCs zu groß“ (Mockup Abschnitt 5).</summary>
public sealed class AenderungsListeTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
    private static readonly Guid Admin = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Geraet = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static Fingerabdruck Fp(char zeichen)
    {
        Assert.True(Fingerabdruck.TryParse(new string(zeichen, 64), out var fp));
        return fp;
    }

    private static SharedConfig MitZulassungUndSperre()
    {
        var c = new SharedConfig { ConfigVersion = 1 };
        GeraeteZulassung.Anwenden(c, new(DeviceApprovalAction.Approve, Geraet, "PC-0107", Fp('a'), false, Admin, "ADMIN-PC", "a.leiter"), T0.AddHours(2));
        GeraeteZulassung.Anwenden(c, new(DeviceApprovalAction.Block, Geraet, "PC-0107", Fp('b'), false, Admin, "ADMIN-PC", "a.leiter"), T0.AddHours(4));
        return c;
    }

    private static ConfigHistoryEntry Verlauf(int stunde, string feld = "Gruppe.Name", string? neu = "Büro", EditScopeKind art = EditScopeKind.Group) => new()
    {
        ScopeKind = art,
        ScopeId = Guid.NewGuid(),
        ChangedAtUtc = T0.AddHours(stunde),
        ChangedByUser = "m.muster",
        ChangedByDeviceId = Admin,
        FieldPath = feld,
        PreviousConfigSnapshotJson = "{}",
        NewValue = neu,
    };

    [Fact]
    public void Liste_FuehrtAenderungenUndGeraeteaktionenZusammen_NeuesteZuerst()
    {
        var pcs = new[] { new DeviceEntry { DeviceId = Admin, ComputerName = "ADMIN-PC" } };

        var zeilen = AenderungsListe.Baue(MitZulassungUndSperre(), [Verlauf(1), Verlauf(3, "AlarmProfil.Text", "Feuer", EditScopeKind.Profile)], pcs);

        Assert.Equal(4, zeilen.Count);
        Assert.Equal(["PC gesperrt: PC-0107", "Alarmart: AlarmProfil.Text → Feuer", "PC verifiziert: PC-0107", "Gruppe: Gruppe.Name → Büro"], zeilen.Select(z => z.Was));
        Assert.Equal(zeilen.OrderByDescending(z => z.ZeitpunktUtc), zeilen);
    }

    [Fact]
    public void Geraeteaktion_ZeigtWerPruefwoerterUndVollePruefnummer_AenderungZeigtKeineDetails()
    {
        var pcs = new[] { new DeviceEntry { DeviceId = Admin, ComputerName = "ADMIN-PC" } };
        var zeilen = AenderungsListe.Baue(MitZulassungUndSperre(), [Verlauf(1)], pcs);

        var sperre = zeilen[0];
        Assert.True(sperre.IstGeraeteaktion);
        Assert.Equal("a.leiter (ADMIN-PC)", sperre.Wer);
        Assert.Contains("Prüfwörter: " + string.Join(" · ", Pruefdarstellung.Woerter(Fp('b'))), sperre.Details);
        Assert.Contains(Pruefdarstellung.VollGruppiert(Fp('b')), sperre.Details);

        var aenderung = zeilen.Single(z => !z.IstGeraeteaktion);
        Assert.Equal("m.muster (ADMIN-PC)", aenderung.Wer);
        Assert.Equal(string.Empty, aenderung.Details);
    }

    [Fact]
    public void UnbekannterPc_ZeigtDieKurzeKennung_StattZuAbstuerzen()
    {
        var zeilen = AenderungsListe.Baue(new SharedConfig(), [Verlauf(1)], []);
        Assert.Equal("m.muster (11111111)", Assert.Single(zeilen).Wer);
    }

    [Fact]
    public void KleineKonfiguration_PasstInDieAlteForm_EineSehrGrosseNicht()
    {
        var klein = new SharedConfig { AlarmProfiles = [new AlarmProfile { Name = "Feuer" }] };
        Assert.False(AltgeraeteGroesse.ZuGross(klein));

        var gross = new SharedConfig();
        for (var i = 0; i < 400; i++)
        {
            gross.AlarmProfiles.Add(new AlarmProfile { Name = new string('x', 40), Text = new string('y', 40) });
        }

        Assert.True(AltgeraeteGroesse.ZuGross(gross));
    }

    [Fact]
    public void Betroffen_SindPcsMitAelterem_OderUnbekanntemStand()
    {
        var pcs = new[]
        {
            new DeviceEntry { DeviceId = Guid.NewGuid(), ComputerName = "PC-NEU", ProgramVersion = "1.0.0" },
            new DeviceEntry { DeviceId = Guid.NewGuid(), ComputerName = "PC-ALT", ProgramVersion = "0.46.1" },
            new DeviceEntry { DeviceId = Guid.NewGuid(), ComputerName = "PC-LEER", ProgramVersion = string.Empty },
        };

        Assert.Equal(["PC-ALT", "PC-LEER"], AltgeraeteGroesse.Betroffene(pcs, "1.0.0").Select(p => p.ComputerName));
    }
}
