using System.Text;
using System.Text.Json;

namespace Probe317;

internal sealed record Zeile(string Id, string Pruefung, string Erwartet, string Ist, bool Ok);

/// <summary>Sammelt Prüfungen und Messwerte; rot nur, wenn das Ergebnis vom erwarteten abweicht.</summary>
internal sealed class Bericht
{
    public List<Zeile> Zeilen { get; init; } = [];
    public List<string> Messwerte { get; init; } = [];
    public static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public void Pruefe(string id, string pruefung, bool erwartet, Antwort ist) =>
        Trage(new(id, pruefung, erwartet ? "gelingt" : "scheitert", (ist.Ok ? "gelingt" : "scheitert") + (ist.Text.Length > 0 ? ": " + ist.Text : ""), ist.Ok == erwartet));

    public void Gleich(string id, string pruefung, string erwartet, string ist) =>
        Trage(new(id, pruefung, erwartet, ist, string.Equals(erwartet, ist, StringComparison.OrdinalIgnoreCase)));

    private void Trage(Zeile z)
    {
        Zeilen.Add(z);
        Console.WriteLine($"[{(z.Ok ? "ok" : "ABWEICHUNG")}] {z.Id} {z.Pruefung} | erwartet: {z.Erwartet} | ist: {z.Ist}");
    }

    public void Messung(string text) { Messwerte.Add(text); Console.WriteLine("[Messung] " + text); }

    /// <summary>Ein Fehler in einem Abschnitt soll die übrigen nicht verhindern, macht den Lauf aber rot.</summary>
    public void Abschnitt(string id, Action tun)
    {
        Console.WriteLine($"== {id}");
        try { tun(); }
        catch (Exception ex) { Trage(new(id, "Abschnitt läuft durch", "ohne Fehler", ex.ToString().ReplaceLineEndings(" "), false)); }
    }

    public string Markdown(string titel)
    {
        var sb = new StringBuilder($"### {titel}\n\n| Nr. | Prüfung | erwartet | Ergebnis | |\n|---|---|---|---|---|\n");
        foreach (var z in Zeilen) sb.Append($"| {z.Id} | {Zelle(z.Pruefung)} | {Zelle(z.Erwartet)} | {Zelle(z.Ist)} | {(z.Ok ? "ok" : "ABWEICHUNG")} |\n");
        sb.Append("\nMesswerte:\n\n");
        foreach (var m in Messwerte) sb.Append("- " + m + "\n");
        return sb.ToString();
        static string Zelle(string s) => (s.Length > 400 ? s[..400] + "…" : s).Replace("|", "\\|").ReplaceLineEndings(" ");
    }
}

internal sealed record Antwort(bool Ok, string Text)
{
    public static Antwort Versuche(Func<string> tun)
    {
        try { return new(true, tun()); }
        catch (Exception ex) { return new(false, $"{ex.GetType().Name} 0x{ex.HResult:X8} {ex.Message.ReplaceLineEndings(" ")}"); }
    }
}

internal static class Statistik
{
    public static string Ms(IEnumerable<double> werte)
    {
        var w = werte.Order().ToArray();
        return FormattableString.Invariant($"Median {w[w.Length / 2]:0.###} ms, 95 % {w[Math.Min(w.Length - 1, (int)(w.Length * 0.95))]:0.###} ms, max {w[^1]:0.###} ms (n={w.Length})");
    }
}
