namespace HaelpMi.InstallCreator.Kundendaten;

/// <summary>
/// Hält den zuletzt geladenen Stand und schreibt jede Änderung sofort in den Tresor. Schlägt das
/// Schreiben fehl, bleibt <see cref="Daten"/> unverändert und der Aufrufer bekommt die Ausnahme.
/// </summary>
internal sealed class KundenSpeicher(IKundenTresor tresor)
{
    private const int MaxVersuche = 3;

    private readonly SemaphoreSlim _sperre = new(1, 1);
    private bool _eintragVorhanden;
    private bool _neuanlageErlaubt;

    /// <summary>Nur lesen; Änderungen ausschließlich über <see cref="AendernAsync{T}"/>.</summary>
    public KundenDaten Daten { get; private set; } = new();

    public bool EintragVorhanden => _eintragVorhanden;

    /// <summary>
    /// Erst nach Rückfrage aufrufen: Fehlt der Eintrag nur wegen eines falschen Kontos oder Namens, bekämen
    /// Bestandskunden sonst neue Schlüssel, zu denen ihre Lizenzen nicht passen.
    /// </summary>
    public void NeuanlageErlauben() => _neuanlageErlaubt = true;

    /// <summary>Gerade wird geladen oder gespeichert.</summary>
    public bool Beschaeftigt => _sperre.CurrentCount == 0;

    public async Task LadenAsync()
    {
        await _sperre.WaitAsync();
        try
        {
            await LadenOhneSperreAsync();
        }
        finally
        {
            _sperre.Release();
        }
    }

    /// <param name="aenderung">
    /// Läuft nach einem Konflikt auf dem neu geladenen Stand noch einmal, muss also mehrfach anwendbar sein.
    /// </param>
    public async Task<T> AendernAsync<T>(Func<KundenDaten, T> aenderung)
    {
        await _sperre.WaitAsync();
        try
        {
            for (var versuch = 1; ; versuch++)
            {
                if (!_eintragVorhanden && !_neuanlageErlaubt)
                {
                    throw new TresorException("Im Tresor liegen keine Kundendaten, und das Anlegen wurde nicht bestätigt. Bitte den InstallCreator neu starten.");
                }
                var neu = Daten.Kopie();
                var ergebnis = aenderung(neu);
                neu.Revision++;
                neu.SchreibId = Guid.NewGuid();
                try
                {
                    await tresor.SpeichernAsync(neu, _eintragVorhanden ? Daten.SchreibId : null);
                    Daten = neu;
                    _eintragVorhanden = true;
                    return ergebnis;
                }
                catch (TresorKonfliktException) when (versuch < MaxVersuche)
                {
                    await LadenOhneSperreAsync();
                }
            }
        }
        finally
        {
            _sperre.Release();
        }
    }

    private async Task LadenOhneSperreAsync()
    {
        var geladen = await tresor.LadenAsync();
        if (geladen is null && _eintragVorhanden)
        {
            throw new TresorException(
                "Der Eintrag mit den Kundendaten ist nicht mehr im Tresor. Bitte in Vaultwarden im Papierkorb nachsehen und ihn wiederherstellen.");
        }
        _eintragVorhanden = geladen is not null;
        Daten = geladen ?? new KundenDaten();
    }
}
