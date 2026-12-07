using HaelpMi.Core.Licensing;
using HaelpMi.Core.Models;
using HaelpMi.Core.Networking;
using HaelpMi.Core.Storage;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;
using Org.BouncyCastle.Security;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>Eine Lizenzdatei, die gerade ein anderes Programm (z. B. der Virenscanner) gesperrt hält, ist keine fehlende Lizenz.</summary>
public class LicenseReadFailureTests
{
    private readonly Guid _customerGroupId = Guid.NewGuid();
    private readonly Ed25519PrivateKeyParameters _privateKey = new(new SecureRandom());

    private byte[] PublicKey => _privateKey.GeneratePublicKey().GetEncoded();

    [Fact]
    public void KurzGesperrteLizenzdatei_BeimStart_GiltNichtAlsFehlend()
    {
        using var scope = new TestAppDataScope();
        JsonFileStore.Save(AppPaths.LicenseFilePath, Sign(DateTime.UtcNow.AddYears(1)));
        var sperre = Sperre(AppPaths.LicenseFilePath);
        using var freigabe = new Timer(_ => sperre.Dispose(), null, TimeSpan.FromMilliseconds(300), Timeout.InfiniteTimeSpan);

        var ergebnis = LicenseRuntime.LoadCurrent(_customerGroupId, PublicKey);

        Assert.Equal(LicenseStatus.Valid, ergebnis.Status);
    }

    [Fact]
    public void GesperrteAktiveLizenz_AktiviertDieVorgemerkteNichtVorzeitig()
    {
        using var scope = new TestAppDataScope();
        JsonFileStore.Save(AppPaths.LicenseFilePath, Sign(DateTime.UtcNow.AddYears(1), userLimit: 50));
        JsonFileStore.Save(AppPaths.PendingLicenseFilePath, Sign(DateTime.UtcNow.AddYears(2), userLimit: 5));

        using (Sperre(AppPaths.LicenseFilePath))
        {
            Assert.False(PendingLicenseSwitch.ApplyIfDue(_customerGroupId, PublicKey));
        }

        Assert.True(File.Exists(AppPaths.PendingLicenseFilePath));
        Assert.Equal(50, LicenseReader.Load(_customerGroupId, PublicKey).License?.UserLimit);
    }

    [Fact]
    public void GesperrteLizenzdatei_ImBetrieb_BehaeltDenBekanntenStand_UndPrueftBaldErneut()
    {
        using var scope = new TestAppDataScope();
        JsonFileStore.Save(AppPaths.LicenseFilePath, Sign(DateTime.UtcNow.AddYears(1)));
        var bekannt = LicenseRuntime.LoadCurrent(_customerGroupId, PublicKey);
        var jetzt = DateTime.UtcNow;

        LicenseCheckResult gesperrt;
        using (Sperre(AppPaths.LicenseFilePath))
        {
            gesperrt = LicenseRuntime.LoadCurrent(_customerGroupId, PublicKey, bekannt, jetzt);
        }

        Assert.Equal(LicenseStatus.Valid, gesperrt.Status);
        Assert.Equal(25, gesperrt.License?.UserLimit);
        Assert.Equal(jetzt, gesperrt.ReadFailedSinceUtc);
        Assert.Equal(jetzt + LicenseRecheckSchedule.StaleRetryDelay, LicenseRecheckSchedule.NextCheckUtc(gesperrt, jetzt));
        Assert.Null(LicenseRuntime.LoadCurrent(_customerGroupId, PublicKey, gesperrt, jetzt).ReadFailedSinceUtc);
    }

    [Fact]
    public void DauerhaftGesperrteLizenzdatei_GiltNachDerFristAlsFehlend()
    {
        using var scope = new TestAppDataScope();
        JsonFileStore.Save(AppPaths.LicenseFilePath, Sign(DateTime.UtcNow.AddYears(1)));
        var bekannt = LicenseRuntime.LoadCurrent(_customerGroupId, PublicKey);
        var beginn = DateTime.UtcNow;

        using var sperre = Sperre(AppPaths.LicenseFilePath);
        var erste = LicenseRuntime.LoadCurrent(_customerGroupId, PublicKey, bekannt, beginn);
        var vorAblauf = LicenseRuntime.LoadCurrent(_customerGroupId, PublicKey, erste, beginn + LicenseRuntime.ReadFailureGracePeriod - TimeSpan.FromSeconds(1));
        var nachAblauf = LicenseRuntime.LoadCurrent(_customerGroupId, PublicKey, vorAblauf, beginn + LicenseRuntime.ReadFailureGracePeriod);

        Assert.Equal(LicenseStatus.Valid, vorAblauf.Status);
        Assert.Equal(LicenseStatus.Missing, nachAblauf.Status);
        Assert.NotNull(nachAblauf.ReadFailedSinceUtc);
    }

    [Fact]
    public void GesperrteLizenzdatei_AbgelaufenerBekannterStand_GiltAlsAbgelaufen()
    {
        using var scope = new TestAppDataScope();
        var abgelaufen = Sign(DateTime.UtcNow.AddMinutes(-1));
        JsonFileStore.Save(AppPaths.LicenseFilePath, abgelaufen);

        using var sperre = Sperre(AppPaths.LicenseFilePath);
        var ergebnis = LicenseRuntime.LoadCurrent(_customerGroupId, PublicKey, new LicenseCheckResult(LicenseStatus.Valid, abgelaufen));

        Assert.Equal(LicenseStatus.Expired, ergebnis.Status);
    }

