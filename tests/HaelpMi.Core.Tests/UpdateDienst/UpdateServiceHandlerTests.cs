using System.Text.Json;
using HaelpMi.Core.UpdateService;
using Xunit;

namespace HaelpMi.Core.Tests.UpdateDienst;

/// <summary>
/// Gespräche mit dem Dienst über die Rahmen der Pipe. Der Test spielt den Agent und den Angreifer: lokaler Nutzer mit
/// beliebigen Bytes. Jeder Angriff hat eine Gegenprobe, in der dieselbe Nachricht mit gültiger Signatur wirkt.
/// </summary>
public sealed class UpdateServiceHandlerTests : IDisposable
{
    private const string ServiceVersion = "0.48.28";
    private readonly UpdateKit _kit = new();
    private readonly FakeUpdateEnvironment _env = new();
    private readonly UpdateJournalStore _journal;
    private readonly AgentHandshake _handshake;
    private readonly TrustListStore _trust;
    private readonly string _json;
    private string? _blocked;

    public UpdateServiceHandlerTests()
    {
        _journal = new UpdateJournalStore(_kit.Paths.JournalFile, _kit.Paths.ResultFile);
        _handshake = new AgentHandshake(_kit.Paths.ExpectedAgentsFile, _kit.Paths.ReadyAgentsFile);
        _trust = new TrustListStore(_kit.Paths.TrustListFile, Path.Combine(_kit.Paths.ProgramFolder, "x.bin"), _kit.Trust.Anker);
        _trust.Submit(_kit.Trust.ListeBytes());
        _json = _kit.ApprovalJson();
    }

    public void Dispose() => _kit.Dispose();

    private UpdateServiceHandler Handler(HandlerLimits? limits = null)
    {
        var checker = new UpdateChecker(_trust.Current, () => _kit.Device, _kit.State, new FreshnessVerifier(_kit.Clock, TimeSpan.FromSeconds(60)), _kit.Audit, _kit.Keys);
        return new UpdateServiceHandler(
            checker, new UpdatePreparer(_kit.Paths, _env, _journal, _kit.Audit), _kit.Paths, () => _kit.Device, _kit.State, _journal,
            _handshake, _trust, _kit.Audit, ServiceVersion, () => UpdateKit.InstalledVersion, () => _blocked, limits ?? new HandlerLimits(), _kit.Clock);
    }

    private static async Task<(FrameType Type, byte[] Payload)> Talk(UpdateServiceHandler handler, FrameType type, byte[] payload, int pid = 4711)
    {
        var (client, server) = DuplexStream.Create();
        var serving = handler.HandleAsync(server, new ClientInfo(pid), CancellationToken.None);
        await Protocol.WriteAsync(client, type, payload, CancellationToken.None);
        var reply = await Protocol.ReadAsync(client, Protocol.MaxFrame, CancellationToken.None);
        client.CompleteWriting();
        await serving;
        return reply!.Value;
    }

    private static RejectionKind Kind((FrameType Type, byte[] Payload) reply)
    {
        Assert.Equal(FrameType.Rejected, reply.Type);
        return (RejectionKind)reply.Payload[0];
    }

