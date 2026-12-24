using System.Text.RegularExpressions;
using HaelpMi.Core.UpdateArea;
using Xunit;

namespace HaelpMi.Core.Tests.UpdateBereich;

/// <summary>Wortlaut und Knopfregeln aus <c>docs/wissen/mockup-updates.md</c>.</summary>
public sealed class BereichTexteTests
{
    // „Version“ ist seit Nr. 437 (Hannes, 19.12.2026) ausdrücklich erlaubt und steht in der Spalte „Version“.
    private static readonly string[] Forbidden =
    [
        @"\bFassung\b", @"\bStand\b", @"\bZwischenstand\b", @"Brückenversion", @"Update-Paket", @"Manifest\b", @"Installer",
        @"signiert", @"bestätigt", @"Epoche", @"Prüfnummer", @"Admin-Schlüssel", @"Selbsttest", @"Rollback", @"Rückweg", @"\bWelle\b", @"Rollout",
        @"PC mit Admin-Rechten", @"Verteiler",
    ];

    private static bool IsTechnical(string key) =>
        key.StartsWith("Tech.", StringComparison.Ordinal) || key.EndsWith(".Code", StringComparison.Ordinal)
        || key.StartsWith("Import.Reason.", StringComparison.Ordinal) || key.StartsWith("Msg.", StringComparison.Ordinal) && key.EndsWith(".Tech", StringComparison.Ordinal);

    [Fact]
    public void KeinTextBenutztEinVerbotenesWort()
    {
        // „gleicht gerade seinen Stand ab“ steht so im freigegebenen Entwurf (Abschnitt 10). Die Meldungen unten rechts („Neue Version wird eingespielt“)
        // stehen im Wortlaut von Hannes (Ticket 445); sie unterliegen der Wortliste nicht.
        foreach (var key in UpdateTexts.Keys().Where(k => !IsTechnical(k) && !k.StartsWith("Toast.", StringComparison.Ordinal) && k != "Overview.SyncingAdmin" && k != "Overview.ShownState" && k != "Task.Syncing.Text"))
        {
            var text = UpdateTexts.Get(key);
            foreach (var pattern in Forbidden)
            {
                Assert.False(Regex.IsMatch(text, pattern), $"{key}: „{pattern}“ in „{text}“");
            }
        }
    }

