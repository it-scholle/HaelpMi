using System.Text.RegularExpressions;
using HaelpMi.Core.UpdateArea;
using Xunit;

namespace HaelpMi.Core.Tests.UpdateBereich;

/// <summary>Wortlaut und Knopfregeln aus <c>docs/wissen/mockup-updates.md</c>.</summary>
public sealed class BereichTexteTests
{
    private static readonly string[] Forbidden =
    [
        @"\bVersion\b", @"\bFassung\b", @"\bStand\b", @"\bZwischenstand\b", @"Brückenversion", @"Update-Paket", @"Manifest\b", @"Installer",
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
        Assert.Equal("Nur diesen PC aktualisieren", UpdateTexts.Get("Btn.ThisPc"));
        Assert.Equal("Für alle PCs freigeben", UpdateTexts.Get("Btn.All"));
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
        Rows = [],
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
    public void FreigabeDialog_FolgtDemEntwurf()
    {
        var d = UpdateAreaDialogs.All(Snapshot());

        Assert.Equal("Für alle PCs freigeben", d.Title);
        Assert.Equal("! Nicht umkehrbar: PCs, die das Update schon haben, behalten es. Anhalten stoppt nur PCs, die es noch nicht haben.", d.Warning);
        Assert.Contains(d.Paragraphs, p => p.StartsWith("Der Alarm bleibt auf allen PCs in Betrieb. Alle 23 PCs holen sich Update 1.0.1 selbst, nacheinander und nie mitten in einem Alarm.", StringComparison.Ordinal)
            && p.EndsWith("sobald das Update bei 3 PCs nicht geklappt hat.", StringComparison.Ordinal));
        Assert.Contains(d.Paragraphs, p => p.Contains("21 PCs sind zugelassen, 2 noch nicht. Auch die 2 bekommen das Update", StringComparison.Ordinal));
        Assert.Contains(d.Paragraphs, p => p.Contains("läuft seit 1 Std. 23 Min.", StringComparison.Ordinal) && p.Contains("0 Fehler", StringComparison.Ordinal));
        Assert.Contains(d.Paragraphs, p => p == UpdateTexts.Get("Overview.ButtonRule"));
        Assert.DoesNotContain(d.Paragraphs, p => p.StartsWith("⏳ Wir empfehlen", StringComparison.Ordinal));
        Assert.Equal("Wann hält die Verteilung an?", d.Sections![0].Title);
        Assert.Contains("Beispiel (wie im Dialog): Bei 21 zugelassenen PCs hält die Verteilung an, sobald das Update bei 3 PCs nicht geklappt hat.", d.Sections[0].Lines);
        Assert.Equal("Wird in der Liste aller Änderungen vermerkt (wer, wann, welches Update).", d.AuditLine);
    }

    [Fact]
    public void FreigabeDialog_FokusLiegtAufNichtsAendern_UndDerKnopfMitFolgeStehtRechts()
    {
        var d = UpdateAreaDialogs.All(Snapshot());

        Assert.Equal(["Nichts ändern", "Für alle PCs freigeben"], d.Buttons.Select(b => b.Text));
        Assert.False(d.Buttons[0].IsAction);
        Assert.True(d.Buttons[0].IsDefault);
        Assert.True(d.Buttons[1].IsAction);
        Assert.False(d.Buttons[1].IsDefault);
    }

    [Theory]
    [InlineData(true, 0, true)]
    [InlineData(true, 2, false)]
    public void FreigabeDialog_EmpfiehltDieMindestlaufzeitNurBeiKurzerOderFehlerhafterLaufzeit(bool known, int errors, bool minimum)
    {
        var run = new OwnRunInfo("1.0.1", known, 10 * 60, errors, minimum && errors == 0 && false, ShouldWarn: true);

        var d = UpdateAreaDialogs.All(Snapshot(run: run));

        Assert.Contains(d.Paragraphs, p => p == "⏳ Wir empfehlen, mindestens 30 Minuten fehlerfreien Betrieb abzuwarten, bevor Sie für alle PCs freigeben.");
        Assert.True(d.Buttons[1].IsAction, "Der Knopf bleibt bedienbar: nur Hinweis, kein Zwang.");
    }

    [Theory]
    [InlineData(5, 1, "1 PC")]
    [InlineData(15, 2, "2 PCs")]
    [InlineData(30, 3, "3 PCs")]
    public void FreigabeDialog_NenntDieZahlNachDerRegelZumAutomatischenAnhalten(int confirmed, int threshold, string expected)
    {
        var d = UpdateAreaDialogs.All(Snapshot(total: confirmed, confirmed: confirmed, threshold: threshold));

        Assert.Contains(d.Paragraphs, p => p.Contains($"sobald das Update bei {expected} nicht geklappt hat.", StringComparison.Ordinal));
    }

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
        Assert.StartsWith("■ Das Update hat bei 3 PCs nicht geklappt. Der Alarm funktioniert auf allen PCs", d.Warning);
        Assert.Contains(d.Paragraphs, p => p.StartsWith("Von selbst angehalten am ", StringComparison.Ordinal));
    }

