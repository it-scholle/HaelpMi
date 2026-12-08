using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;

namespace HaelpMi.Core.Vertrauen;

/// <summary>Schlüssel im Windows-Schlüsselspeicher (CNG, Maschinenbereich), nicht exportierbar, mit eigener Zugriffsliste.</summary>
public sealed class WindowsSchluesselverwaltung : ISchluesselverwaltung
{
    private const string RechteEigenschaft = "Security Descr";
    private const CngPropertyOptions NurZugriffsliste = (CngPropertyOptions)4; // DACL_SECURITY_INFORMATION
    private static readonly CngProvider Anbieter = CngProvider.MicrosoftSoftwareKeyStorageProvider;

    /// <remarks>
    /// Windows meldet einen fehlenden Schlüssel und ein fehlendes Recht gleich (0x80090016). Der Aufrufer darf daraus nie
    /// schließen, dass ein neuer Schlüssel nötig ist.
    /// </remarks>
    public ECDsa Oeffne(Schluesselzweck zweck)
    {
        using var schluessel = OeffneCng(zweck);
        return new ECDsaCng(schluessel);
    }

    public void StelleBereit(Schluesselzweck zweck, string? kontoSid)
    {
        var rechte = new CngProperty(RechteEigenschaft, Binaer(Zugriffsliste(zweck, kontoSid)), NurZugriffsliste);
        if (Existiert(zweck))
        {
            using var vorhanden = OeffneCng(zweck);
            if (IstBrauchbar(vorhanden))
            {
                vorhanden.SetProperty(rechte);
                return;
            }

            vorhanden.Delete();
        }

        var angaben = new CngKeyCreationParameters
        {
            Provider = Anbieter,
            KeyUsage = CngKeyUsages.Signing,
            ExportPolicy = CngExportPolicies.None,
            KeyCreationOptions = CngKeyCreationOptions.MachineKey,
        };
        angaben.Parameters.Add(rechte);
        CngKey.Create(CngAlgorithm.ECDsaP256, Name(zweck), angaben).Dispose();
    }

    public void Entferne(Schluesselzweck zweck)
    {
        if (Existiert(zweck))
        {
            using var schluessel = OeffneCng(zweck);
            schluessel.Delete();
        }
    }

    /// <summary>SYSTEM und Administratoren behalten Vollzugriff für Reparatur und Deinstallation; alle anderen dürfen höchstens signieren.</summary>
    internal static string Zugriffsliste(Schluesselzweck zweck, string? kontoSid)
    {
        const string Verwaltung = "D:P(A;;GA;;;SY)(A;;GA;;;BA)";
        return zweck switch
        {
            Schluesselzweck.Geraet => Verwaltung + "(A;;GR;;;IU)",
            // Über SecurityIdentifier, damit nur eine echte SID in die Zugriffsliste gelangt.
            Schluesselzweck.Admin => $"{Verwaltung}(A;;GR;;;{new SecurityIdentifier(kontoSid ?? throw new ArgumentNullException(nameof(kontoSid))).Value})",
            _ => throw new ArgumentOutOfRangeException(nameof(zweck), zweck, "Unbekannter Schlüsselzweck."),
        };
    }

    private static string Name(Schluesselzweck zweck) => zweck switch
    {
        Schluesselzweck.Geraet => "HaelpMi.Geraeteschluessel",
        Schluesselzweck.Admin => "HaelpMi.Adminschluessel",
        _ => throw new ArgumentOutOfRangeException(nameof(zweck), zweck, "Unbekannter Schlüsselzweck."),
    };

    private static bool Existiert(Schluesselzweck zweck) => CngKey.Exists(Name(zweck), Anbieter, CngKeyOpenOptions.MachineKey);

    private static CngKey OeffneCng(Schluesselzweck zweck) => CngKey.Open(Name(zweck), Anbieter, CngKeyOpenOptions.MachineKey);

    private static bool IstBrauchbar(CngKey schluessel) =>
        schluessel.Algorithm == CngAlgorithm.ECDsaP256 && schluessel.ExportPolicy == CngExportPolicies.None;

    private static byte[] Binaer(string sddl)
    {
        var beschreibung = new RawSecurityDescriptor(sddl);
        var bytes = new byte[beschreibung.BinaryLength];
        beschreibung.GetBinaryForm(bytes, 0);
        return bytes;
    }
}
