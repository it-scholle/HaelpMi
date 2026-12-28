using System.IO;

namespace HaelpMi.InstallCreator.Kundendaten;

/// <summary>
/// Argumente für ISCC.exe. Jedes Programm auf dem Rechner kann sie lesen; Schlüssel und Passwort stehen deshalb nur
/// in den Dateien, deren Ordner <c>/DBaudaten</c> nennt.
/// </summary>
internal static class IsccArgumente
{
    public const string UserInstallerName = "HaelpMi-User-Setup";

    public static List<string> User(Kundenkreis kreis, InstallerAuftrag auftrag, Bauordner bau) =>
        [.. Gemeinsam(kreis, auftrag, bau.User, bau.Admin), $"/F{UserInstallerName}"];

    public static List<string> Admin(Kundenkreis kreis, InstallerAuftrag auftrag, Bauordner bau, string ausgabe)
    {
        var argumente = Gemeinsam(kreis, auftrag, bau.Admin, ausgabe);
        // Sonst hießen mehrere Test-Installer derselben Version im Ausgabeordner gleich.
        if (auftrag.IstTest && auftrag.Kundenname.Length > 0)
        {
            argumente.Add($"/FHaelpMi-Setup-Admin-Test-{AlsDateiname(auftrag.Kundenname)}");
        }
        return argumente;
    }

    /// <summary>Der Update-Installer ist kundenneutral: keine Kundengruppe, keine Schlüssel, kein Passwort.</summary>
    public static List<string> Update(string ausgabe) => [$"/O{ausgabe}"];

    private static List<string> Gemeinsam(Kundenkreis kreis, InstallerAuftrag auftrag, string baudaten, string ausgabe) =>
    [
        $"/DCustomerGroupId={kreis.CustomerGroupId}",
        $"/DCustomerNumber={auftrag.Kundennummer}",
        $"/DIsTestInstaller={(auftrag.IstTest ? "true" : "false")}",
        $"/DLicensePublicKeyHex={kreis.PublicKeyHex}",
        $"/DBaudaten={baudaten}",
        $"/O{ausgabe}",
    ];

    private static string AlsDateiname(string text)
    {
        var ungueltig = Path.GetInvalidFileNameChars();
        return string.Concat(text.Select(c => c == ' ' || ungueltig.Contains(c) ? '-' : c));
    }
}
