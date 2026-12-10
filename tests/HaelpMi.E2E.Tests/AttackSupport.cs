using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HaelpMi.Core.Konfiguration;
using HaelpMi.Core.Models;
using HaelpMi.Core.Networking.Protocol;
using HaelpMi.Core.Runtime;
using HaelpMi.Core.Storage;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.E2E.Tests;

/// <summary>
/// Bausteine für T43 und T44: Gerät B verhält sich wie ein Angreifer im Netz und schickt A gefälschte oder alte Nachrichten über die
/// echten Wege (UDP-Boot-Call, TCP-Abruf der Konfiguration). Nichts davon umgeht eine Prüfung auf A; B benutzt nur den eigenen
/// echten Geräteschlüssel und -ausweis, also genau das, was auch ein Nutzer mit dem User-Installer hat.
/// </summary>
internal static class AttackSupport
{
    public const string Area = "Angriff";

    private static readonly JsonSerializerOptions Wire = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    /// <summary>Weit über jedem Zähler eines Laufs, damit A den Abruf auslöst.</summary>
    public const int ClaimedConfigVersion = 999_000;

    /// <summary>Eine Konfiguration, die ein Gerät der User-Rolle mit seinem eigenen Geräteausweis und -schlüssel signiert hat.</summary>
    public static byte[] ForgeConfigurationAsUser(int counter)
    {
        var deployment = ZweiGeraete.LadeDeployment();
        var anchor = deployment.LadeVertrauensanker()
            ?? throw new InvalidOperationException("deployment.json enthält keine Kundenwurzel.");
        var trust = ZweiGeraete.LadeVertrauen(deployment);
        var badge = new Ausweisablage(E2EUmgebung.ProgrammOrdner).Lade(Schluesselzweck.Geraet)
            ?? throw new InvalidOperationException("Dieser PC hat keinen Geräteausweis.");

        var content = KonfigurationsInhalt.Schreibe(new KonfigurationsInhalt
        {
            Formatversion = KonfigurationsInhalt.AktuelleFormatversion,
            Zeitpunkt = DateTimeOffset.UtcNow,
            Epoche = trust.Liste.Epoche,
            Konfiguration = new SharedConfig { ConfigVersion = counter },
        });
        var signedPart = UmschlagFormat.SchreibeSigniertenTeil(UmschlagArt.Konfiguration, anchor.Kundengruppe, content, badge);
        using var key = new WindowsSchluesselverwaltung().Oeffne(Schluesselzweck.Geraet);
        var signature = key.SignData(signedPart, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        return UmschlagFormat.Schreibe(signedPart, signature);
    }

    /// <summary>Eine echte, mit dem eigenen Geräteschlüssel signierte Abmeldung, aber für die Geräte-ID eines anderen PCs.</summary>
    public static string SignDeregistrationFor(Guid otherDevice)
    {
        var deployment = ZweiGeraete.LadeDeployment();
        var trust = ZweiGeraete.LadeVertrauen(deployment);
        return Convert.ToBase64String(trust.SigniereAbmeldung(otherDevice, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Boot-Call dieses PCs (echte Identität, Rolle User) mit erfundenem Anhang. <paramref name="claimedCounter"/> und die
    /// Epoche der Vertrauensliste lassen A glauben, hier liege eine neuere Konfiguration.
    /// </summary>
    public static BootCallMessage BuildBootCall(int claimedCounter, IReadOnlyList<KnownDeviceSummary> gossip, string? signedDeregistration)
    {
        var deployment = ZweiGeraete.LadeDeployment();
        var identity = LiveIdentityFactory.Create(new SettingsStore().Load(), deployment);
        var trust = ZweiGeraete.LadeVertrauen(deployment);
        return new BootCallMessage(
            MessageKind.Announce, identity.CustomerGroupId, identity.DeviceId, identity.ComputerName, identity.User, identity.RoomName,
            identity.RoomNumber, identity.Role, identity.IsRemoteSession, AppConstants.AlarmTcpPort, identity.ProgramVersion,
            claimedCounter, DateTimeOffset.UtcNow, gossip, identity.FirstSeenUtc, LastInstalledAtUtc: identity.LastInstalledAtUtc,
            SignierteAbmeldung: signedDeregistration, ConfigEpoche: trust.Liste.Epoche);
    }

    public static void SendBootCall(BootCallMessage message, string targetIp)
    {
        using var udp = new UdpClient();
        var bytes = JsonSerializer.SerializeToUtf8Bytes(message, Wire);
        udp.Send(bytes, bytes.Length, new IPEndPoint(IPAddress.Parse(targetIp), AppConstants.DiscoveryUdpPort));
    }

    /// <summary>Gossip-Eintrag über ein fremdes Gerät: Deaktivierung und „deinstalliert“, beides mit Zeitstempel in der Zukunft.</summary>
    public static KnownDeviceSummary ForgedStatus(Guid device, string ip, Role role, int tcpPort) =>
        new(device, "gefaelscht", "nutzer", "Raum", "0", role, ip, tcpPort, null, LicenseOverride.ForceDisabled,
            DateTimeOffset.UtcNow.AddHours(1), true, DateTimeOffset.UtcNow.AddHours(1));

    /// <summary>Regel, die das Lauschen des Testprozesses auf dem Config-Port zulässt, damit keine Windows-Abfrage das Bild verdeckt.</summary>
    private const string FirewallRule = "HaelpMi E2E Angriff (Testvorbereitung)";

    /// <summary>
    /// Gibt sich als Gerät mit der neueren Konfiguration aus: antwortet auf jeden Abruf von A mit dem vorgegebenen Umschlag. Der
    /// echte Agent dieses PCs muss beendet sein, denn er besetzt denselben Port.
    /// </summary>
    internal sealed class FakeConfigPeer : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Any, AppConstants.ConfigSyncTcpPort);
        private readonly CancellationTokenSource _stop = new();
        private readonly byte[] _answer;
        private readonly byte[] _emptyAnswer;
        private int _pulls;

        public FakeConfigPeer(byte[] envelope, Guid customerGroup)
        {
            var response = new ConfigSyncPullResponseMessage(customerGroup, SignierteKonfiguration: Convert.ToBase64String(envelope));
            _answer = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(response, Wire) + "\n");
            _emptyAnswer = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new ConfigSyncPullResponseMessage(customerGroup), Wire) + "\n");

            var rule = Prozess.Ausfuehren("netsh.exe",
                $"advfirewall firewall add rule name=\"{FirewallRule}\" dir=in action=allow protocol=TCP localport={AppConstants.ConfigSyncTcpPort} profile=any");
            Xunit.Assert.True(rule.ExitCode == 0, $"Firewall-Regel für den Angriffstest nicht angelegt: {rule.Ausgabe}");
            _listener.Start();
            _ = Task.Run(() => AcceptLoopAsync(_stop.Token));
        }

