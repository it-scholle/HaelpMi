using HaelpMi.Core.Audio;
using HaelpMi.Core.Models;
using NAudio.Wave;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>
/// Läuft bewusst gegen die echte NAudio/WASAPI-Pipeline statt gegen ein Mock - der
/// Fehlerbericht 07.08.2026 ("kein Signalton, kein Fehler, kompletter Stillstand") war
/// genau ein Fehler IN dieser Integration (NAudios SampleToWaveProvider + WasapiOut.Dispose
/// hingen sich auf einer Testumgebung unbegrenzt auf, siehe Kommentar in
/// MultiDeviceAlarmPlayer.cs) - ein reines Unit-Test-Mock hätte das nie gefangen. Braucht
/// mindestens ein aktives Wiedergabegerät (WASAPI Render/Active) auf dem Testrechner, um
/// aussagekräftig zu sein - auf CI-Maschinen ganz ohne Audiogerät ist ein leerer Durchlauf
/// (kein Play, kein Hang) ebenfalls ein gültiges, wenn auch weniger scharfes Ergebnis.
///
/// Nutzerwunsch 20.08.2026: läuft seit hier mit <c>silent: true</c> - derselbe echte
/// WASAPI-Pfad (Geräte, Mute/Lautstärke, WasapiOut, Timeout-Sicherheitsnetz) bleibt
/// vollständig unter Test, nur die abgespielte Nutzlast ist stumm. Grund: genau dieser Test
/// war es, der unregelmäßig und ungefragt hörbar auf einer Session-VM piepte (siehe
/// CLAUDE.md-Abschnitt "Tests").
/// </summary>
public class AudioTests
{
    [Fact]
    public async Task PlayOnAllActiveDevicesAsync_CompletesWithinBoundedTime_DoesNotHang()
    {
        // Regressionstest für den 07.08.2026 live gemeldeten und nachgestellten Bug: die
        // Wiedergabe blieb auf mindestens einer Testumgebung (ARM64-Windows) unbegrenzt
        // hängen (WasapiOut.Dispose() kehrte nie zurück, nachdem NAudios interne
        // Float->Byte-Konvertierung eine ArrayTypeMismatchException geworfen hatte) - kein
        // Fehler, keine Rückmeldung, einfach Stillstand. Der eigentliche Ton dauert nur
        // ca. 1-2s (siehe IncomingSoundCatalog) - 15s WaitAsync ist großzügig, aber endlich;
        // ein erneutes unbegrenztes Hängen lässt diesen Test zuverlässig mit einem klaren
        // Timeout fehlschlagen statt den gesamten Testlauf für immer zu blockieren.
        var messages = new List<string>();
        var player = new MultiDeviceAlarmPlayer(messages.Add);
        var option = IncomingSoundCatalog.Resolve(IncomingSoundCatalog.DefaultId);

        var playTask = player.PlayOnAllActiveDevicesAsync(option, silent: true);

        var exception = await Record.ExceptionAsync(() => playTask.WaitAsync(TimeSpan.FromSeconds(15)));

        Assert.Null(exception);
        // Kein Wiedergabegerät auf dem Testrechner ist ein gültiger, wenn auch schwächerer
        // Testlauf (siehe Klassenkommentar) - dann steht hier genau die eine erwartete
        // Meldung und sonst keine Fehlschlag-Meldung.
        Assert.DoesNotContain(messages, m => m.Contains("fehlgeschlagen", StringComparison.Ordinal) || m.Contains("abgebrochen", StringComparison.Ordinal));
    }

    /// <summary>
    /// WasapiOut meldet einen Wiedergabefehler auf seinem eigenen Wiedergabe-Thread, und sein Dispose wartet auf
    /// genau diesen Thread. Läuft Dispose dort, hängt es endlos; Stummschaltung und Lautstärke blieben verstellt.
    /// </summary>
    [Fact]
    public async Task PlayToEndAsync_PlaybackFails_DisposesOutsideOfPlaybackThread()
    {
        var output = new FehlschlagenderPlayer();
        var provider = new SilenceProvider(AlarmToneGenerator.Format);

        // Task.Run wie beim Alarmempfang: ohne SynchronizationContext, der die Fortsetzung sonst umleiten würde.
        var wiedergabe = Task.Run(() => MultiDeviceAlarmPlayer.PlayToEndAsync(output, provider, CancellationToken.None));

        await Assert.ThrowsAsync<InvalidOperationException>(() => wiedergabe.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.NotNull(output.DisposeThread);
        Assert.NotSame(output.WiedergabeThread, output.DisposeThread);
    }

    private sealed class FehlschlagenderPlayer : IWavePlayer
    {
        public Thread? WiedergabeThread { get; private set; }
        public Thread? DisposeThread { get; private set; }

        public float Volume { get; set; }
        public PlaybackState PlaybackState => PlaybackState.Stopped;
        public WaveFormat OutputWaveFormat => AlarmToneGenerator.Format;
        public event EventHandler<StoppedEventArgs>? PlaybackStopped;

        public void Init(IWaveProvider waveProvider)
        {
        }

        public void Play()
        {
            WiedergabeThread = new Thread(() =>
            {
                // Erst melden, wenn PlayToEndAsync sicher schon auf das Ende wartet.
                Thread.Sleep(300);
                PlaybackStopped?.Invoke(this, new StoppedEventArgs(new InvalidOperationException("Gerät weg")));
            }) { IsBackground = true };
            WiedergabeThread.Start();
        }

        public void Pause()
        {
        }

        public void Stop()
        {
        }

        public void Dispose() => DisposeThread = Thread.CurrentThread;
    }
}