    [Fact]
    public void GeloeschteLizenzdatei_GiltSofortAlsFehlend()
    {
        using var scope = new TestAppDataScope();

        var ergebnis = LicenseRuntime.LoadCurrent(_customerGroupId, PublicKey, new LicenseCheckResult(LicenseStatus.Valid, Sign(DateTime.UtcNow.AddYears(1))));

        Assert.Equal(new LicenseCheckResult(LicenseStatus.Missing, null), ergebnis);
    }

    [Fact]
    public void AbgelaufeneLizenz_MitGesperrterVormerkung_WirdBaldErneutGeprueft()
    {
        using var scope = new TestAppDataScope();
        JsonFileStore.Save(AppPaths.LicenseFilePath, Sign(DateTime.UtcNow.AddMinutes(-1)));
        JsonFileStore.Save(AppPaths.PendingLicenseFilePath, Sign(DateTime.UtcNow.AddYears(1), userLimit: 5));
        var jetzt = DateTime.UtcNow;

        LicenseCheckResult gesperrt;
        using (Sperre(AppPaths.PendingLicenseFilePath))
        {
            gesperrt = LicenseRuntime.LoadCurrent(_customerGroupId, PublicKey, null, jetzt);
        }

        Assert.Equal(LicenseStatus.Expired, gesperrt.Status);
        Assert.Equal(jetzt + LicenseRecheckSchedule.StaleRetryDelay, LicenseRecheckSchedule.NextCheckUtc(gesperrt, jetzt));
        Assert.Equal(5, LicenseRuntime.LoadCurrent(_customerGroupId, PublicKey, gesperrt, jetzt).License?.UserLimit);
    }

    [Fact]
    public void ZurueckgestellteUhr_VerlaengertDieFristNicht()
    {
        using var scope = new TestAppDataScope();
        JsonFileStore.Save(AppPaths.LicenseFilePath, Sign(DateTime.UtcNow.AddYears(1)));
        var beginn = DateTime.UtcNow;
        var bekannt = LicenseRuntime.LoadCurrent(_customerGroupId, PublicKey) with { ReadFailedSinceUtc = beginn };

        using var sperre = Sperre(AppPaths.LicenseFilePath);

        Assert.Equal(LicenseStatus.Missing, LicenseRuntime.LoadCurrent(_customerGroupId, PublicKey, bekannt, beginn.AddDays(-1)).Status);
    }

    [Fact]
    public void GesperrteLizenzdatei_WirdWederVomEinspielenNochVonEinemPeerErsetzt()
    {
        using var scope = new TestAppDataScope();
        JsonFileStore.Save(AppPaths.LicenseFilePath, Sign(DateTime.UtcNow.AddYears(1), userLimit: 50));
        var kleinere = LicenseKeyText.Encode(Sign(DateTime.UtcNow.AddYears(2), userLimit: 5));

        // Die Sperre endet, während ein Schreibversuch noch wiederholt würde; erst dann ginge die Lizenz verloren.
        using (var sperre = Sperre(AppPaths.LicenseFilePath))
        using (new Timer(_ => sperre.Dispose(), null, TimeSpan.FromSeconds(1), Timeout.InfiniteTimeSpan))
        {
            Assert.Equal(LicenseImportOutcome.CurrentLicenseUnreadable, LicenseImporter.ImportFromKeyText(kleinere, _customerGroupId, PublicKey).Outcome);
            Assert.False(LicenseImporter.TryAdoptFromPeer(kleinere, _customerGroupId, PublicKey, currentLicense: null));
        }

        Assert.Equal(50, LicenseReader.Load(_customerGroupId, PublicKey).License?.UserLimit);
    }

    [Fact]
    public void Sperrgruende_LesenDieLizenzNurEinmal()
    {
        var gelesen = 0;
        var identity = new LiveIdentity(_customerGroupId, Guid.NewGuid(), "PC", "Frau Meier", "Zimmer", "1", Role.User, false, "0.0.0", 0, DateTimeOffset.UtcNow);
        var geraete = Enumerable.Range(0, 5).Select(_ => new DeviceEntry { DeviceId = Guid.NewGuid() }).ToList();
        var guard = new LicenseLimitGuard(
            () => identity,
            () =>
            {
                gelesen++;
                return new LicenseCheckResult(LicenseStatus.Missing, null);
            },
            () => geraete);

        Assert.Equal(6, guard.GetBlockReasons().Count);
        Assert.Equal(1, gelesen);
    }

    private static FileStream Sperre(string pfad) => new(pfad, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

    private License Sign(DateTime expiryUtc, int userLimit = 25)
    {
        var license = new License(_customerGroupId, LicenseTier.S, userLimit, DateTime.UtcNow.AddDays(-1), expiryUtc, SignatureBase64: string.Empty);
        var payload = license.GetSigningPayload();
        var signer = new Ed25519Signer();
        signer.Init(true, _privateKey);
        signer.BlockUpdate(payload, 0, payload.Length);
        return license with { SignatureBase64 = Convert.ToBase64String(signer.GenerateSignature()) };
    }
}
