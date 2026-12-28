using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using HaelpMi.InstallCreator.Kundendaten;
using Xunit;

namespace HaelpMi.InstallCreator.Tests.Kundendaten;

public sealed class BaudatenTests : IDisposable
{
    private const string Passwort = "ErfundenesPasswort23";

    private readonly string _temp = Directory.CreateTempSubdirectory("haelpmi-baudaten-").FullName;
    private readonly KundenDaten _daten = new();
    private readonly Kundenkreis _kreis;

    public BaudatenTests() => _kreis = _daten.KundenkreisSichern(false, 10001, "Musterwerk", null, DateTime.Now);

    public void Dispose() => Directory.Delete(_temp, recursive: true);

    private Task<T> BereitstellenAsync<T>(Func<Bauordner, Task<T>> bauen) => Baudaten.BereitstellenAsync(_temp, _kreis.Beitritt, Passwort, bauen);

    private static string[] Namen(string ordner) => Directory.GetFiles(ordner).Select(p => Path.GetFileName(p)).Order(StringComparer.Ordinal).ToArray();

    [Fact]
    public async Task UserInstaller_BekommtWederAdminSchluesselNochPasswort()
    {
        await BereitstellenAsync(bau =>
        {
            string[] user = ["beitritt-user.cer", "beitritt-user.p8", "kundenwurzel.cer", "vertrauensliste.bin"];
            Assert.Equal(user, Namen(bau.User));
            Assert.Equal(["beitritt-admin.cer", "beitritt-admin.p8", .. user[..3], Baudaten.PasswortDatei, user[3]], Namen(bau.Admin));
            Assert.Equal(_kreis.Beitritt.User.Privat, File.ReadAllBytes(Path.Combine(bau.User, "beitritt-user.p8")));
            Assert.Equal(_kreis.Beitritt.Admin.Privat, File.ReadAllBytes(Path.Combine(bau.Admin, "beitritt-admin.p8")));
            Assert.Equal(Passwort, File.ReadAllText(Path.Combine(bau.Admin, Baudaten.PasswortDatei)));
            return Task.FromResult(true);
        });
    }

    [Fact]
    public async Task KundenwurzelUndLizenzschluessel_VerlassenDenTresorNicht()
    {
        byte[][] geheim =
        [
            Convert.FromBase64String(_daten.Produktiv.Vertrauen[0].Wurzel.Privat),
            Convert.FromBase64String(_daten.Produktiv.Schluesselpaare[0].PrivateKeyBase64),
        ];

        await BereitstellenAsync(bau =>
        {
            foreach (var datei in Directory.GetFiles(bau.User).Concat(Directory.GetFiles(bau.Admin)))
            {
                var inhalt = File.ReadAllBytes(datei);
                Assert.All(geheim, g => Assert.Equal(-1, inhalt.AsSpan().IndexOf(g)));
            }
            return Task.FromResult(true);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task NachDemKompilieren_IstAllesGeloescht(bool erfolg)
    {
        Assert.Equal(erfolg, await BereitstellenAsync(_ => Task.FromResult(erfolg)));

        Assert.Empty(Directory.GetFileSystemEntries(_temp));
    }

    [Fact]
    public async Task NachEinerAusnahme_IstAllesGeloescht()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => BereitstellenAsync<bool>(_ => throw new InvalidOperationException()));

        Assert.Empty(Directory.GetFileSystemEntries(_temp));
    }

    /// <summary>Eine offene Datei lässt sich nur unter Windows nicht löschen.</summary>
    [Fact]
    public async Task NichtLoeschbareSchluessel_WerdenGemeldet()
    {
        FileStream? offen = null;
        try
        {
            var ex = await Assert.ThrowsAsync<IOException>(() => BereitstellenAsync(bau =>
            {
                offen = new FileStream(Path.Combine(bau.Admin, "beitritt-admin.p8"), FileMode.Open, FileAccess.Read, FileShare.Read);
                return Task.FromResult(true);
            }));

            Assert.Contains(_temp, ex.Message);
        }
        finally
        {
            offen?.Dispose();
        }
    }

    [Fact]
    public async Task Ordner_IstNurFuerDieAngemeldetePersonLesbar()
    {
        await BereitstellenAsync(bau =>
        {
            using var ich = WindowsIdentity.GetCurrent();
            var rechte = new FileInfo(Path.Combine(bau.Admin, Baudaten.PasswortDatei)).GetAccessControl();
            var regel = Assert.Single(rechte.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>());
            Assert.Equal(ich.User, regel.IdentityReference);
            return Task.FromResult(true);
        });
    }

    [Fact]
    public async Task Reste_WerdenGeloescht_AberNichtDerLaufendeBuildEinesZweitenInstallCreators()
    {
        var rest = Directory.CreateDirectory(Path.Combine(_temp, $"{Baudaten.OrdnerVorsilbe}{Guid.NewGuid():N}")).FullName;
        File.WriteAllText(Path.Combine(rest, Baudaten.SperrDatei), string.Empty);
        File.WriteAllText(Path.Combine(rest, "beitritt-user.p8"), "Rest");
        var fremd = Directory.CreateDirectory(Path.Combine(_temp, Baudaten.OrdnerVorsilbe + "von-hand")).FullName;

        await BereitstellenAsync(async bau =>
        {
            Assert.Empty(await Baudaten.ResteLoeschenAsync(_temp));

            Assert.False(Directory.Exists(rest));
            Assert.Equal(7, Directory.GetFiles(bau.Admin).Length);
            return true;
        });

        Assert.Equal([fremd], Directory.GetFileSystemEntries(_temp));
    }

    [Fact]
    public async Task Kommandozeile_EnthaeltWederSchluesselNochPasswort()
    {
        var auftrag = new InstallerAuftrag(true, 1, "TG 1/2", null, "1.0.0");

        await BereitstellenAsync(bau =>
        {
            var user = IsccArgumente.User(_kreis, auftrag, bau);
            var admin = IsccArgumente.Admin(_kreis, auftrag, bau, "ziel");

            Assert.Contains($"/DBaudaten={bau.User}", user);
            Assert.Contains($"/DBaudaten={bau.Admin}", admin);
            Assert.Contains("/FHaelpMi-Setup-Admin-Test-TG-1-2", admin);
            string[] erlaubt = ["/DCustomerGroupId", "/DCustomerNumber", "/DIsTestInstaller", "/DLicensePublicKeyHex", "/DBaudaten", "/Oziel", $"/O{bau.Admin}"];
            Assert.All(user.Concat(admin), a => Assert.True(a.StartsWith("/FHaelpMi-", StringComparison.Ordinal) || erlaubt.Contains(a.Split('=')[0]), a));
            Assert.DoesNotContain(Passwort, string.Join(' ', user.Concat(admin)));
            return Task.FromResult(true);
        });
    }

    [Fact]
    public void Passwort_IstJedesMalNeu_UndOhneVerwechselbareZeichen()
    {
        var passwoerter = Enumerable.Range(0, 200).Select(_ => Baudaten.PasswortErzeugen()).ToList();

        Assert.Equal(200, passwoerter.Distinct().Count());
        Assert.All(passwoerter, p => Assert.Matches("^[A-HJ-NP-Za-km-z2-9]{20}$", p));
    }
}