        /// <summary>Wie oft A die Konfiguration abgerufen hat.</summary>
        public int Pulls => Volatile.Read(ref _pulls);

        public async Task WaitForPullAsync(TimeSpan timeout, string message)
        {
            var before = Pulls;
            await HaelpMiApp.WarteBisAsync(() => Pulls > before, timeout, message);
        }

        private async Task AcceptLoopAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    using var client = await _listener.AcceptTcpClientAsync(ct);
                    await using var stream = client.GetStream();
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    timeout.CancelAfter(TimeSpan.FromSeconds(5));
                    var line = await BoundedLineReader.ReadLineAsync(stream, timeout.Token);
                    var request = line is null ? null : JsonSerializer.Deserialize<ConfigSyncPullRequestMessage>(line, Wire);
                    // A holt zusätzlich den Ausweis dieses Geräts; nur der Abruf der Konfiguration zählt.
                    var configRequest = request is { NurAusweis: false };
                    await stream.WriteAsync(configRequest ? _answer : _emptyAnswer, timeout.Token);
                    await stream.FlushAsync(timeout.Token);
                    if (configRequest)
                    {
                        Interlocked.Increment(ref _pulls);
                    }
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException)
                {
                    // Ein abgebrochener Abruf von A zählt nicht; der nächste wird beantwortet.
                }
            }
        }

        public void Dispose()
        {
            _stop.Cancel();
            _listener.Stop();
            _stop.Dispose();
            Prozess.Ausfuehren("netsh.exe", $"advfirewall firewall delete rule name=\"{FirewallRule}\"");
        }
    }
}
