using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using HaelpMi.Core.Konfiguration;
using HaelpMi.Core.Models;
using HaelpMi.Core.Storage;
using HaelpMi.Core.UpdateArea;
using HaelpMi.Core.Vertrauen;
using HaelpMi.UI.ViewModels;
using HaelpMi.UI.Windows;
using Application = System.Windows.Application;
using Button = System.Windows.Controls.Button;
using Color = System.Windows.Media.Color;

using Directory = System.IO.Directory;
using File = System.IO.File;
using Path = System.IO.Path;

namespace HaelpMi.Dokufotos;

internal static class Program
{
    private static readonly List<string> Fehler = [];

    [STAThread]
    private static int Main(string[] args)
    {
        var agentOrdner = args.Length > 1 ? Path.GetFullPath(args[1]) : null;
        Foto.SetProcessDpiAwarenessContext(-4);
        var deutsch = System.Globalization.CultureInfo.GetCultureInfo("de-DE");
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = deutsch;
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.CurrentUICulture = deutsch;
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
            new FrameworkPropertyMetadata(System.Windows.Markup.XmlLanguage.GetLanguage("de-DE")));
        Foto.Ordner = Directory.CreateDirectory(args[0]).FullName;
        var daten = Directory.CreateTempSubdirectory("dokufotos").FullName;
        using var wurzel = AppPaths.UseRootForTests(daten);

        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.DispatcherUnhandledException += (_, e) => { Fehler.Add(e.Exception.ToString()); e.Handled = true; };
        app.Startup += async (_, _) =>
        {
            var hintergrund = new Window
            {
                WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, Left = 0, Top = 0,
                Width = SystemParameters.PrimaryScreenWidth, Height = SystemParameters.PrimaryScreenHeight,
                Background = new SolidColorBrush(Color.FromRgb(0xDD, 0xE3, 0xEC)), ShowInTaskbar = false, Topmost = true,
            };
            hintergrund.Show();
            Console.WriteLine($"Bildschirm {SystemParameters.PrimaryScreenWidth}x{SystemParameters.PrimaryScreenHeight}");
            await Foto.Warte();

            await Szene("dashboard", DashboardAsync);
            await Szene("verteilung", VerteilungAsync);
            await Szene("lizenz", LizenzAsync);
            await Szene("einlesen", EinlesenAsync);
            await Szene("verifizieren", VerifizierenAsync);
            await Szene("alarm", AlarmAsync);
            await Szene("ueber", UeberAsync);
            await Szene("konfiguration", KonfigurationAsync);
            if (agentOrdner is not null)
            {
                await Szene("tray", () => Tray.FotografiereAsync(agentOrdner, hintergrund));
            }
            app.Shutdown();
        };
        app.Run();

