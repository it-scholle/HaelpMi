using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using HaelpMi.InstallCreator.Kundendaten;
using Xunit;

namespace HaelpMi.InstallCreator.Vaultwarden.Tests;

/// <summary>
/// Startet einen eigenen Vaultwarden-Container mit zufälligem Namen und verwirft ihn samt Daten am Ende.
/// Entfernt wird nur, was unter genau diesem Namen angelegt wurde.
/// </summary>
public sealed class VaultwardenServer : IAsyncLifetime
{
    /// <summary>„sqlite“ oder „mariadb“.</summary>
    private const string DatenbankVariable = "HAELPMI_VW_DATENBANK";

    private const string VaultwardenImage = "vaultwarden/server:1.37.5@sha256:4fe17f415f90087377d37c755e0ea3cf189dcc6794e49cdd2a9adbb4937d9e1f";
    private const string MariaDbImage = "mariadb:11.8@sha256:f9c8e1499321d4fef75cd16828bfa6e64a108710ab50c27a27e27812f22afc24";

    private static readonly TimeSpan Startzeit = TimeSpan.FromSeconds(90);

    private readonly string _name = $"haelpmi-vw-test-{Guid.NewGuid():N}";
    private string? _ordner;
    private readonly bool _mariaDb = Environment.GetEnvironmentVariable(DatenbankVariable) switch
    {
        null or "" or "sqlite" => false,
        "mariadb" => true,
        var anderes => throw new InvalidOperationException($"{DatenbankVariable}={anderes} ist unbekannt. Möglich: sqlite, mariadb."),
    };
    private HttpClient? _http;

    internal string BwProgramm { get; } = BwProzess.Finden(Environment.GetEnvironmentVariable("PATH"), Path.GetTempPath())
        ?? throw new InvalidOperationException("Die Bitwarden-CLI (bw) fehlt im PATH.");

    internal string Adresse { get; private set; } = string.Empty;

    internal Task<Testkonto> KontoAnlegenAsync() => Testkonto.AnlegenAsync(_http!);

    public async Task InitializeAsync()
    {
        try
        {
            await StartenAsync();
        }
        catch (Exception ex)
        {
            // xunit ruft DisposeAsync nach einem Fehler hier nicht auf.
            try
            {
                await DisposeAsync();
            }
            catch (Exception beimAufraeumen)
            {
                throw new AggregateException(ex, beimAufraeumen);
            }
            throw;
        }
    }

    private async Task StartenAsync()
    {
        var port = FreierPort();
        Adresse = $"https://localhost:{port}";
        ZertifikatErzeugen();

        await DockerAsync(["network", "create", _name]);
        var umgebung = new Dictionary<string, string>
        {
            ["DOMAIN"] = Adresse,
            ["ROCKET_TLS"] = "{certs=\"/ssl/cert.pem\",key=\"/ssl/key.pem\"}",
            ["SIGNUPS_ALLOWED"] = "true",
            // Ohne Volume startet Vaultwarden nur mit dieser Bestätigung; hier soll nichts erhalten bleiben.
            ["I_REALLY_WANT_VOLATILE_STORAGE"] = "true",
            ["LOGIN_RATELIMIT_MAX_BURST"] = "1000",
        };
        if (_mariaDb)
        {
            umgebung["DATABASE_URL"] = await MariaDbStartenAsync();
        }
        await DockerAsync(["run", "--detach", "--name", _name, "--network", _name, "--publish", $"127.0.0.1:{port}:80",
            "--volume", $"{_ordner}:/ssl:ro", .. umgebung.Keys.SelectMany(k => new[] { "--env", k }), VaultwardenImage], umgebung);
        await WartenAsync("Vaultwarden", ErreichbarAsync);
    }

    /// <returns>Verbindungsadresse für Vaultwarden.</returns>
    private async Task<string> MariaDbStartenAsync()
    {
        var passwort = Guid.NewGuid().ToString("N");
        var umgebung = new Dictionary<string, string>
        {
            ["MARIADB_DATABASE"] = "vaultwarden",
            ["MARIADB_USER"] = "vaultwarden",
            ["MARIADB_PASSWORD"] = passwort,
            ["MARIADB_RANDOM_ROOT_PASSWORD"] = "1",
        };
        await DockerAsync(["run", "--detach", "--name", DatenbankName, "--network", _name,
            .. umgebung.Keys.SelectMany(k => new[] { "--env", k }), MariaDbImage], umgebung);
        await WartenAsync("MariaDB", async () =>
            (await DockerAsync(["exec", DatenbankName, "healthcheck.sh", "--connect", "--innodb_initialized"], fehlerErlaubt: true)).Ok);
        return $"mysql://vaultwarden:{passwort}@{DatenbankName}/vaultwarden";
    }

