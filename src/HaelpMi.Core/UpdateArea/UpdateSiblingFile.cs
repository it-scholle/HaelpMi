namespace HaelpMi.Core.UpdateArea;

/// <summary>Findet im selben Ordner die Schwesterdatei eines Updates (<c>.exe</c> ↔ <c>.manifest</c>, gleicher Name).</summary>
public static class UpdateSiblingFile
{
    public const string ProgramExtension = ".exe";
    public const string ManifestExtension = ".manifest";

    /// <summary>Die Dateiendung gehört zu einer Update-Datei.</summary>
    public static bool IsUpdateFile(string path) => Kind(path) != SiblingKind.Other;

    /// <summary>
    /// Setzt den Pfad der Schwesterdatei zusammen. <c>null</c>, wenn <paramref name="chosen"/> weder Programm- noch Echtheitsdatei ist.
    /// Ob die Datei existiert, prüft der Aufrufer.
    /// </summary>
    public static (string Exe, string Manifest)? Pair(string chosen)
    {
        var kind = Kind(chosen);
        if (kind == SiblingKind.Other)
        {
            return null;
        }

        var stem = Path.Combine(Path.GetDirectoryName(chosen) ?? "", Path.GetFileNameWithoutExtension(chosen));
        return kind == SiblingKind.Program
            ? (chosen, stem + ManifestExtension)
            : (stem + ProgramExtension, chosen);
    }

    private enum SiblingKind { Program, Manifest, Other }

    private static SiblingKind Kind(string path)
    {
        var ext = Path.GetExtension(path);
        if (ext.Equals(ProgramExtension, StringComparison.OrdinalIgnoreCase))
        {
            return SiblingKind.Program;
        }

        return ext.Equals(ManifestExtension, StringComparison.OrdinalIgnoreCase) ? SiblingKind.Manifest : SiblingKind.Other;
    }
}
