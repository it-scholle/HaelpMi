using System.Globalization;
using System.Resources;

namespace HaelpMi.Core.UpdateArea;

/// <summary>
/// Alle Bildschirmtexte des Bereichs „Updates“ (Wortlaut: <c>docs/wissen/mockup-updates.md</c>). Sie stehen nur in
/// <c>UpdateTexts.resx</c>; Code und Fenster verweisen mit dem Schlüssel darauf und weichen nie vom Wortlaut ab.
/// </summary>
public static class UpdateTexts
{
    /// <summary>Der Platzhalter im Text, den der hinterlegte Kontakt des Installationspartners ersetzt.</summary>
    public const string ContactPlaceholder = "[Kontakt Installationspartner]";

    private static readonly ResourceManager Manager = new("HaelpMi.Core.UpdateArea.UpdateTexts", typeof(UpdateTexts).Assembly);

    public static string Get(string key) =>
        Manager.GetString(key, CultureInfo.InvariantCulture) ?? throw new KeyNotFoundException($"Text „{key}“ fehlt in UpdateTexts.resx.");

    public static string Get(string key, params object?[] args) => string.Format(CultureInfo.InvariantCulture, Get(key), args);

    /// <summary>
    /// Der Satz für Kunden ohne eigene IT. Ohne hinterlegten Kontakt steht der Verweis auf die Installationsunterlagen
    /// (wie in den Fenstern zum Zulassen von PCs).
    /// </summary>
    public static string NoOwnIt(string? contact) =>
        string.IsNullOrWhiteSpace(contact) ? Get("Help.NoContact") : Get("Help.NoIt").Replace(ContactPlaceholder, contact.Trim(), StringComparison.Ordinal);

    /// <summary>Alle Schlüssel; für Tests, die jeden Text auf Wortlaut und Einheitlichkeit prüfen.</summary>
    public static IEnumerable<string> Keys()
    {
        var set = Manager.GetResourceSet(CultureInfo.InvariantCulture, createIfNotExists: true, tryParents: false)!;
        foreach (System.Collections.DictionaryEntry entry in set)
        {
            yield return (string)entry.Key;
        }
    }
}