        File.WriteAllLines(Path.Combine(Foto.Ordner, "fehler.txt"), Fehler);
        Fehler.ForEach(Console.WriteLine);
        return Fehler.Count == 0 ? 0 : 1;
    }

    private static async Task Szene(string name, Func<Task> szene)
    {
        try
        {
            await szene();
        }
        catch (Exception ex)
        {
            Fehler.Add($"{name}: {ex}");
        }
        finally
        {
            foreach (var w in Application.Current.Windows.Cast<Window>().Where(w => w.Background is not SolidColorBrush { Color.R: 0xDD }).ToList())
            {
                // Das Alarmfenster lässt sich absichtlich nicht schließen.
                w.Hide();
            }
        }
    }

    /// <summary>Zeigt ein Fenster vor dem Hintergrund.</summary>
    private static async Task<T> Zeige<T>(T fenster) where T : Window
    {
        fenster.Topmost = true;
        fenster.Show();
        fenster.Activate();
        Foto.Parken();
        await Foto.Warte(1500);
        return fenster;
    }

    private static async Task<AdminDashboardWindow> Dashboard(AdminDashboardContext kontext, int hoehe = 960)
    {
        var fenster = new AdminDashboardWindow(kontext) { Width = Foto.Breite, Height = hoehe, WindowStartupLocation = WindowStartupLocation.Manual, Left = 240, Top = 10 };
        await Zeige(fenster);
        // Unsichtbare Größenänderungsränder ausgleichen, damit das sichtbare Fenster genau 1440 px breit ist.
        fenster.Width += Foto.Breite - Foto.Rahmen(fenster).Width;
        fenster.Left = 240;
        await Foto.Warte(2500);
        return fenster;
    }

    private static async Task Reiter(Window fenster, string kopf)
    {
        var tabs = Foto.Finde<TabControl>(fenster, "MainTabControl");
        tabs.SelectedItem = tabs.Items.Cast<TabItem>().First(t => (string)t.Header == kopf);
        await Foto.Warte(2000);
    }

    private static async Task KlickeEintrag(Window fenster, string liste, string beginn)
    {
        var box = Foto.Finde<ListBox>(fenster, liste);
        var eintrag = box.Items.Cast<object>().Select(i => (ListBoxItem)box.ItemContainerGenerator.ContainerFromItem(i))
            .First(c => Foto.Kinder<TextBlock>(c).Any(t => t.Text.Contains(beginn, StringComparison.Ordinal)));
        eintrag.BringIntoView();
        await Foto.Warte(300);
        Foto.Klick(eintrag);
        await Foto.Warte(500);
        Foto.Parken();
        await Foto.Warte(700);
    }

    private static async Task DashboardAsync()
    {
        var fenster = await Dashboard(Demo.Dashboard(Demo.Normal));
        await KlickeEintrag(fenster, "SenderUsersList", "empfang (");
        Foto.Fenster(fenster, "01-dashboard-gesamt");

        var profile = Foto.Finde<ComboBox>(fenster, "ProfileCombo");
        foreach (var (profil, sender, datei) in new[]
                 {
                     (Demo.Hilfe, "empfang (", "02a-alarmprofil-hilfe-am-empfang"),
                     (Demo.Stoerer, "buero2 (", "02b-alarmprofil-aufdringlicher-besucher"),
                 })
        {
            profile.SelectedItem = profile.Items.Cast<AlarmProfile>().First(p => p.Id == profil.Id);
            await Foto.Warte();
            await KlickeEintrag(fenster, "SenderUsersList", sender);
            Foto.Fenster(fenster, datei);
        }

        profile.IsDropDownOpen = true;
        await Foto.Warte();
        Foto.Fenster(fenster, "02c-alarmprofile-auswahlliste");
        profile.IsDropDownOpen = false;

        await Reiter(fenster, "Gruppen");
        var gruppen = Foto.Finde<ListBox>(fenster, "GroupsList");
        foreach (var (name, datei) in new[] { ("Verwaltung", "03a-gruppe-verwaltung"), ("Empfang", "03b-gruppe-empfang") })
        {
            gruppen.SelectedItem = gruppen.Items.Cast<DeviceGroup>().First(g => g.Name == name);
            await Foto.Warte();
            Foto.Fenster(fenster, datei);
        }

        await Reiter(fenster, "Geräte / Updates");
        Foto.Fenster(fenster, "04-geraete-updates-normal");
        await Reiter(fenster, "Änderungen");
        Foto.Fenster(fenster, "06-aenderungen");
        fenster.Close();
    }

    private static async Task VerteilungAsync()
    {
        var fenster = await Dashboard(Demo.Dashboard(Demo.Verteilung));
        await Reiter(fenster, "Geräte / Updates");
        Foto.Fenster(fenster, "05a-verteilung-laeuft");

        Foto.Klick(Foto.Knopf(fenster, $"UpdateStateButton_{Demo.Besprechung.DeviceId}"));
        await Foto.Warte();
        Foto.Fenster(fenster, "05b-verteilung-tooltip-wartet");

        // Die Lösung öffnet ein modales Fenster: erst klicken lassen, dann fotografieren und schließen.
        var fehler = Foto.Knopf(fenster, $"UpdateStateButton_{Demo.Post.DeviceId}");
        _ = fenster.Dispatcher.BeginInvoke(() => Klicke(fehler), DispatcherPriority.Background);
        await Foto.Warte(2000);
        var loesung = Application.Current.Windows.OfType<UpdateDialogWindow>().First(w => w.IsVisible);
        loesung.Topmost = true;
        await Foto.Warte();
        Foto.Parken();
        await Foto.Warte();
        Foto.Fenster(fenster, "05c-verteilung-fehler-loesung");
        loesung.Close();
        fenster.Close();

        var eigener = await Dashboard(Demo.Dashboard(Demo.EigenesUpdateLaeuft));
        await Reiter(eigener, "Geräte / Updates");
        Foto.Fenster(eigener, "05d-eigener-pc-wird-aktualisiert");
        eigener.Close();
    }

    private static void Klicke(Button knopf) => knopf.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    private static async Task LizenzAsync()
    {
        var bald = await Dashboard(Demo.Dashboard(Demo.Ruhig, ablaufTage: 10));
        await KlickeEintrag(bald, "SenderUsersList", "empfang (");
        Foto.Fenster(bald, "10a-lizenz-laeuft-ab");
        bald.Close();

        var voll = await Dashboard(Demo.Dashboard(Demo.Ruhig, plaetze: 5));
        await KlickeEintrag(voll, "SenderUsersList", "empfang (");
        Foto.Fenster(voll, "10b-lizenzkontingent-ueberschritten");
        await Reiter(voll, "Geräte / Updates");
        Foto.Fenster(voll, "10c-lizenzkontingent-geraeteliste");
        voll.Close();
    }

    private static async Task EinlesenAsync()
    {
        Task<UpdateAreaReply?> Antwort(UpdateAreaRequest _) => Task.FromResult<UpdateAreaReply?>(new UpdateAreaReply(UpdateAreaCode.Ok, Version: Demo.Version));
        var fenster = new UpdateImportWindow(UpdateImportKind.UpdateFiles, Antwort, null) { WindowStartupLocation = WindowStartupLocation.CenterScreen };
        Foto.Vergroessern(fenster, 1.6);
        await Zeige(fenster);
        Foto.Fenster(fenster, "07a-update-einlesen-leer");

        var typ = typeof(UpdateImportWindow);
        const BindingFlags Privat = BindingFlags.Instance | BindingFlags.NonPublic;
        foreach (var (feld, endung) in new[] { ("_main1", "exe"), ("_main2", "manifest") })
        {
            var zeile = typ.GetField(feld, Privat)!.GetValue(fenster)!;
            var pfad = $@"C:\Updates\HaelpMi-Update-{Demo.Version}.{endung}";
            zeile.GetType().GetProperty("Path")!.SetValue(zeile, pfad);
            if (endung == "exe") ((TextBlock)zeile.GetType().GetProperty("PathText")!.GetValue(zeile)!).Text = pfad;
        }

        await (Task)typ.GetMethod("CheckAsync", Privat)!.Invoke(fenster, null)!;
        await Foto.Warte();
        Foto.Fenster(fenster, "07b-update-einlesen-geprueft");
        fenster.Close();
    }

    private static async Task VerifizierenAsync()
    {
        var amPc = new VerifizierenWindow(Demo.Archiv.ComputerName, Demo.Abdruck(Demo.Archiv.ComputerName), PruefAnsicht.Woerter, _ => { })
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
        };
        Foto.Vergroessern(amPc, 1.6);
        await Zeige(amPc);
        Foto.Fenster(amPc, "08a-verifizieren-am-pc");
        amPc.Close();

        var geraet = GeraeteAnzeige.Aus(Demo.Archiv);
        var admin = new ZulassenWindow(new ZulassenDialog(geraet, Demo.Abdruck(Demo.Archiv.ComputerName)), _ => Task.CompletedTask, PruefAnsicht.Woerter, _ => { }, null)
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
        };
        Foto.Vergroessern(admin, 1.3);
        await Zeige(admin);
        Foto.Fenster(admin, "08b-verifizieren-beim-admin");
        admin.Close();
    }

    private static async Task AlarmAsync()
    {
        var alarm = new AlarmPopupWindow(Demo.Empfang.ComputerName, Demo.Empfang.User, Demo.Empfang.RoomName, Demo.Empfang.RoomNumber, false,
            Demo.Hilfe.Text, Demo.Hilfe.ResponseThreshold, Demo.Hilfe.Id, Guid.NewGuid(), DateTimeOffset.UtcNow)
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
        };
        Foto.Vergroessern(alarm, 2);
        await Zeige(alarm);
        Foto.Fenster(alarm, "09a-alarmfenster-empfaenger");
        alarm.UpdateOnTheWayCount(1, true);
        await Foto.Warte();
        Foto.Fenster(alarm, "09b-alarmfenster-eine-person-unterwegs");
    }

    private static async Task UeberAsync()
    {
        var ueber = new AboutWindow(new DeploymentInfo { CustomerGroupId = Guid.NewGuid(), CustomerNumber = 1001, Role = Role.User, LicensePublicKeyHex = "" })
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
        };
        // Der Runner heißt nicht wie ein Büro-PC: Gerätename durch den Demo-Namen ersetzen.
        Foto.Finde<TextBlock>(ueber, "DeviceNameText").Text = Demo.Empfang.ComputerName;
        Foto.Vergroessern(ueber, 2);
        await Zeige(ueber);
        Foto.Fenster(ueber, "11-ueber-haelpmi");
        ueber.Close();
    }

    private static async Task KonfigurationAsync()
    {
        var einstellungen = new OwnSettings
        {
            DeviceId = Demo.Empfang.DeviceId, ComputerName = Demo.Empfang.ComputerName, RoomName = Demo.Empfang.RoomName,
            RoomNumber = Demo.Empfang.RoomNumber, FirstRunCompleted = true,
        };
        var fenster = new ConfigWindow(new ConfigWindowContext
        {
            LoadSettings = () => einstellungen,
            SaveSettings = _ => { },
            LoadDevices = () => [Demo.Admin, Demo.Buero2, Demo.Besprechung, Demo.Post, Demo.Archiv],
            LoadOwnDevice = () => Demo.Empfang,
            LoadConfig = Demo.Konfiguration,
            GetDisabledDeviceIds = () => new HashSet<Guid>(),
            RequestRebroadcast = () => Task.FromResult(true),
            RequestSearchAgain = () => Task.FromResult(true),
            RequestSelfTest = () => throw new NotSupportedException(),
        })
        {
            WindowStartupLocation = WindowStartupLocation.Manual, Left = 240, Top = 10,
        };
        Foto.Vergroessern(fenster, 1.75);
        await Zeige(fenster);
        fenster.Width += Foto.Breite - Foto.Rahmen(fenster).Width;
        fenster.Left = 240;
        await Foto.Warte();
        Foto.Fenster(fenster, "12-konfiguration-am-pc");
        fenster.Close();
    }
}
