using System.Text.RegularExpressions;
using HaelpMi.Core.Models;
using HaelpMi.Core.Runtime;
using HaelpMi.Core.Storage;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>
/// Deckt Issue #10 ab: das Admin-Dashboard darf nur beim installierenden Windows-Nutzer
/// sichtbar/startbar sein. Der Fast-User-Switching-Teil des Testplan-Hinweises im Issue
/// (zwei echte Windows-Konten an derselben Maschine) bleibt bewusst ein manueller Test -
/// hier nur der codeseitig automatisierbare Kern (Rollen-/Namensabgleich, fail-closed).
/// </summary>
public class DashboardAccessGuardTests
{
    private static InstalledByInfo NurName(string name) => new() { InstallingUserName = name };

    /// <summary>Gleicher Name in Domäne und auf dem PC sind zwei Konten; ein umbenanntes Konto bleibt dasselbe.</summary>
    [Theory]
    [InlineData("Fred", "S-1-5-21-2", false)]
    [InlineData("Umbenannt", "S-1-5-21-1", true)]
    [InlineData("Fred", null, false)]
    public void MitSid_ZaehltNurDieSid(string name, string? sid, bool erlaubt)
    {
        var bestaetigt = new InstalledByInfo { InstallingUserName = "Fred", InstallingAccount = @"PC\Fred", InstallingUserSid = "S-1-5-21-1" };
        Assert.Equal(erlaubt, DashboardAccessGuard.CurrentUserMayOpenDashboard(Role.Admin, bestaetigt, name, sid));
    }

    [Fact]
    public void CurrentUserMayOpenDashboard_ReturnsFalse_ForUserRole_EvenWithMatchingName()
    {
        Assert.False(DashboardAccessGuard.CurrentUserMayOpenDashboard(Role.User, NurName("Fred"), "Fred", "S-1-5-21-1"));
    }

    [Fact]
    public void CurrentUserMayOpenDashboard_ReturnsTrue_ForAdminRole_WhenNamesMatch()
    {
        Assert.True(DashboardAccessGuard.CurrentUserMayOpenDashboard(Role.Admin, NurName("Fred"), "Fred", "S-1-5-21-1"));
    }

    [Fact]
    public void CurrentUserMayOpenDashboard_ReturnsFalse_ForAdminRole_AfterFastUserSwitchToADifferentAccount()
    {
        // Der Admin (Fred) hat installiert, ein anderer Windows-Nutzer (Wilma) ist per Fast
        // User Switching an dieselbe Maschine angemeldet.
        Assert.False(DashboardAccessGuard.CurrentUserMayOpenDashboard(Role.Admin, NurName("Fred"), "Wilma", "S-1-5-21-1"));
    }

    [Fact]
    public void CurrentUserMayOpenDashboard_IsCaseInsensitive_LikeWindowsAccountNames()
    {
        Assert.True(DashboardAccessGuard.CurrentUserMayOpenDashboard(Role.Admin, NurName("Fred"), "FRED", "S-1-5-21-1"));
    }

    [Fact]
    public void CurrentUserMayOpenDashboard_FailsClosed_WhenInstalledByInfoIsMissing()
    {
        // z. B. eine vor Issue #10 installierte Bestandsmaschine ohne installed-by.json -
        // fail-closed statt fail-open, siehe DashboardAccessGuard-Kommentar.
        Assert.False(DashboardAccessGuard.CurrentUserMayOpenDashboard(Role.Admin, installedBy: null, "Fred", "S-1-5-21-1"));
    }

    /// <summary>
    /// Ein Installer der anderen Rolle schreibt nur deployment.json neu, settings.json behält die Rolle der
    /// Erstinstallation. Dashboard-Freigabe und angezeigte Rolle müssen deployment.json folgen.
    /// </summary>
    [Theory]
    [InlineData(Role.User, Role.Admin)]
    [InlineData(Role.Admin, Role.User)]
    public void Rollenwechsel_RolleKommtAusDeployment_NichtAusSettings(Role erstinstallation, Role darueberInstalliert)
    {
        var settings = new OwnSettings { DeviceId = Guid.NewGuid(), Role = erstinstallation };
        var deployment = new DeploymentInfo
        {
            CustomerGroupId = Guid.NewGuid(),
            CustomerNumber = 10001,
            Role = darueberInstalliert,
            LicensePublicKeyHex = string.Empty,
        };

        var identity = LiveIdentityFactory.Create(settings, deployment);

        Assert.Equal(darueberInstalliert, identity.Role);
        Assert.Equal(darueberInstalliert == Role.Admin, DashboardAccessGuard.CurrentUserMayOpenDashboard(identity.Role, NurName("Fred"), "Fred", "S-1-5-21-1"));
    }

    [Fact]
    public void Programme_LesenDieRolleNieAusSettings()
    {
        var src = Path.Combine(FindRepoRoot(), "src");
        var treffer = new[] { "HaelpMi.Agent", "HaelpMi.Config", "HaelpMi.UI", "HaelpMi.Core" }
            .SelectMany(projekt => Directory.GetFiles(Path.Combine(src, projekt), "*.cs", SearchOption.AllDirectories))
            .SelectMany(datei => File.ReadAllLines(datei).Select((zeile, index) => (datei, zeile, nummer: index + 1)))
            .Where(z => Regex.IsMatch(z.zeile, @"settings(Store)?(\(\))?(\.Load\(\))?\.Role\b", RegexOptions.IgnoreCase))
            .Select(z => $"{Path.GetFileName(z.datei)}:{z.nummer}: {z.zeile.Trim()}");

        Assert.Empty(treffer);
    }

    private static string FindRepoRoot()
    {
        var ordner = new DirectoryInfo(AppContext.BaseDirectory);
        while (ordner is not null && !File.Exists(Path.Combine(ordner.FullName, "HaelpMi.sln")))
        {
            ordner = ordner.Parent;
        }

        return ordner?.FullName ?? throw new InvalidOperationException("HaelpMi.sln nicht gefunden.");
    }

    [Fact]
    public void InstalledByInfoStore_TryLoad_ReturnsNull_WhenFileDoesNotExist()
    {
        var path = Path.Combine(Path.GetTempPath(), "HaelpMiTests_" + Guid.NewGuid().ToString("N") + ".json");

        Assert.Null(InstalledByInfoStore.TryLoad(path));
    }

    [Fact]
    public void InstalledByInfoStore_TryLoad_ReturnsNull_ForCorruptedFile_InsteadOfThrowing()
    {
        var path = Path.Combine(Path.GetTempPath(), "HaelpMiTests_" + Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(path, "{ das ist kein gueltiges JSON");

        try
        {
            Assert.Null(InstalledByInfoStore.TryLoad(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void InstalledByInfoStore_RoundTrips_InstallingUserName()
    {
        var path = Path.Combine(Path.GetTempPath(), "HaelpMiTests_" + Guid.NewGuid().ToString("N") + ".json");
        JsonFileStore.Save(path, new InstalledByInfo { InstallingUserName = "Fred" });

        try
        {
            var reloaded = InstalledByInfoStore.TryLoad(path);

            Assert.NotNull(reloaded);
            Assert.Equal("Fred", reloaded!.InstallingUserName);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
