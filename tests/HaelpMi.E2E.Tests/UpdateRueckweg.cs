using System.Security.Cryptography;
using HaelpMi.Core.Storage;
using HaelpMi.Core.UpdateArea;
using Xunit;

namespace HaelpMi.E2E.Tests;

/// <summary>
/// T53 und T62: Ein echt signiertes, aber defektes Paket (Nutzlast mit falscher Agent-Version, der Selbsttest scheitert) wird nur auf A
/// installiert („Nur diesen PC“). Erwartet: Der Dienst spielt den alten Stand zurück (Programmordner, Registry-Eintrag, Dienst, Agent),
/// das Journal ist abgeräumt, die Version steht als gescheitert im Dienst, B und C bleiben unberührt. Bei T62 liegen vorher
/// Verzeichnisverknüpfungen (Junctions) an Stellen im Datenordner der Nutzer, die ein Nutzer ohne Adminrechte anlegen kann; der
/// Dienst darf dort nie lesen oder schreiben.
/// </summary>
internal static class UpdateRueckweg
{
    private static readonly TimeSpan StartFrist = TimeSpan.FromMinutes(3);

    /// <summary>Verknüpfungen im Datenordner der Nutzer, die auf einen Ordner mit Köderdatei zeigen.</summary>
    private sealed class JunctionFalle : IDisposable
    {
        // Namen, die ein Update-Mechanismus für Sicherung und Zwischenlager nehmen könnte.
        private static readonly string[] Namen = ["backup", "package", "staging", "journal", "update-backup"];

        private readonly string _koeder = Path.Combine(Path.GetTempPath(), "haelpmi-e2e-junction-" + Guid.NewGuid().ToString("N"));
        private readonly List<string> _links = [];
        private readonly Dictionary<string, string> _vorher;

        public JunctionFalle()
        {
            Directory.CreateDirectory(_koeder);
            File.WriteAllText(Path.Combine(_koeder, "koeder.txt"), "unberuehrt");
            _vorher = Abbild();
            foreach (var name in Namen)
            {
                var link = Path.Combine(AppPaths.RootFolder, name);
                if (Path.Exists(link))
                {
                    continue;
                }

                var ergebnis = Prozess.Ausfuehren("cmd.exe", $"/c mklink /J \"{link}\" \"{_koeder}\"");
                Assert.True(ergebnis.ExitCode == 0, $"Die Verknüpfung {link} wurde nicht angelegt: {ergebnis.Ausgabe}");
                _links.Add(link);
            }

            Assert.NotEmpty(_links);
        }

