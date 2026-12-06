namespace HaelpMi.UI.Helpers;

/// <summary>
/// Hält die Alarm-Kürzel abgeschaltet, solange ein Tastenkürzel-Feld auf eine Eingabe wartet. <see cref="Stop"/> gibt
/// auch dann frei, wenn die Abschaltung noch unterwegs ist (Feld sofort wieder verlassen).
/// </summary>
public sealed class HotkeyCaptureGuard(Func<Task<IDisposable?>> suspend)
{
    private Task<IDisposable?>? _suspension;

    public void Start() => _suspension ??= suspend();

    public void Stop()
    {
        if (_suspension is { } suspension)
        {
            _suspension = null;
            _ = ReleaseAsync(suspension);
        }
    }

    private static async Task ReleaseAsync(Task<IDisposable?> suspension) => (await suspension)?.Dispose();
}
