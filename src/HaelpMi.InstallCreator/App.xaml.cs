using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using HaelpMi.InstallCreator.Kundendaten;

namespace HaelpMi.InstallCreator;

/// <summary>
/// Entwickler-only Tool (Task "Install-Creator", FR-35/FR-49): erzeugt pro Kunde ein
/// zusammengehöriges Admin-/User-Installer-Paar mit gemeinsamer Kunden-/Gruppen-ID, indem
/// es ISCC.exe (Inno Setup Compiler, Version 6 oder 7) mit entsprechenden /D-Parametern aufruft. Läuft nie
/// beim Kunden, ist kein Teil der ausgelieferten Payload.
/// </summary>
public partial class App : System.Windows.Application
{
    private static readonly TimeSpan AbmeldeZeitlimit = TimeSpan.FromSeconds(15);

    // Deutlich länger als das Zeitlimit eines bw-Befehls.
    private static readonly TimeSpan BwResteMindestalter = TimeSpan.FromMinutes(10);

    private BwTresor? _tresor;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Absturzberichte ohne Heap: Dort lägen Master-Passwort, Sitzung und private Schlüssel.
        WerSetFlags(WerFaultReportingFlagNoHeap);
        CrashLogger.InstallProcessWideHooks();
        DispatcherUnhandledException += (_, args) =>
        {
            CrashLogger.Log("DispatcherUnhandledException", args.Exception);
            // Ein Entwickler-Werkzeug, das mitten in einer Kunden-Auslieferung wegstirbt,
            // ist schlimmer als eines, das nach einem geloggten Fehler einfach weiterläuft -
            // eingetragener Kundenname und Passwort des letzten Installers bleiben so erhalten.
            args.Handled = true;
        };

        _ = Task.Run(() => ResteLoeschenAsync("Reste der Bitwarden-CLI löschen", () => BwProzess.ResteLoeschenAsync(Path.GetTempPath(), BwResteMindestalter)));
        _ = Task.Run(() => ResteLoeschenAsync("Schlüsseldateien eines abgebrochenen Builds löschen", () => Baudaten.ResteLoeschenAsync(Path.GetTempPath())));

        try
        {
            // Das Schließen des Anmeldefensters darf das Programm nicht beenden, bevor das Hauptfenster steht.
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var anmeldung = new AnmeldeFenster();
            InDenVordergrund(anmeldung);
            var angemeldet = anmeldung.ShowDialog() == true;
            _tresor = anmeldung.Ansicht.Tresor;
            if (!angemeldet || anmeldung.Ansicht.Speicher is not { } speicher)
            {
                Shutdown();
                return;
            }

            var window = new MainWindow(speicher, anmeldung.Ansicht.ServerAdresse, anmeldung.Ansicht.Tresor);
            MainWindow = window;
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            InDenVordergrund(window);
            window.Show();
        }
        catch (Exception ex)
        {
            CrashLogger.Log("OnStartup (unerwarteter Fehler)", ex);
            System.Windows.MessageBox.Show(
                $"HaelpMi.InstallCreator konnte nicht gestartet werden:{Environment.NewLine}{ex.Message}",
                "InstallCreator - Start fehlgeschlagen", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
        }
    }

    private static async Task ResteLoeschenAsync(string vorgang, Func<Task<List<string>>> loeschen)
    {
        try
        {
            var geblieben = await loeschen();
            if (geblieben.Count > 0)
            {
                throw new InvalidOperationException($"Nicht gelöscht: {string.Join(", ", geblieben)}");
            }
        }
        catch (Exception ex)
        {
            CrashLogger.Log(vorgang, ex);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_tresor is { } tresor)
        {
            try
            {
                // Task.Run, weil der UI-Thread hier blockiert. Klappt das Abmelden nicht, endet die Anmeldung mit diesem Prozess.
                if (!Task.Run(tresor.SofortAbmeldenAsync).Wait(AbmeldeZeitlimit))
                {
                    CrashLogger.Log("Abmelden beim Beenden", new TimeoutException("Die Bitwarden-CLI hat sich nicht rechtzeitig beendet."));
                }
            }
            catch (AggregateException ex)
            {
                CrashLogger.Log("Abmelden beim Beenden", ex);
            }
        }
        base.OnExit(e);
    }

    // Immer ein manueller Start per Doppelklick: einmalig nach vorn, sonst geht das Fenster hinter dem Explorer auf .
    private static void InDenVordergrund(Window fenster) =>
        fenster.ContentRendered += (_, _) => ForegroundHelper.ForceForeground(new WindowInteropHelper(fenster).Handle);

    private const uint WerFaultReportingFlagNoHeap = 1;

    [DllImport("kernel32.dll")]
    private static extern int WerSetFlags(uint flags);
}
