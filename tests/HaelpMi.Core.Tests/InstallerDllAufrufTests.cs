using System.Text.RegularExpressions;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>
/// Prüft die DLL-Importe im [Code] der Installer-Skripte am Quelltext. Seit Inno Setup 7.1.0 übergibt
/// Pascal Script einen Record über 4 Byte in einem 32-Bit-Installer bei stdcall/cdecl als Wert auf dem
/// Stack (Delphi-ABI), vorher als Zeiger. Windows-Funktionen wie StringFromGUID2 erwarten einen Zeiger
/// (REFGUID); ein Wert-Parameter vom Typ TGUID lässt sie dann Teile der GUID als Adresse benutzen und
/// mit einer Zugriffsverletzung in combase.dll abbrechen.
/// </summary>
public class InstallerDllAufrufTests
{
    private static readonly string InstallerOrdner = Path.Combine(FindRepoRoot(), "installer");

    // Records, die die Skripte an DLL-Funktionen übergeben. Größer als 4 Byte, also nur per var/const-Zeiger sicher.
    private static readonly string[] RecordTypen = ["TGUID"];

    private static readonly Regex DllImport = new(
        @"(?:function|procedure)\s+(?<name>\w+)\s*\((?<parameter>[^)]*)\)[^;]*;\s*external\s+'[^']+@[^']+'",
        RegexOptions.IgnoreCase | RegexOptions.Singleline);

    [Fact]
    public void DllImporte_UebergebenRecordsNurPerReferenz()
    {
        var importe = DllImporte().ToList();
        Assert.NotEmpty(importe);

        var fehler = importe
            .SelectMany(i => i.Parameter.Split(';').Select(p => (i.Datei, i.Name, Parameter: p.Trim())))
            .Where(p => IstRecordPerWert(p.Parameter))
            .Select(p => $"{p.Datei}: {p.Name}({p.Parameter})")
            .ToList();

        Assert.True(fehler.Count == 0,
            "DLL-Import übergibt einen Record als Wert; als 'var' deklarieren, damit ein Zeiger übergeben wird:\n" +
            string.Join("\n", fehler));
    }

    private static bool IstRecordPerWert(string parameter)
    {
        var doppelpunkt = parameter.LastIndexOf(':');
        if (doppelpunkt < 0)
        {
            return false;
        }

        var typ = parameter[(doppelpunkt + 1)..].Trim();
        var istPerReferenz = Regex.IsMatch(parameter, @"^\s*(var|out)\s", RegexOptions.IgnoreCase);
        return !istPerReferenz && RecordTypen.Contains(typ, StringComparer.OrdinalIgnoreCase);
    }

    private static IEnumerable<(string Datei, string Name, string Parameter)> DllImporte()
    {
        foreach (var datei in Directory.EnumerateFiles(InstallerOrdner).Where(IstInnoSkript))
        {
            var code = OhneKommentare(File.ReadAllText(datei));
            foreach (Match treffer in DllImport.Matches(code))
            {
                yield return (Path.GetFileName(datei), treffer.Groups["name"].Value, treffer.Groups["parameter"].Value);
            }
        }
    }

    private static string OhneKommentare(string code) =>
        string.Join("\n", code.Split('\n').Select(zeile =>
        {
            var kommentar = zeile.IndexOf("//", StringComparison.Ordinal);
            return kommentar < 0 ? zeile : zeile[..kommentar];
        }));

    private static bool IstInnoSkript(string pfad) =>
        pfad.EndsWith(".iss", StringComparison.OrdinalIgnoreCase) || pfad.EndsWith(".iss.inc", StringComparison.OrdinalIgnoreCase);

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "HaelpMi.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("HaelpMi.sln nicht gefunden - Test muss im Repo-Checkout laufen.");
    }
}
