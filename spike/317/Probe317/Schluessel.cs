using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Cryptography;

namespace Probe317;

/// <summary>CNG-Schlüssel im Maschinenbereich, nicht exportierbar, mit eigener Zugriffsliste.</summary>
internal static class Schluessel
{
    private const CngPropertyOptions Dacl = (CngPropertyOptions)4; // DACL_SECURITY_INFORMATION
    private static readonly CngProvider Ksp = CngProvider.MicrosoftSoftwareKeyStorageProvider;

    public static void Erzeuge(string name, string sddl, bool ueberschreiben = false)
    {
        var p = new CngKeyCreationParameters
        {
            Provider = Ksp,
            KeyUsage = CngKeyUsages.Signing,
            ExportPolicy = CngExportPolicies.None,
            KeyCreationOptions = CngKeyCreationOptions.MachineKey | (ueberschreiben ? CngKeyCreationOptions.OverwriteExistingKey : 0),
        };
        if (sddl.Length > 0) p.Parameters.Add(new CngProperty("Security Descr", Binaer(sddl), Dacl));
        using var k = CngKey.Create(CngAlgorithm.ECDsaP256, name, p);
    }

    public static CngKey Oeffne(string name) => CngKey.Open(name, Ksp, CngKeyOpenOptions.MachineKey);
    public static bool Existiert(string name) => CngKey.Exists(name, Ksp, CngKeyOpenOptions.MachineKey);

    public static string Signiere(string name)
    {
        using var k = Oeffne(name);
        using var e = new ECDsaCng(k);
        var daten = RandomNumberGenerator.GetBytes(200);
        if (!e.VerifyData(daten, e.SignData(daten, HashAlgorithmName.SHA256), HashAlgorithmName.SHA256)) throw new CryptographicException("Signatur falsch");
        return "";
    }

    public static string Exportiere(string name)
    {
        using var k = Oeffne(name);
        return $"{k.Export(CngKeyBlobFormat.EccPrivateBlob).Length} Byte exportiert";
    }

    /// <summary>Nur das Recht zum Ändern zählt, deshalb wird die Exportrichtlinie gelockert.</summary>
    public static string Lockere(string name)
    {
        using var k = Oeffne(name);
        k.SetProperty(new CngProperty("Export Policy", BitConverter.GetBytes((int)CngExportPolicies.AllowPlaintextExport), CngPropertyOptions.Persist));
        return "Exportrichtlinie geändert, danach Export: " + Antwort.Versuche(() => Exportiere(name)).Ok;
    }

    public static string AendereRechte(string name, string sddl)
    {
        using var k = Oeffne(name);
        k.SetProperty(new CngProperty("Security Descr", Binaer(sddl), Dacl));
        return "";
    }

    public static string Loesche(string name) { using var k = Oeffne(name); k.Delete(); return ""; }

    public static string Rechte(string name)
    {
        using var k = Oeffne(name);
        return new RawSecurityDescriptor(k.GetProperty("Security Descr", Dacl).GetValue()!, 0).GetSddlForm(AccessControlSections.Access);
    }

    public static string Datei(string name)
    {
        using var k = Oeffne(name);
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Microsoft\Crypto\Keys", k.UniqueName!);
    }

    /// <summary>Zeiten mit dem gespeicherten Schlüssel: Öffnen, Signieren und Prüfen getrennt.</summary>
    public static string Zeiten(string name)
    {
        var daten = RandomNumberGenerator.GetBytes(1000);
        var uhr = Stopwatch.StartNew();
        using var k = Oeffne(name);
        using var e = new ECDsaCng(k);
        e.SignData(daten, HashAlgorithmName.SHA256);
        var erst = uhr.Elapsed.TotalMilliseconds;
        using var oeffentlich = ECDsa.Create(e.ExportParameters(false));
        List<double> s = [], p = [];
        for (var i = 0; i < 1000; i++)
        {
            uhr.Restart();
            var sig = e.SignData(daten, HashAlgorithmName.SHA256);
            s.Add(uhr.Elapsed.TotalMilliseconds);
            uhr.Restart();
            if (!oeffentlich.VerifyData(daten, sig, HashAlgorithmName.SHA256)) throw new CryptographicException("Signatur falsch");
            p.Add(uhr.Elapsed.TotalMilliseconds);
        }
        return FormattableString.Invariant($"P-256 im Maschinenspeicher: Öffnen und erste Signatur {erst:0.0} ms; Signieren {Statistik.Ms(s)}; Prüfen {Statistik.Ms(p)}");
    }

    private static byte[] Binaer(string sddl)
    {
        var sd = new RawSecurityDescriptor(sddl);
        var b = new byte[sd.BinaryLength];
        sd.GetBinaryForm(b, 0);
        return b;
    }
}
