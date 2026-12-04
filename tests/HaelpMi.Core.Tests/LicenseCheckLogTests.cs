using System.Text.Json;
using HaelpMi.Core.Diagnostics;
using HaelpMi.Core.Licensing;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>Betriebs-Log der Lizenz-Nachprüfung: nachvollziehbar, aber ohne Schlüssel, Signatur oder Kundengruppe.</summary>
public sealed class LicenseCheckLogTests : IDisposable
{
    private static readonly DateTime Jetzt = new(2026, 12, 4, 17, 20, 41, DateTimeKind.Utc);
    private static readonly Guid Kundengruppe = Guid.Parse("0b9a3c1e-5d7f-4a2b-9c8d-112233445566");
    private const string Signatur = "U2lnbmF0dXJHZWhlaW0=";

    private readonly string _ordner = Path.Combine(Path.GetTempPath(), "HaelpMiLizenzLog_" + Guid.NewGuid().ToString("N"));

    public LicenseCheckLogTests() => Directory.CreateDirectory(_ordner);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_ordner, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // nur Aufräumen des Temp-Ordners
        }
    }

    private static LicenseCheckResult Ergebnis(LicenseStatus status, DateTime ablaufUtc) =>
        new(status, new License(Kundengruppe, LicenseTier.Custom, 5, Jetzt.AddDays(-10), ablaufUtc, Signatur));

    [Fact]
    public void Pruefung_NachAblauf_NenntZeitpunkteStufenUndHinweis()
    {
        var ergebnis = Ergebnis(LicenseStatus.Expired, Jetzt.AddSeconds(-1));

        var meldung = LicenseCheckLog.Pruefung("Timer", ergebnis, LicenseWarningLevel.ExpiringSoon, LicenseWarningLevel.Expired,
            hinweisFaellig: true, ohneHinweisGrund: null, Jetzt.AddDays(1), Jetzt);

        Assert.Equal(
            "Lizenz-Nachprüfung (Timer): Status Expired, seit 0 d 00:00:01 abgelaufen (Ablauf 2026-12-04T17:20:40Z), "
            + "Warnstufe ExpiringSoon -> Expired, Hinweis fällig: ja, nächste Prüfung 2026-12-05T17:20:41Z.",
            meldung);
    }

    [Fact]
    public void Pruefung_BeimStart_OhneVorherigeStufeUndMitRestlaufzeit()
    {
        var ergebnis = Ergebnis(LicenseStatus.Valid, Jetzt.AddDays(2).AddMinutes(6).AddSeconds(5));

        var meldung = LicenseCheckLog.Pruefung("Start", ergebnis, null, LicenseWarningLevel.ExpiringSoon,
            hinweisFaellig: false, "Start durch den Installer", Jetzt.AddHours(1), Jetzt);

        Assert.Contains("Restlaufzeit 2 d 00:06:05", meldung, StringComparison.Ordinal);
        Assert.Contains("Warnstufe - -> ExpiringSoon", meldung, StringComparison.Ordinal);
        Assert.Contains("Hinweis fällig: nein (Start durch den Installer)", meldung, StringComparison.Ordinal);
    }

    [Fact]
    public void Pruefung_OhneLizenz_HatKeineRestlaufzeit()
    {
        var meldung = LicenseCheckLog.Pruefung("Start", new LicenseCheckResult(LicenseStatus.Missing, null), null, LicenseWarningLevel.Missing,
            hinweisFaellig: true, null, Jetzt.AddDays(1), Jetzt);

        Assert.Contains("Status Missing, Restlaufzeit -,", meldung, StringComparison.Ordinal);
    }

    [Fact]
    public void Hinweis_AngezeigtUndNichtAngezeigt()
    {
        Assert.Equal("Lizenz-Hinweis angezeigt (Warnstufe Expired, ohne „Dashboard öffnen“).",
            LicenseCheckLog.HinweisAngezeigt(LicenseWarningLevel.Expired, mitDashboardKnopf: false));
        Assert.Equal("Lizenz-Hinweis fällig (Warnstufe Expired), aber nicht angezeigt: Fenster ist nach dem Öffnen nicht sichtbar.",
            LicenseCheckLog.HinweisNichtAngezeigt(LicenseWarningLevel.Expired, "Fenster ist nach dem Öffnen nicht sichtbar"));
        Assert.Equal("Offener Lizenz-Hinweis geschlossen, Warnstufe ExpiringSoon -> None.",
            LicenseCheckLog.HinweisGeschlossen(LicenseWarningLevel.ExpiringSoon, LicenseWarningLevel.None));
    }

    [Fact]
    public void LogZeile_EnthaeltWederSchluesselNochSignaturNochKundengruppe()
    {
        var ergebnis = Ergebnis(LicenseStatus.Expired, Jetzt.AddSeconds(-1));
        var log = new BetriebsLog(new BetriebsLogOptionen(_ordner, "agent"));

        log.Schreibe(LogStufe.Info, LicenseCheckLog.Modul, LicenseCheckLog.Pruefung("Timer", ergebnis, LicenseWarningLevel.ExpiringSoon,
            LicenseWarningLevel.Expired, hinweisFaellig: true, null, Jetzt.AddDays(1), Jetzt));
        log.Schreibe(LogStufe.Info, LicenseCheckLog.Modul, LicenseCheckLog.HinweisAngezeigt(LicenseWarningLevel.Expired, mitDashboardKnopf: true));
        log.Schreibe(LogStufe.Warnung, LicenseCheckLog.Modul, LicenseCheckLog.HinweisNichtAngezeigt(LicenseWarningLevel.Expired, "Test"));
        Assert.True(log.Aufraeumen.Wait(TimeSpan.FromSeconds(10)), "Aufräumen nicht nach 10 s fertig.");

        var zeilen = File.ReadAllLines(Path.Combine(_ordner, "agent.log"));
        Assert.Equal(3, zeilen.Length);
        var stufen = zeilen.Select(z => JsonDocument.Parse(z).RootElement).Select(e => (e.GetProperty("stufe").GetString(), e.GetProperty("modul").GetString()));
        Assert.Equal(new (string?, string?)[] { ("INFO", "Lizenz"), ("INFO", "Lizenz"), ("WARNUNG", "Lizenz") }, stufen);
        var schluessel = LicenseKeyText.Encode(ergebnis.License!);
        foreach (var zeile in zeilen)
        {
            Assert.DoesNotContain(Signatur, zeile, StringComparison.Ordinal);
            Assert.DoesNotContain(schluessel, zeile, StringComparison.Ordinal);
            Assert.DoesNotContain(Kundengruppe.ToString(), zeile, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(Kundengruppe.ToString("N"), zeile, StringComparison.OrdinalIgnoreCase);
        }
    }
}