    /// <summary>Das ganze Gespräch: Anfrage, Paket, Challenge, Antwort. <paramref name="mutate"/> verändert, was gesendet wird.</summary>
    private async Task<(FrameType Type, byte[] Payload)> Install(
        UpdateServiceHandler handler, byte[]? manifest = null, byte[]? approval = null, byte[]? package = null,
        Func<byte[], byte[]>? answer = null, bool sendEnd = true, int extraBytes = 0, bool alarm = false)
    {
        manifest ??= _kit.ManifestFile();
        approval ??= _kit.Approval(_json);
        package ??= _kit.Package;
        var (client, server) = DuplexStream.Create();
        var serving = handler.HandleAsync(server, new ClientInfo(4711), CancellationToken.None);

        await Protocol.WriteAsync(client, FrameType.Install, Protocol.Join(manifest, approval), CancellationToken.None);
        var first = (await Protocol.ReadAsync(client, Protocol.MaxFrame, CancellationToken.None))!.Value;
        if (first.Type != FrameType.Ok)
        {
            client.CompleteWriting();
            await serving;
            return first;
        }

        for (var offset = 0; offset < package.Length; offset += Protocol.ChunkSize)
        {
            await Protocol.WriteAsync(client, FrameType.PackageChunk, package.AsMemory(offset, Math.Min(Protocol.ChunkSize, package.Length - offset)), CancellationToken.None);
        }

        if (extraBytes > 0)
        {
            await Protocol.WriteAsync(client, FrameType.PackageChunk, new byte[extraBytes], CancellationToken.None);
        }

        if (sendEnd)
        {
            await Protocol.WriteAsync(client, FrameType.PackageEnd, ReadOnlyMemory<byte>.Empty, CancellationToken.None);
        }

        var challenge = (await Protocol.ReadAsync(client, Protocol.MaxFrame, CancellationToken.None))!.Value;
        if (challenge.Type != FrameType.Challenge)
        {
            client.CompleteWriting();
            await serving;
            return challenge;
        }

        var response = _kit.Answer(challenge.Payload, _json);
        await Protocol.WriteAsync(client, FrameType.FreshnessResponse, answer?.Invoke(response) ?? response, CancellationToken.None);
        var last = (await Protocol.ReadAsync(client, Protocol.MaxFrame, CancellationToken.None))!.Value;
        if (last.Type == FrameType.AlarmQuery)
        {
            await Protocol.WriteAsync(client, FrameType.AlarmAnswer, new byte[] { alarm ? (byte)1 : (byte)0 }, CancellationToken.None);

            last = (await Protocol.ReadAsync(client, Protocol.MaxFrame, CancellationToken.None))!.Value;
        }

        client.CompleteWriting();
        await serving;
        return last;
    }

    [Fact]
    public async Task Gegenprobe_GueltigesUpdate_WirdVorbereitet_PaketLiegtImGeschuetztenOrdner()
    {
        var reply = await Install(Handler());

        Assert.Equal(FrameType.Ok, reply.Type);
        Assert.Equal(UpdatePhase.BackedUp, _journal.Load()!.Phase);
        Assert.Equal(_kit.Package, File.ReadAllBytes(_kit.Paths.PackageFile(UpdateKit.NewVersion)));
        Assert.Contains("StartHelper", _env.Calls);
        Assert.Equal(UpdateKit.InstalledVersion, _journal.Load()!.FromVersion);
    }

    [Fact]
    public async Task Alarm_VorDemBeenden_LehntAbUndStartetNichts()
    {
        var reply = await Install(Handler(), alarm: true);

        Assert.Equal(RejectionKind.AlarmActive, Kind(reply));
        Assert.Null(_journal.Load());
        Assert.DoesNotContain("StartHelper", _env.Calls);
    }

    [Fact]
    public async Task Status_ZeigtVersionenStandUndLetztesErgebnis()
    {
        _kit.State.RecordApproval(new HaelpMi.Core.Vertrauen.FreigabeStand(1, 3, false));
        _journal.SaveResult(new UpdateResult("1.0.0", true, "OK", _kit.Clock.GetUtcNow()));

        var reply = await Talk(Handler(), FrameType.Status, []);
        var status = JsonSerializer.Deserialize<ServiceStatus>(reply.Payload)!;

        Assert.Equal(FrameType.StatusReply, reply.Type);
        Assert.Equal(UpdateKit.InstalledVersion, status.InstalledVersion);
        Assert.Equal(3, status.ApprovalNumber);
        Assert.Equal(1, status.TrustListNumber);
        Assert.True(status.UpdatesPossible);
        Assert.Equal("OK", status.LastResult!.Code);
    }