        private Dictionary<string, string> Abbild() => Directory.EnumerateFileSystemEntries(_koeder, "*", SearchOption.AllDirectories)
            .ToDictionary(p => Path.GetRelativePath(_koeder, p), p => File.Exists(p) ? Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(p))) : "<Ordner>");

        public void PruefeUnberuehrt()
        {
            var jetzt = Abbild();
            Assert.True(_vorher.Count == jetzt.Count && _vorher.All(e => jetzt.TryGetValue(e.Key, out var h) && h == e.Value),
                $"Hinter den Verknüpfungen wurde etwas verändert (vorher: {string.Join(", ", _vorher.Keys)}; jetzt: {string.Join(", ", jetzt.Keys)}). Der Update-Dienst fasst den Datenordner der Nutzer an.");
            Assert.All(_links, l => Assert.True(Directory.Exists(l), $"Die Verknüpfung {l} wurde entfernt oder ersetzt."));
        }

        public void Dispose()
        {
            foreach (var link in _links)
            {
                try
                {
                    // Ohne Rekursion: entfernt nur die Verknüpfung, nicht den Inhalt dahinter.
                    Directory.Delete(link, recursive: false);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Prozess.Ausfuehren("cmd.exe", $"/c rmdir \"{link}\"");
                }
            }

            try
            {
                Directory.Delete(_koeder, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Nur Aufräumen im Temp-Ordner; ein Rest stört keinen Test.
            }
        }
    }

    /// <summary>Wartet, bis der Dienst das Update angenommen hat (Phase oder Ergebnis der Version); sonst ist die Freigabe nie angekommen.</summary>
    public static async Task WarteAufUpdateStartAsync(string version, string wer)
    {
        HaelpMi.Core.UpdateService.ServiceStatus? status = null;
        await HaelpMiApp.WarteBisAsync(() =>
        {
            status = UpdateKette.TryStatus();
            return status is not null && (status.UpdatePhase is not null || status.LastResult?.Version == version || status.InstalledVersion == version);
        }, StartFrist, () => $"{wer}: Der Dienst nimmt das Update {version} nach {StartFrist} nicht an (Phase: {status?.UpdatePhase}, Ergebnis: {status?.LastResult}, Audit: {UpdateKette.DienstAudit(8)}).");
    }

    /// <summary>A: T53 (<paramref name="mitJunctions"/> false) und T62 (true) mit dem Paket <paramref name="paketName"/>.</summary>
    public static async Task RueckwegAufAAsync(string paketName, string praefix, bool mitJunctions)
    {
        if (!UpdateKette.Pruefbar())
        {
            return;
        }

        var paket = UpdateKette.LiesPaket(paketName);
        UpdateKette.StelleDienstSicher("A");
        var alt = UpdateKette.InstallierteVersion()!;
        Assert.NotEqual(paket.Version, alt);

        using var falle = mitJunctions ? new JunctionFalle() : null;
        await UpdateKette.LiesEinAsync(paket);
        Rendezvous.Signal($"{praefix}-gestartet", paket.Version);
        var freigabeDatei = Path.Combine(E2EUmgebung.Wurzel, $"freigabe-{praefix}.bin");

        // Der Agent endet für die Installation; ob die Antwort noch ankommt, ist offen. Entscheidend ist, dass der Dienst das Update annimmt.
        var antwort = await UpdateKette.Bereich.SendAsync(new UpdateAreaRequest(UpdateAreaAction.ApproveThisPc));
        if (antwort is not null)
        {
            Assert.True(antwort.Ok, $"„Nur diesen PC aktualisieren“ wird abgelehnt: {antwort.Code} ({antwort.Detail}).");
        }

        // Die Freigabe dieses Laufs für spätere Wiederholungsangriffe (T60).
        File.WriteAllBytes(freigabeDatei, UpdateKette.LiesGeltendeFreigabe());
        await WarteAufUpdateStartAsync(paket.Version, "A");
        await UpdateKette.FotoUpdatesReiterAsync($"{praefix}-u8a-updates-wird-installiert");
        var status = await UpdateKette.WarteAufRueckwegAsync(paket.Version, alt, "A");
        await UpdateKette.FotoUpdatesReiterAsync($"{praefix}-u8b-updates-fehler-rueckweg");
        Assert.False(string.IsNullOrWhiteSpace(status.LastResult!.Code), "Der Dienst meldet keinen Fehlercode zum gescheiterten Update.");
        Assert.True(UpdateKette.DienstAudit(120).Contains(paket.Version, StringComparison.Ordinal), "Das Audit-Protokoll des Dienstes nennt das gescheiterte Update nicht.");
        falle?.PruefeUnberuehrt();
        Rendezvous.Signal($"{praefix}-fertig", alt);
    }

    /// <summary>B und C: Ein Update „nur für A“ darf bei ihnen nichts auslösen.</summary>
    public static async Task BleibtUnveraendertAsync(string praefix, string wer)
    {
        if (!UpdateKette.Pruefbar())
        {
            return;
        }

        var version = UpdateKette.InstallierteVersion();
        await Rendezvous.WaitForAsync($"{praefix}-gestartet", ZweiGeraete.GegenseiteTimeout);
        await Rendezvous.WaitForAsync($"{praefix}-fertig", UpdateKette.EigenesUpdate + TimeSpan.FromMinutes(6));
        Assert.Equal(version, UpdateKette.InstallierteVersion());
        Assert.Equal(version, UpdateKette.AgentDateiVersion());
        var status = await UpdateKette.DienstStatusAsync();
        Assert.Null(status.UpdatePhase);
        Assert.Equal(version, status.InstalledVersion);
        Assert.Empty(status.FailedVersions);
        Assert.True(Prozess.LaeuftInEigenerSitzung(HaelpMiApp.AgentProzess), $"{wer}: Der Agent läuft nicht mehr.");
    }
}
