using System.Text.Json;
using HaelpMi.Core.Storage;

namespace HaelpMi.Core.Vertrauen;

/// <summary>
/// Ausweise und Vertrauensliste dieses PCs im Programmordner. Nur die Installation schreibt hier; normale Nutzer dürfen
/// nur lesen. Beides ist nicht geheim, die Schlüssel dazu liegen im Windows-Schlüsselspeicher.
/// </summary>
public sealed class Ausweisablage(string ordner)
{
    private string AusweisPfad => Path.Combine(ordner, "ausweise.json");

    private string ListenPfad => Path.Combine(ordner, "vertrauensliste.bin");

    /// <returns><c>null</c>, wenn der Ausweis fehlt oder die Datei beschädigt ist.</returns>
    public Ausweis? Lade(Schluesselzweck zweck)
    {
        var dateien = LadeDatei();
        var eintrag = zweck == Schluesselzweck.Admin ? dateien?.Admin : dateien?.Geraet;
        return eintrag is { Zertifikat: { } zertifikat, Zwischenstelle: { } zwischenstelle } ? new Ausweis(zertifikat, zwischenstelle) : null;
    }

    /// <returns><c>null</c>, wenn die Liste fehlt.</returns>
    public byte[]? LadeVertrauensliste() => File.Exists(ListenPfad) ? File.ReadAllBytes(ListenPfad) : null;

    internal void Speichere(Ausweis geraet, Ausweis? admin, byte[]? neueListe)
    {
        if (neueListe is not null)
        {
            File.WriteAllBytes(ListenPfad + ".neu", neueListe);
            File.Move(ListenPfad + ".neu", ListenPfad, overwrite: true);
        }

        JsonFileStore.Save(AusweisPfad, new Datei { Geraet = Eintrag.Aus(geraet), Admin = admin is null ? null : Eintrag.Aus(admin) });
    }

    private Datei? LadeDatei()
    {
        try
        {
            return JsonFileStore.Load<Datei>(AusweisPfad);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed class Datei
    {
        public Eintrag? Geraet { get; init; }

        public Eintrag? Admin { get; init; }
    }

    private sealed class Eintrag
    {
        public byte[]? Zertifikat { get; init; }

        public byte[]? Zwischenstelle { get; init; }

        public static Eintrag Aus(Ausweis ausweis) =>
            new() { Zertifikat = ausweis.Geraet.ToArray(), Zwischenstelle = ausweis.Zwischenstelle.ToArray() };
    }
}