    [Fact]
    public async Task Status_ZeigtDassUpdatesVerweigertWerden_WennDieStartpruefungScheiterte()
    {
        _blocked = "Ordnerrechte";

        var status = JsonSerializer.Deserialize<ServiceStatus>((await Talk(Handler(), FrameType.Status, [])).Payload)!;

        Assert.False(status.UpdatesPossible);
    }

    [Fact]
    public async Task VerweigerterStart_NimmtKeinUpdateAn_ObwohlAllesEchtIst()
    {
        _blocked = "RedirectionGuard";

        Assert.Equal(RejectionKind.NotReady, Kind(await Install(Handler())));
        Assert.Null(_journal.Load());
    }

    [Fact]
    public async Task Angriff_FremdSigniertesManifest_UndFreigabeOhneGueltigeSignatur_WerdenAbgelehnt()
    {
        using var foreign = new UpdateKit(providerSeed: 9);

        Assert.Equal(RejectionKind.Invalid, Kind(await Install(Handler(), manifest: foreign.ManifestFile())));
        Assert.Equal(RejectionKind.Invalid, Kind(await Install(Handler(), approval: foreign.Approval(_json))));
        Assert.Null(_journal.Load());
        Assert.Contains("update.rejected", File.ReadAllText(_kit.Paths.AuditLogFile));
        Assert.False(File.Exists(_kit.Paths.PackageFile(UpdateKit.NewVersion)));
    }

    [Fact]
    public async Task Angriff_VeraendertesPaket_WirdNachDemHochladenAbgelehnt_UndNichtAbgelegt()
    {
        var changed = (byte[])_kit.Package.Clone();
        changed[500] ^= 1;

        Assert.Equal(RejectionKind.Invalid, Kind(await Install(Handler(), package: changed)));
        Assert.Null(_journal.Load());
        Assert.False(File.Exists(_kit.Paths.PackageFile(UpdateKit.NewVersion)));
        Assert.False(File.Exists(_kit.Paths.PackageFile(UpdateKit.NewVersion) + ".part"));
    }

    [Fact]
    public async Task Angriff_MehrOderWenigerBytesAlsImManifest_WirdAbgelehnt()
    {
        Assert.Equal(RejectionKind.Invalid, Kind(await Install(Handler(), extraBytes: 10)));
        Assert.Equal(RejectionKind.Invalid, Kind(await Install(Handler(), package: _kit.Package[..^5])));
        Assert.Null(_journal.Load());
        Assert.False(File.Exists(_kit.Paths.PackageFile(UpdateKit.NewVersion) + ".part"));
    }

    [Fact]
    public async Task Angriff_AktualitaetsantwortFehlerhaft_WirdAbgelehnt_PaketBleibtNichtBeiBereitschaft()
    {
        var reply = await Install(Handler(), answer: _ => [1, 2, 3]);

        Assert.Equal(RejectionKind.Invalid, Kind(reply));
        Assert.Null(_journal.Load());
        Assert.DoesNotContain("StartHelper", _env.Calls);
    }

    [Fact]
    public async Task Angriff_AlteAktualitaetsantwort_ZurAnderenChallenge_WirdAbgelehnt()
    {
        var recorded = _kit.Answer(new byte[32], _json);

        Assert.Equal(RejectionKind.Invalid, Kind(await Install(Handler(), answer: _ => recorded)));
    }

    [Fact]
    public async Task Angriff_Replay_EinerGestopptenFreigabe_NachDemStoppWirktNichts()
    {
        var handler = Handler();
        var stop = _kit.Approval(_kit.ApprovalJson(number: 2, stopped: true));
        Assert.Equal(RejectionKind.Invalid, Kind(await Install(handler, approval: stop)));

        Assert.Equal(RejectionKind.Invalid, Kind(await Install(handler, approval: _kit.Approval(_json))));
    }