    private string DatenbankName => $"{_name}-db";

    internal Task AusschaltenAsync() => DockerAsync(["stop", "--time", "5", _name]);

    internal async Task EinschaltenAsync()
    {
        await DockerAsync(["start", _name]);
        await WartenAsync("Vaultwarden", ErreichbarAsync);
    }

    /// <summary>Größe der Anhänge im Dateispeicher des Servers, in Bytes.</summary>
    internal async Task<List<long>> AnhangGroessenAsync(string eintragId) =>
        (await DockerAsync(["exec", _name, "find", $"/data/attachments/{eintragId}", "-type", "f", "-printf", "%s\\n"])).Ausgabe
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(long.Parse).ToList();

    public async Task DisposeAsync()
    {
        _http?.Dispose();
        try
        {
            // „--force“ meldet für nie angelegte Container und Netze keinen Fehler.
            await DockerAsync(["rm", "--force", "--volumes", _name, DatenbankName]);
            await DockerAsync(["network", "rm", "--force", _name]);
        }
        finally
        {
            if (_ordner is not null)
            {
                Directory.Delete(_ordner, recursive: true);
            }
        }
    }

    /// <summary>bw nimmt nur https an. Es vertraut dem Wegwerf-Zertifikat über NODE_EXTRA_CA_CERTS, die Prüfung bleibt an.</summary>
    private void ZertifikatErzeugen()
    {
        _ordner = Directory.CreateTempSubdirectory("haelpmi-vw-test-").FullName;
        using var rsa = RSA.Create(2048);
        var antrag = new CertificateRequest("CN=localhost", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var namen = new SubjectAlternativeNameBuilder();
        namen.AddDnsName("localhost");
        antrag.CertificateExtensions.Add(namen.Build());
        using var zertifikat = antrag.CreateSelfSigned(DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow.AddDays(1));

        var datei = Path.Combine(_ordner, "cert.pem");
        File.WriteAllText(datei, zertifikat.ExportCertificatePem());
        File.WriteAllText(Path.Combine(_ordner, "key.pem"), rsa.ExportPkcs8PrivateKeyPem());
        Environment.SetEnvironmentVariable("NODE_EXTRA_CA_CERTS", datei);

        var fingerabdruck = zertifikat.Thumbprint;
        _http = new HttpClient(new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = (_, erhalten, _, _) => erhalten?.Thumbprint == fingerabdruck,
        })
        {
            BaseAddress = new Uri(Adresse + "/"),
        };
    }

    private static int FreierPort()
    {
        using var lauscher = new TcpListener(IPAddress.Loopback, 0);
        lauscher.Start();
        return ((IPEndPoint)lauscher.LocalEndpoint).Port;
    }

    private async Task<bool> ErreichbarAsync()
    {
        try
        {
            return (await _http!.GetAsync("alive")).IsSuccessStatusCode;
        }
        catch (HttpRequestException)
        {
            return false;
        }
    }

    private async Task WartenAsync(string was, Func<Task<bool>> bereit)
    {
        for (var uhr = Stopwatch.StartNew(); !await bereit();)
        {
            if (uhr.Elapsed > Startzeit)
            {
                var name = was == "MariaDB" ? DatenbankName : _name;
                var protokoll = await DockerAsync(["logs", "--tail", "40", name], fehlerErlaubt: true);
                throw new TimeoutException($"{was} ist nach {Startzeit.TotalSeconds:0} s nicht bereit.\n{protokoll.Ausgabe}\n{protokoll.Fehler}");
            }
            await Task.Delay(500);
        }
    }

    /// <param name="umgebung">Werte für „--env NAME“; so stehen sie nicht in der Prozessliste.</param>
    private static async Task<BwErgebnis> DockerAsync(
        IReadOnlyList<string> argumente, IReadOnlyDictionary<string, string>? umgebung = null, bool fehlerErlaubt = false)
    {
        var start = new ProcessStartInfo("docker", argumente) { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var (name, wert) in umgebung ?? new Dictionary<string, string>())
        {
            start.Environment[name] = wert;
        }
        using var prozess = Process.Start(start)!;
        var ausgabe = prozess.StandardOutput.ReadToEndAsync();
        var fehler = prozess.StandardError.ReadToEndAsync();
        await prozess.WaitForExitAsync();
        var ergebnis = new BwErgebnis(prozess.ExitCode, await ausgabe, await fehler);
        return ergebnis.Ok || fehlerErlaubt
            ? ergebnis
            : throw new InvalidOperationException($"docker {argumente[0]} endete mit {prozess.ExitCode}: {ergebnis.Fehler}");
    }
}
