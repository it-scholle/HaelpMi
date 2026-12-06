using System.Text.RegularExpressions;
using System.Windows.Input;
using HaelpMi.Core.Interop;
using HaelpMi.Core.Models;
using HaelpMi.Core.Networking.Protocol;
using HaelpMi.Core.Storage;
using HaelpMi.UI.Helpers;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>Sonderzeichen auf dem ganzen Weg: Eingabe, Speichern, Übertragen, Anzeige.</summary>
public class SonderzeichenTests
{
    private const int Deutsch = 0x0407;
    private const int UsEnglisch = 0x0409;

    public static TheoryData<string> Texte => new()
    {
        "^", "&", "%", "!", "\"", "<", ">", "_", "'", "`", "´", "°", "\\", "/", "|", "~", "#", "+", "{0}", "{app}", "%PATH%", "&amp;", "__", "\\u005E",
        "ä", "ö", "ü", "Ä", "Ö", "Ü", "ß", "€", "é", "ẞ", "🚨",
        "Raum ^1 & \"Büro\" <100 %> _Süd_!",
    };

    [Theory]
    [MemberData(nameof(Texte))]
    public async Task ProfilUndGruppe_BleibenGleich_BeimSpeichernUndImConfigSync(string text)
    {
        using var scope = new TestAppDataScope();
        var store = new SharedConfigStore();
        var config = new SharedConfig();
        config.AlarmProfiles.Add(new AlarmProfile { Name = text, Text = text });
        config.DeviceGroups.Add(new DeviceGroup { Name = text });
        store.Save(config);

        var uebertragen = await UeberTcpAsync(new ConfigSyncPullResponseMessage(Guid.NewGuid(), store.LoadOrCreate()));
        store.Save(uebertragen.Config);

        var angekommen = store.LoadOrCreate();
        var profil = Assert.Single(angekommen.AlarmProfiles);
        Assert.Equal(text, profil.Name);
        Assert.Equal(text, profil.Text);
        Assert.Contains(angekommen.DeviceGroups, g => g.Name == text);
    }

    [Theory]
    [MemberData(nameof(Texte))]
    public async Task RaumUndAlarmtext_BleibenGleich_BeimSpeichernUndImAlarm(string text)
    {
        using var scope = new TestAppDataScope();
        JsonFileStore.Save(AppPaths.SettingsFilePath, new OwnSettings { DeviceId = Guid.NewGuid(), RoomName = text, RoomNumber = text });
        var settings = JsonFileStore.Load<OwnSettings>(AppPaths.SettingsFilePath)!;

        var alarm = await UeberTcpAsync(new AlarmRequestMessage(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), settings.DeviceId, text, text, settings.RoomName, settings.RoomNumber, false, text, 1, DateTimeOffset.UtcNow));

