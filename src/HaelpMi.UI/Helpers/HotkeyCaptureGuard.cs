namespace HaelpMi.UI.Helpers;

/// <summary>
/// Hält die Alarm-Kürzel abgeschaltet, solange ein Tastenkürzel-Feld auf eine Eingabe wartet. <see cref="Stop"/> gibt
/// auch dann frei, wenn die Abschaltung noch unterwegs ist (Feld sofort wieder verlassen). Nach einer übernommenen
/// Eingabe verlässt das Feld den Eingabemodus selbst, damit die Kürzel nicht unbemerkt abgeschaltet bleiben.
/// </summary>
public sealed class HotkeyCaptureGuard(Func<Task<IDisposable?>> suspend)
{
    private Task<IDisposable?>? _suspension;
    private bool _accepted;

    public void Start()
    {
        _accepted = false;
        _suspension ??= suspend();
    }

    /// <summary>Das Feld hat eine Eingabe übernommen (neues Kürzel oder gelöscht).</summary>
    public void Accept() => _accepted = true;

    /// <summary>
    /// Beim Loslassen einer Taste: true genau einmal, sobald nach <see cref="Accept"/> keine Taste der Eingabe mehr
    /// gedrückt ist. Vorher nicht: Das wieder angemeldete Kürzel würde mit den noch gehaltenen Tasten den Alarm auslösen.
    /// </summary>
    public bool ShouldLeave(bool keysStillDown)
    {
        if (!_accepted || keysStillDown)
        {
            return false;
        }

        _accepted = false;
        return true;
    }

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
