using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Security.Principal;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using HaelpMi.Core.Licensing;
using HaelpMi.Core.Models;
using HaelpMi.Core.Storage;
using Microsoft.Win32;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;
using Org.BouncyCastle.Security;
using Directory = System.IO.Directory;
using File = System.IO.File;
using Path = System.IO.Path;
using PixelFormat = System.Drawing.Imaging.PixelFormat;
using Condition = System.Windows.Automation.Condition;

namespace HaelpMi.Dokufotos;

/// <summary>Echter Agent mit erfundener Installation; fotografiert Tray-Symbol und Kontextmenü. Nur für Wegwerf-Runner.</summary>
internal static class Tray
{
    public static async Task FotografiereAsync(string agentOrdner, Window hintergrund)
    {
        var gruppe = Guid.NewGuid();
        var generator = new Ed25519KeyPairGenerator();
        generator.Init(new Ed25519KeyGenerationParameters(new SecureRandom()));
        var paar = generator.GenerateKeyPair();
        var jetzt = DateTime.UtcNow;
        var lizenz = new License(gruppe, LicenseTier.Custom, 10, jetzt.AddDays(-1), jetzt.AddDays(300), "");
        var signierer = new Ed25519Signer();
        signierer.Init(true, paar.Private);
        var daten = lizenz.GetSigningPayload();
        signierer.BlockUpdate(daten, 0, daten.Length);
        lizenz = lizenz with { SignatureBase64 = Convert.ToBase64String(signierer.GenerateSignature()) };

        var programmdaten = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), AppConstants.AppDataFolderName);
        Directory.CreateDirectory(programmdaten);
        Schreibe(Path.Combine(programmdaten, "lizenz.json"), lizenz);
        Schreibe(Path.Combine(programmdaten, "settings.json"), new OwnSettings
        {
            DeviceId = Demo.Admin.DeviceId, ComputerName = Demo.Admin.ComputerName, RoomName = "Büro 1", RoomNumber = "101",
            Role = Role.Admin, CustomerGroupId = gruppe, FirstRunCompleted = true, FirstSeenUtc = jetzt.AddDays(-30),
        });
        Schreibe(Path.Combine(agentOrdner, "deployment.json"), new DeploymentInfo
        {
            CustomerGroupId = gruppe, CustomerNumber = 1001, Role = Role.Admin,
            LicensePublicKeyHex = Convert.ToHexString(((Ed25519PublicKeyParameters)paar.Public).GetEncoded()),
        });
        using var ich = WindowsIdentity.GetCurrent();
        Schreibe(Path.Combine(agentOrdner, "installed-by.json"), new InstalledByInfo
        {
            InstallingUserName = Environment.UserName, InstallingUserSid = ich.User?.Value,
        });

        hintergrund.Height = SystemParameters.WorkArea.Height;
        using var agent = Process.Start(new ProcessStartInfo(Path.Combine(agentOrdner, "HaelpMi.Agent.exe")) { UseShellExecute = false })!;
        try
        {
            await Foto.Warte(12000);
            // nur Sichtbarkeit: eigenes Symbol in die Taskleiste, fremde in den Überlauf
            using (var symbole = Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings"))
            {
                foreach (var name in symbole?.GetSubKeyNames() ?? [])
                {
                    using var eintrag = Registry.CurrentUser.OpenSubKey($@"Control Panel\NotifyIconSettings\{name}", writable: true)!;
                    var eigenes = eintrag.GetValue("ExecutablePath") is string exe && exe.Contains("HaelpMi.Agent", StringComparison.OrdinalIgnoreCase);
                    eintrag.SetValue("IsPromoted", eigenes ? 1 : 0, RegistryValueKind.DWord);
                }
            }

            await Foto.Warte(5000);
            var symbol = await FindeAsync();
            var r = symbol.Current.BoundingRectangle;
            var (x, y) = ((int)(r.Left + r.Width / 2), (int)(r.Top + r.Height / 2));
            Foto.SetCursorPos(x, y);
            await Foto.Warte(2000);
            Ecke("09c-tray-symbol", 240);
            Foto.KlickBei(x, y, rechts: true);
            await Foto.Warte(2000);
            Ecke("09d-tray-menue", 400);
            System.Windows.Forms.SendKeys.SendWait("{ESC}");
        }
        finally
        {
            if (!agent.HasExited) agent.Kill();
            foreach (var log in Directory.GetFiles(programmdaten, "*.log"))
                File.Copy(log, Path.Combine(Foto.Ordner, "agent-" + Path.GetFileName(log)), overwrite: true);
        }
    }

    private static void Ecke(string name, int hoehe)
    {
        var schirm = System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
        using var ausschnitt = new Bitmap(720, hoehe, PixelFormat.Format24bppRgb);
        using (var g = Graphics.FromImage(ausschnitt))
            g.CopyFromScreen(schirm.Width - 720, schirm.Height - hoehe, 0, 0, ausschnitt.Size);
        using var gross = new Bitmap(1440, hoehe * 2, PixelFormat.Format24bppRgb);
        using (var g = Graphics.FromImage(gross))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(ausschnitt, 0, 0, gross.Width, gross.Height);
        }

        gross.Save(Path.Combine(Foto.Ordner, name + ".png"), ImageFormat.Png);
    }

    private static void Schreibe<T>(string pfad, T wert) where T : class => JsonFileStore.Save(pfad, wert);

    private static async Task<AutomationElement> FindeAsync()
    {
        for (var versuch = 0; versuch < 4; versuch++)
        {
            var alle = AutomationElement.RootElement.FindAll(TreeScope.Children, Condition.TrueCondition).Cast<AutomationElement>();
            foreach (var fenster in alle.Where(f => f.Current.ClassName is "Shell_TrayWnd" or "NotifyIconOverflowWindow" or "TopLevelWindowForOverflowXamlIsland"))
            {
                var inhalt = fenster.FindAll(TreeScope.Descendants, Condition.TrueCondition).Cast<AutomationElement>().ToList();
                if (inhalt.FirstOrDefault(e => e.Current.Name.Trim() == "HälpMi") is { } treffer)
                {
                    return treffer;
                }

                var ueberlauf = inhalt.FirstOrDefault(e => e.Current.Name is "Show Hidden Icons" or "Show hidden icons" or "Notification Chevron");
                if (ueberlauf is not null && ueberlauf.TryGetCurrentPattern(InvokePattern.Pattern, out var muster))
                {
                    ((InvokePattern)muster).Invoke();
                }
                else if (ueberlauf is not null)
                {
                    var r = ueberlauf.Current.BoundingRectangle;
                    Foto.KlickBei((int)(r.Left + r.Width / 2), (int)(r.Top + r.Height / 2));
                }

                Console.WriteLine($"Taskleiste {fenster.Current.ClassName}: {string.Join(" | ", inhalt.Select(e => e.Current.Name).Where(n => n.Length > 0))}");
            }

            await Foto.Warte(2000);
        }

        throw new InvalidOperationException("Tray-Symbol „HälpMi“ nicht gefunden.");
    }
}
