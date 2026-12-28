namespace HaelpMi.Core.UpdateService;

/// <summary>Begrenzt Anfragen je Zeitfenster. Ein lokaler Nutzer soll den Dienst nicht mit Prüfungen und Datenübertragungen beschäftigen können.</summary>
public sealed class AttemptLimiter(TimeProvider clock, int maxAttempts, TimeSpan window)
{
    private readonly Queue<long> _attempts = new();
    private readonly object _lock = new();

    public bool TryAcquire()
    {
        lock (_lock)
        {
            while (_attempts.Count > 0 && clock.GetElapsedTime(_attempts.Peek()) > window)
            {
                _attempts.Dequeue();
            }

            if (_attempts.Count >= maxAttempts)
            {
                return false;
            }

            _attempts.Enqueue(clock.GetTimestamp());
            return true;
        }
    }
}