    [Fact]
    public async Task Angriff_BeliebigeBytes_UndUnbekannteBefehle_WerdenAbgewiesen_DerDienstBleibtHeil()
    {
        var handler = Handler();

        Assert.Equal(RejectionKind.Invalid, Kind(await Talk(handler, FrameType.Install, [1, 2, 3])));
        Assert.Equal(RejectionKind.Invalid, Kind(await Talk(handler, FrameType.PackageChunk, [1])));
        Assert.Equal(RejectionKind.Invalid, Kind(await Talk(handler, FrameType.TrustList, new byte[100])));

        var (client, server) = DuplexStream.Create();
        var serving = handler.HandleAsync(server, new ClientInfo(1), CancellationToken.None);
        await client.WriteAsync(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 1, 2 });
        var reply = await Protocol.ReadAsync(client, Protocol.MaxFrame, CancellationToken.None);
        client.CompleteWriting();
        await serving;
        Assert.Equal(RejectionKind.Invalid, Kind(reply!.Value));

        Assert.Equal(FrameType.StatusReply, (await Talk(handler, FrameType.Status, [])).Type);
    }

    [Fact]
    public async Task Pfade_Argumente_UndVersionsnummern_KommenNieVomAufrufer()
    {
        // Ein Aufrufer kann nur Daten senden. Die Version im Dateinamen stammt aus dem geprüften Manifest.
        await Install(Handler());

        var files = Directory.GetFiles(_kit.Paths.PackageFolder);
        Assert.Equal([_kit.Paths.PackageFile(UpdateKit.NewVersion)], files);
    }

    [Fact]
    public async Task Begrenzung_Muell_VerbrauchtDenZaehlerNicht_GueltigeVorpruefungenSchon()
    {
        var handler = Handler(new HandlerLimits { MaxInstallAttempts = 1 });

        // Müll scheitert vor dem Zähler: Ein lokaler Nutzer kann so niemanden aussperren.
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(RejectionKind.Invalid, Kind(await Talk(handler, FrameType.Install, Protocol.Join(new byte[1], new byte[1]))));
        }

        Assert.Equal(FrameType.Ok, (await Install(handler)).Type);
        _kit.State.RecordApproval(new HaelpMi.Core.Vertrauen.FreigabeStand(1, 1, false));
        Assert.Equal(RejectionKind.TooOften, Kind(await Install(handler)));

        _kit.Clock.Advance(TimeSpan.FromMinutes(11));
        Assert.Equal(RejectionKind.Busy, Kind(await Install(handler)));
    }

    [Fact]
    public async Task StilleVerbindung_HaeltDenPlatzNurKurz()
    {
        var handler = Handler(new HandlerLimits { FirstFrameTimeout = TimeSpan.FromMilliseconds(200) });
        var (_, server) = DuplexStream.Create();

        var finished = handler.HandleAsync(server, new ClientInfo(4711), CancellationToken.None);

        Assert.Same(finished, await Task.WhenAny(finished, Task.Delay(TimeSpan.FromSeconds(5))));
    }

    [Fact]
    public async Task ZweitesUpdateWaehrendEinesLaufenden_WirdAbgewiesen()
    {
        var handler = Handler();
        Assert.Equal(FrameType.Ok, (await Install(handler)).Type);

        // Das Journal steht noch: Der Helfer arbeitet. Gegenprobe: ohne Journal wäre es durchgegangen (siehe erster Test).
        _kit.State.RecordApproval(new HaelpMi.Core.Vertrauen.FreigabeStand(1, 1, false));
        Assert.Equal(RejectionKind.Busy, Kind(await Install(handler)));
    }

    [Fact]
    public async Task Vertrauensliste_NeueWirdUebernommen_AlteUndFremdeNicht()
    {
        var handler = Handler();

        Assert.Equal(FrameType.Ok, (await Talk(handler, FrameType.TrustList, _kit.Trust.ListeBytes(nummer: 2))).Type);
        Assert.Equal(2, _trust.Current()!.Nummer);
        Assert.Equal(RejectionKind.Invalid, Kind(await Talk(handler, FrameType.TrustList, _kit.Trust.ListeBytes(nummer: 1))));
        Assert.Equal(RejectionKind.Invalid, Kind(await Talk(handler, FrameType.TrustList, new HaelpMi.Core.Tests.VertrauenTestUmgebung().ListeBytes(nummer: 9))));
        Assert.Equal(2, _trust.Current()!.Nummer);
    }

    [Fact]
    public async Task AgentBereit_NurMitEinmalwert_UndPassendemSelbsttest()
    {
        var token = AgentHandshake.NewToken();
        _handshake.Expect([new ExpectedAgent(2, AgentHandshake.HashOf(token))]);
        var good = JsonSerializer.SerializeToUtf8Bytes(new AgentSelfTestReport("1.0.1", true, true, true), new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var bad = JsonSerializer.SerializeToUtf8Bytes(new AgentSelfTestReport("1.0.1", true, false, true), new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var handler = Handler();

        Assert.Equal(RejectionKind.Invalid, Kind(await Talk(handler, FrameType.AgentReady, Protocol.Join("falsch"u8.ToArray(), good), pid: 1)));
        Assert.Equal(RejectionKind.Invalid, Kind(await Talk(handler, FrameType.AgentReady, Protocol.Join(System.Text.Encoding.ASCII.GetBytes(token), bad), pid: 1)));
        Assert.Empty(_handshake.Ready());

        Assert.Equal(FrameType.Ok, (await Talk(handler, FrameType.AgentReady, Protocol.Join(System.Text.Encoding.ASCII.GetBytes(token), good), pid: 4242)).Type);
        Assert.Equal([new ReadyAgent(4242, 2, "1.0.1")], _handshake.Ready());
    }

    [Fact]
    public async Task AgentBereit_GarbageUndFalscheFeldzahl_WirdAbgewiesen()
    {
        var handler = Handler();

        Assert.Equal(RejectionKind.Invalid, Kind(await Talk(handler, FrameType.AgentReady, [1, 2, 3])));
        Assert.Equal(RejectionKind.Invalid, Kind(await Talk(handler, FrameType.AgentReady, Protocol.Join(new byte[1], "kein json"u8.ToArray()))));
    }

    [Fact]
    public async Task VerbindungOhneEineEinzigeNachricht_UndAbbruchMittendrin_LassenDenDienstUnveraendert()
    {
        var handler = Handler();
        var (client, server) = DuplexStream.Create();
        var serving = handler.HandleAsync(server, new ClientInfo(1), CancellationToken.None);
        client.CompleteWriting();
        await serving;

        var (client2, server2) = DuplexStream.Create();
        var serving2 = handler.HandleAsync(server2, new ClientInfo(1), CancellationToken.None);
        await Protocol.WriteAsync(client2, FrameType.Install, Protocol.Join(_kit.ManifestFile(), _kit.Approval(_json)), CancellationToken.None);
        await Protocol.ReadAsync(client2, Protocol.MaxFrame, CancellationToken.None);
        await Protocol.WriteAsync(client2, FrameType.PackageChunk, new byte[100], CancellationToken.None);
        client2.CompleteWriting();
        await serving2;

        Assert.Null(_journal.Load());
        Assert.False(File.Exists(_kit.Paths.PackageFile(UpdateKit.NewVersion) + ".part"));
        Assert.Equal(FrameType.Ok, (await Install(handler)).Type);
    }

    [Fact]
    public async Task LangsamerAufrufer_WirdNachDemZeitlimitAbgebrochen()
    {
        var handler = Handler(new HandlerLimits { ReadTimeout = TimeSpan.FromMilliseconds(200) });
        var (client, server) = DuplexStream.Create();

        // Der Client sendet nichts. Der Dienst gibt die Verbindung frei, statt ewig zu warten.
        await handler.HandleAsync(server, new ClientInfo(1), CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));
        client.CompleteWriting();
    }
}