        Assert.True(alarm.IsPlausible());
        Assert.Equal(
            (text, text, text, text, text),
            (alarm.SenderRoomName, alarm.SenderRoomNumber, alarm.SenderComputerName, alarm.SenderUser, alarm.Text));
    }

    [Theory]
    [MemberData(nameof(Texte))]
    public void Geraetedaten_BleibenGleich_ImBootCall(string text)
    {
        var gesendet = new BootCallMessage(
            MessageKind.Announce, Guid.NewGuid(), Guid.NewGuid(), text, text, text, text, Role.User, false, 1, "1.0.0", 0, DateTimeOffset.UtcNow);

        var angekommen = NetworkSerializer.FromUtf8Json<BootCallMessage>(NetworkSerializer.ToUtf8Json(gesendet))!;

        Assert.True(angekommen.IsPlausible());
        Assert.Equal(
            (text, text, text, text),
            (angekommen.ComputerName, angekommen.User, angekommen.RoomName, angekommen.RoomNumber));
    }

    /// <summary>
    /// Knöpfe, Beschriftungen und Menüs werten „_“ als Zugriffstaste und verschlucken es. Eingegebene Texte gehören
    /// deshalb in TextBlock oder TextBox, nie in Content oder Header.
    /// </summary>
    [Fact]
    public void EingegebeneTexte_StehenNieInElementenMitZugriffstasten()
    {
        var ui = Path.Combine(FindRepoRoot(), "src", "HaelpMi.UI", "Windows");
        var xaml = Directory.GetFiles(ui, "*.xaml").SelectMany(d => Treffer(d, @"\b(Content|Header)=""\{Binding"));
        var code = Directory.GetFiles(ui, "*.cs").SelectMany(d => Treffer(d, @"\.(Content|Header)\s*=[^=]"));

        Assert.Empty(xaml.Concat(code));
    }

    [Theory]
    [InlineData(Deutsch, 0xDC, "^")]
    [InlineData(Deutsch, 0xBA, "Ü")]
    [InlineData(Deutsch, 0xC0, "Ö")]
    [InlineData(Deutsch, 0xDE, "Ä")]
    [InlineData(Deutsch, 0xDB, "ß")]
    [InlineData(Deutsch, 0xBB, "+")]
    [InlineData(Deutsch, 0xBF, "#")]
    [InlineData(Deutsch, 0xDD, "´")]
    [InlineData(Deutsch, 0xE2, "<")]
    [InlineData(Deutsch, 0xBC, ",")]
    [InlineData(Deutsch, 0xBE, ".")]
    [InlineData(Deutsch, 0xBD, "-")]
    [InlineData(UsEnglisch, 0xC0, "`")]
    [InlineData(UsEnglisch, 0xBA, ";")]
    [InlineData(UsEnglisch, 0xDE, "'")]
    [InlineData(UsEnglisch, 0xDB, "[")]
    [InlineData(UsEnglisch, 0xDC, "\\")]
    public void Taste_ZeigtDasZeichenDesLayouts(int layoutId, int virtualKeyCode, string erwartet)
    {
        using var layout = new TastaturLayout(layoutId);

        Assert.Equal(erwartet, KeyNameResolver.Resolve(virtualKeyCode, layout.Handle));
    }

    [Theory]
    [InlineData(0x6B, 0xBB)] // Ziffernblock + gegen +
    [InlineData(0x6D, 0xBD)] // Ziffernblock - gegen -
    [InlineData(0x60, 0x30)] // Ziffernblock 0 gegen 0
    public void Ziffernblock_IstVonDerHaupttastaturUnterscheidbar(int ziffernblock, int haupttastatur)
    {
        var name = new HotkeyDefinition(HotkeyModifiers.Control, ziffernblock).Format();

        Assert.DoesNotContain("VK 0x", name);
        Assert.NotEqual(new HotkeyDefinition(HotkeyModifiers.Control, haupttastatur).Format(), name);
    }

    [Theory]
    [InlineData(0xAD, 'D')] // Ton aus
    [InlineData(0xAE, 'C')] // Leiser
    [InlineData(0xAF, 'B')] // Lauter
    [InlineData(0x03, 0x91)] // Strg+Pause gegen Rollen
    [InlineData(0x2E, 0x6E)] // Entf gegen Ziffernblock-Komma
    [InlineData(0x13, 0x90)] // Pause gegen Num
    public void TasteMitGeteiltemScancode_HeisstNichtWieDieAndereTaste(int taste, int andere)
    {
        Assert.NotEqual(
            new HotkeyDefinition(HotkeyModifiers.Control, andere).Format(),
            new HotkeyDefinition(HotkeyModifiers.Control, taste).Format());
    }

    [Theory]
    [InlineData(Key.DeadCharProcessed, Key.None, Key.Oem5, Key.None, Key.Oem5)]
    [InlineData(Key.System, Key.Oem5, Key.None, Key.None, Key.Oem5)]
    [InlineData(Key.ImeProcessed, Key.None, Key.None, Key.Oem5, Key.Oem5)]
    [InlineData(Key.Oem5, Key.None, Key.None, Key.None, Key.Oem5)]
    public void Erfassung_LiefertDieGedrueckteTaste_AuchBeiTottasten(Key key, Key system, Key tottaste, Key ime, Key erwartet)
    {
        var taste = HotkeyInputHelper.PressedKey(key, system, tottaste, ime);

        Assert.Equal(erwartet, taste);
        Assert.Equal(0xDC, KeyInterop.VirtualKeyFromKey(taste));
    }

    private static async Task<T> UeberTcpAsync<T>(T nachricht)
    {
        using var strom = new MemoryStream(NetworkSerializer.Encoding.GetBytes(NetworkSerializer.ToJsonLine(nachricht)));
        var zeile = await BoundedLineReader.ReadLineAsync(strom, CancellationToken.None);
        return NetworkSerializer.FromJsonLine<T>(zeile!)!;
    }

    private static IEnumerable<string> Treffer(string datei, string muster) =>
        File.ReadAllLines(datei)
            .Select((zeile, index) => (zeile, nummer: index + 1))
            .Where(z => Regex.IsMatch(z.zeile, muster))
            .Select(z => $"{Path.GetFileName(datei)}:{z.nummer}: {z.zeile.Trim()}");

    private static string FindRepoRoot()
    {
        var ordner = new DirectoryInfo(AppContext.BaseDirectory);
        while (ordner is not null && !File.Exists(Path.Combine(ordner.FullName, "HaelpMi.sln")))
        {
            ordner = ordner.Parent;
        }

        return ordner?.FullName ?? throw new InvalidOperationException("HaelpMi.sln nicht gefunden.");
    }
}