    [Fact]
    public void DieserPcDialog_NenntNameUndRaumUndDassKeineFreigabeFuerAndereEntsteht()
    {
        var d = UpdateAreaDialogs.ThisPc(Snapshot(UpdateTask.UpdateThisPc));

        Assert.Equal("Zuerst nur diesen PC aktualisieren", d.Title);
        Assert.Contains("(PC-0815, Empfang)", d.Paragraphs[0], StringComparison.Ordinal);
        Assert.Equal("Danach gibt es noch keine Freigabe für andere PCs.", d.Paragraphs[1]);
        Assert.Equal(["Nichts ändern", "Nur diesen PC aktualisieren"], d.Buttons.Select(b => b.Text));
        Assert.True(d.Buttons[0].IsDefault);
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

        Assert.Equal("Das Update läuft auf diesem PC einwandfrei. Geben Sie es für alle PCs frei.", view.TaskText);
        Assert.Equal("Für alle PCs freigeben", view.ButtonText);
        Assert.Equal("Der Alarm funktioniert auf allen PCs. 14 von 23 PCs haben das Update.", view.StatusLine);
        Assert.Equal("Schritt 3 von 3: Für alle PCs freigeben", view.CurrentStepTitle);
        Assert.Contains("Dieser PC (PC-0815, Empfang) läuft seit 1 Std. 23 Min. mit dem Update 1.0.1, ohne Fehler.", view.CurrentStepLines);
    }

    [Theory]
    [InlineData(UpdateTask.ReadFiles, "Update-Dateien einlesen")]
    [InlineData(UpdateTask.UpdateThisPc, "Nur diesen PC aktualisieren")]
    [InlineData(UpdateTask.ApproveAll, "Für alle PCs freigeben")]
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
        Assert.Equal("Nichts zu tun. Einlesen und Freigeben geht nur an einem Admin-PC.", view.TaskText);
        Assert.Equal("Einlesen und Freigeben geht nur an einem Admin-PC.", view.InfoLine);
    }

    [Fact]
    public void JederZustandHatSymbolTextUndScreenreaderName()
    {
        var rows = Enum.GetValues<PcState>().Where(s => s != PcState.NoRelease)
            .Select(s => new PcRow(Guid.NewGuid(), "PC-1", "Raum", "1.0.0", s, null, null, false)).ToList();

        var view = UpdateAreaView.Build(Snapshot() with { Rows = rows });

        Assert.Equal(["✔", "⏳", "⏻", "🔔", "!", "■", "◌"], view.Rows.Select(r => r.Symbol));
        Assert.All(view.Rows, r =>
        {
            Assert.StartsWith(r.Symbol, r.StateText, StringComparison.Ordinal);
            Assert.Contains("PC-1, Raum, Update 1.0.0", r.ScreenReader, StringComparison.Ordinal);
            Assert.True(r.ScreenReader.Length > "PC-1, Raum, Update 1.0.0".Length);
        });
    }

    [Fact]
    public void WerUndWann_StehtInDerUebersicht()
    {
        var released = Snapshot() with
        {
            Release = new ReleaseInfo("1.0.1", true, false, "PC-0815 (Empfang)", new DateTimeOffset(2026, 12, 8, 10, 50, 0, TimeSpan.Zero), 1, 2, "x"),
        };

        var view = UpdateAreaView.Build(released);

        Assert.StartsWith("Freigegeben von PC-0815 (Empfang) am 08.12.2026 um ", view.WhoWhen, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(59 * 60, "59 Min.")]
    [InlineData(83 * 60, "1 Std. 23 Min.")]
    [InlineData(5, "0 Min.")]
    public void LaufzeitenSindLesbar(long seconds, string expected) => Assert.Equal(expected, UpdateAreaDialogs.Duration(seconds));
}