    [Fact]
    public void JederTextIstGefuellt_UndKeinPlatzhalterWurdeVergessen()
    {
        foreach (var key in UpdateTexts.Keys())
        {
            var text = UpdateTexts.Get(key);
            Assert.False(string.IsNullOrWhiteSpace(text), key);
            Assert.DoesNotContain("TODO", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void DerKontaktPlatzhalterBleibtImText_UndWirdDurchDenKontaktErsetzt()
    {
        Assert.Contains(UpdateTexts.ContactPlaceholder, UpdateTexts.Get("Help.NoIt"), StringComparison.Ordinal);
        Assert.Equal("Haben Sie keine eigene IT? Dann wenden Sie sich an Frau Muster, 0123-45.", UpdateTexts.NoOwnIt("Frau Muster, 0123-45"));
        Assert.Equal("Der Kontakt Ihres Installationspartners steht in den Unterlagen zur Installation.", UpdateTexts.NoOwnIt(null));
        Assert.Equal(UpdateTexts.NoOwnIt(null), UpdateTexts.NoOwnIt("  "));
    }

    [Fact]
    public void DieFestenKnopfnamenStehenWieImEntwurf()
    {
        Assert.Equal("Update-Dateien einlesen", UpdateTexts.Get("Btn.Import"));
        Assert.Equal("Aktualisieren", UpdateTexts.Get("Btn.ThisPc"));
        Assert.Equal("Alle aktualisieren", UpdateTexts.Get("Btn.All"));
        Assert.Equal("Verteilung anhalten", UpdateTexts.Get("Btn.Stop"));
        Assert.Equal("Erneut freigeben", UpdateTexts.Get("Btn.Resign"));
        Assert.Equal("Nichts ändern", UpdateTexts.Get("Btn.Nothing"));
        Assert.Equal("Später entscheiden", UpdateTexts.Get("Btn.Later"));
        Assert.Equal("Anhalten für alle PCs bestätigen", UpdateTexts.Get("Btn.ConfirmStop"));
    }

    [Fact]
    public void DieMeldungenAmPcSindKurz_UndEsGibtKeinenHinweisDialogMehr()
    {
        foreach (var kind in Enum.GetValues<UpdateToastKind>())
        {
            Assert.InRange(UpdateToastModel.TextFor(kind).Length, 1, 60);
        }

        Assert.DoesNotContain(UpdateTexts.Keys(), k => k.StartsWith("Notice.", StringComparison.Ordinal));
    }

    [Fact]
    public void KeinKnopfHeisstOkWeiterOderAbbrechen()
    {
        foreach (var key in UpdateTexts.Keys().Where(k => k.StartsWith("Btn.", StringComparison.Ordinal)))
        {
            Assert.DoesNotContain(UpdateTexts.Get(key), new[] { "OK", "Weiter", "Stimmt", "Abbrechen" });
        }
    }

    private static UpdateAreaSnapshot Snapshot(
        UpdateTask task = UpdateTask.ApproveAll, int total = 23, int confirmed = 21, int threshold = 3, OwnRunInfo? run = null, AutoHaltInfo? halt = null,
        string? contact = null) => new()
    {
        CreatedAt = new DateTimeOffset(2026, 12, 8, 12, 3, 0, TimeSpan.Zero),
        IsAdminPc = true,
        CanAdminister = true,
        Task = task,
        OwnName = "PC-0815",
        OwnRoom = "Empfang",
        InstalledVersion = "1.0.1",
        Imported = [new ImportedUpdate("1.0.1", "0.48.0", 100, "a", "b")],
        NewestImported = "1.0.1",
        OwnRun = run ?? new OwnRunInfo("1.0.1", true, 83 * 60, 0, true, false),
        AutoHalt = halt,
        Rows = [new PcRow(Guid.NewGuid(), "PC-2", "Büro", "1.0.0", PcState.NoRelease, null, null, false)],
        TotalPcs = total,
        ConfirmedPcs = confirmed,
        UpToDatePcs = 14,
        HaltThreshold = threshold,
        AdminPcCount = 1,
        Syncing = false,
        ServiceReachable = true,
        TechnicalLines = ["Zeile"],
        SupportContact = contact,
    };

    [Fact]
    public void AnhaltenDialog_FokusLiegtAufDemAnhaltenKnopfRechts()
    {
        var d = UpdateAreaDialogs.Stop(Snapshot(UpdateTask.Running));

        Assert.Equal(["Nichts ändern", "Verteilung anhalten"], d.Buttons.Select(b => b.Text));
        Assert.True(d.Buttons[1].IsDefault);
        Assert.False(d.Buttons[0].IsDefault);
        Assert.Equal("! Neu starten geht nur mit einer neuen Freigabe und dauert etwa 15 Minuten plus etwa eine halbe Minute je PC (Richtwerte).", d.Warning);
    }

    [Fact]
    public void AutomatischAngehaltenDialog_HatDreiKnoepfeUndFokusAufDerBestaetigung()
    {
        var halt = new AutoHaltInfo("1.0.1", new DateTimeOffset(2026, 12, 8, 12, 10, 0, TimeSpan.Zero).ToUniversalTime(), 3);

        var d = UpdateAreaDialogs.AutoHalted(Snapshot(UpdateTask.AutoHalted, halt: halt));

        Assert.Equal(["Später entscheiden", "Fehlgeschlagene PCs ansehen", "Anhalten für alle PCs bestätigen"], d.Buttons.Select(b => b.Text));
        Assert.Equal("Anhalten für alle PCs bestätigen", d.Buttons.Single(b => b.IsDefault).Text);
        Assert.StartsWith("Das Update hat bei 3 PCs nicht geklappt. Der Alarm funktioniert auf allen PCs", d.Warning);
        Assert.Contains(d.Paragraphs, p => p.StartsWith("Von selbst angehalten am ", StringComparison.Ordinal));
    }

    [Fact]
    public void JederFehlertextNenntDenAlarm_UndEndetMitDemHilfeSatz()
    {
        foreach (var code in new[]
        {
            UpdateAreaCode.ImportMismatch, UpdateAreaCode.ImportInvalid, UpdateAreaCode.ImportDifferent, UpdateAreaCode.ImportIo, UpdateAreaCode.NoAdminKey,
            UpdateAreaCode.OwnPcNotUpdated, UpdateAreaCode.TrustOld, UpdateAreaCode.TrustInvalid, UpdateAreaCode.TrustForeign, UpdateAreaCode.TrustServiceFailed, UpdateAreaCode.Failed,
        })
        {
            var text = UpdateAreaDialogs.ErrorText(code, "[Kontakt Installationspartner]");
            Assert.Contains("Der Alarm funktioniert", text, StringComparison.Ordinal);
            Assert.EndsWith("Haben Sie keine eigene IT? Dann wenden Sie sich an [Kontakt Installationspartner].", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void OhneKontakt_VerweistDerHilfeSatzAufDieUnterlagen()
    {
        var text = UpdateAreaDialogs.ErrorText(UpdateAreaCode.ImportIo, contact: null);

        Assert.EndsWith("Der Kontakt Ihres Installationspartners steht in den Unterlagen zur Installation.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void AnsichtInDerErstenZeile_EntsprichtDemEntwurf()
    {
        var snapshot = Snapshot(UpdateTask.ApproveAll);

        var view = UpdateAreaView.Build(snapshot);

        Assert.Equal("Version 1.0.1 ausrollen", view.TaskText);
        Assert.Equal("Alle aktualisieren", view.ButtonText);
    }

    [Theory]
    [InlineData(UpdateTask.ReadFiles, "Update-Dateien einlesen")]
    [InlineData(UpdateTask.UpdateThisPc, "Alle aktualisieren")]
    [InlineData(UpdateTask.ApproveAll, "Alle aktualisieren")]
    [InlineData(UpdateTask.Running, "Verteilung anhalten")]
    [InlineData(UpdateTask.AutoHalted, "Anhalten für alle PCs bestätigen")]
    [InlineData(UpdateTask.Resign, "Erneut freigeben")]
    public void ProAufgabeGibtEsGenauEinenKnopf(UpdateTask task, string button)
    {
        var view = UpdateAreaView.Build(Snapshot(task));

        Assert.Equal(button, view.ButtonText);
    }

    [Fact]
    public void OhneAdminRechte_FehlenAlleKnoepfeUndDerHinweisStehtUeberDerListe()
    {
        var view = UpdateAreaView.Build(Snapshot(UpdateTask.NoAdmin) with { CanAdminister = false });

        Assert.Null(view.ButtonText);
        Assert.Equal("Nur am Admin-PC möglich.", view.TaskText);
    }

    [Fact]
    public void JederZustandHatSymbolUndScreenreaderName_AktuellHatKeines()
    {
        var rows = Enum.GetValues<PcState>().Where(s => s != PcState.NoRelease)
            .Select(s => new PcRow(Guid.NewGuid(), "PC-1", "Raum", "1.0.0", s, null, null, false)).ToList();

        var view = UpdateAreaView.Build(Snapshot() with { Rows = rows });

        // Reihenfolge wie PcState: aktuell, ausstehend, läuft, offline, Alarm, Fehler, wird geprüft, angehalten, nicht verifiziert, keine Rückmeldung.
        Assert.Equal(["", "Hourglass", "RefreshCw", "Hourglass", "Hourglass", "TriangleAlert", "Hourglass", "Hourglass", "Hourglass", "TriangleAlert"],
            view.Rows.Select(r => r.Symbol));
        Assert.All(view.Rows, r =>
        {
            Assert.Contains("PC-1, Raum, Version 1.0.0", r.ScreenReader, StringComparison.Ordinal);
            Assert.True(r.ScreenReader.Length > "PC-1, Raum, Version 1.0.0".Length);
            Assert.Equal(r.Symbol.Length > 0, r.Help.Length > 0);
            Assert.Equal("v 1.0.0", r.VersionText);
        });
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(1, "1 PC fehlgeschlagen")]
    [InlineData(2, "2 PCs fehlgeschlagen")]
    public void DieKarteNenntDieZahlDerFehlgeschlagenenPcs(int fehler, string? erwartet)
    {
        var rows = Enumerable.Range(0, 3)
            .Select(i => new PcRow(Guid.NewGuid(), "PC-1", "Raum", "1.0.0", i < fehler ? PcState.Failed : PcState.Pending, i < fehler ? "PaketVeraendert" : null, null, false))
            .ToArray();

        Assert.Equal(erwartet, UpdateAreaView.Build(Snapshot(UpdateTask.Running) with { Rows = rows }).FailedText);
    }

    [Fact]
    public void DerLoesungsdialog_WidersprichtSichNichtBeimNeustart()
    {
        var row = new PcRow(Guid.NewGuid(), "PC-1", "Raum", "1.0.0", PcState.Failed, "SelbsttestFehlgeschlagen", null, false);

        var text = string.Join(" ", UpdateAreaDialogs.Solution(Snapshot(), row).Paragraphs);

        Assert.DoesNotContain("Starten Sie", text, StringComparison.Ordinal);
        Assert.Contains("Ein Neustart ändert daran nichts.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void DerFehlergrundStehtInDerKurzhilfe()
    {
        var rows = new[] { new PcRow(Guid.NewGuid(), "PC-1", "Raum", "1.0.0", PcState.Failed, "PaketVeraendert", null, false) };

        var row = UpdateAreaView.Build(Snapshot() with { Rows = rows }).Rows.Single();

        Assert.Contains("beschädigt", row.Help, StringComparison.Ordinal);
        Assert.True(row.HasSolution);
    }

    [Fact]
    public void EigenerPc_ZeigtLaufUndFehlschlag_AuchOhneFreigabeFuerAlle()
    {
        var rows = new[] { new PcRow(Guid.NewGuid(), "PC-0815", "Empfang", "1.0.0", PcState.NoRelease, null, null, true) };

        var running = UpdateAreaView.Build(Snapshot(UpdateTask.UpdateThisPc) with { Rows = rows, OwnUpdateRunning = true });
        var failed = UpdateAreaView.Build(Snapshot(UpdateTask.ReadFiles) with { Rows = rows, OwnFailedVersion = "1.0.1", OwnFailureCode = "PaketVeraendert" });

        Assert.Equal("RefreshCw", running.Rows.Single().Symbol);
        Assert.Equal("TriangleAlert", failed.Rows.Single().Symbol);
    }

    [Fact]
    public void SindAllePcsAktuell_GibtEsKeinenKnopfFuerAlle()
    {
        var rows = new[] { new PcRow(Guid.NewGuid(), "PC-2", "Büro", "1.0.1", PcState.NoRelease, null, null, false) };

        var view = UpdateAreaView.Build(Snapshot() with { Rows = rows });

        Assert.Null(view.ButtonText);
        Assert.Equal("Version 1.0.1 ist auf allen PCs.", view.TaskText);
        Assert.Equal("Update-Dateien einlesen", view.SecondaryButtonText);
    }

    [Theory]
    [InlineData(59 * 60, "59 Min.")]
    [InlineData(83 * 60, "1 Std. 23 Min.")]
    [InlineData(5, "0 Min.")]
    public void LaufzeitenSindLesbar(long seconds, string expected) => Assert.Equal(expected, UpdateAreaDialogs.Duration(seconds));
}
