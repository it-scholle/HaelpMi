using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using HaelpMi.Core.Models;

namespace HaelpMi.Core.Vertrauen;

/// <summary>
/// Prüft die Kette Kundenwurzel, Zwischenstelle, Gerät: genau drei Glieder, ohne Netzabruf, ohne Uhr und nur gegen
/// die eine übergebene Wurzel. Sperren prüft <see cref="Vertrauensliste"/>.
/// </summary>
internal static class AusweisPruefer
{
    /// <returns><c>null</c>, wenn der Ausweis nicht gilt.</returns>
    public static GepruefterAusweis? Pruefe(Ausweis ausweis, Vertrauensanker anker)
    {
        if (ausweis.Geraet.Length > Ausweis.MaxZertifikat || ausweis.Zwischenstelle.Length > Ausweis.MaxZertifikat)
        {
            return null;
        }

        try
        {
            // Signaturen zuerst: Bytes ohne gültige Unterschrift erreichen die Zertifikatsfunktionen des Systems gar nicht.
            if (!Zertifikate.IstSigniertVon(ausweis.Zwischenstelle, anker.Schluessel))
            {
                return null;
            }

            using var zwischenstelle = Zertifikate.Lade(ausweis.Zwischenstelle);
            var ausstellerschluessel = Zertifikate.Schluessel(zwischenstelle);
            if (!Zertifikate.IstSigniertVon(ausweis.Geraet, ausstellerschluessel))
            {
                return null;
            }

            using var geraet = Zertifikate.Lade(ausweis.Geraet);
            using var wurzel = Zertifikate.Lade(anker.Wurzel);

            if (!Zertifikate.IstStelle(zwischenstelle, out var pfadlaenge) || pfadlaenge != 0
                || !Zertifikate.IstGeraet(geraet)
                || LeseRolle(zwischenstelle) is not { } rolle
                || AusweisFormat.LeseGeraeteId(geraet.SubjectName) is not { } geraeteId)
            {
                return null;
            }

            var schluessel = Zertifikate.Schluessel(geraet);
            return KetteGilt(geraet, zwischenstelle, wurzel)
                ? new GepruefterAusweis(anker, geraeteId, rolle, schluessel, ausstellerschluessel.Fingerabdruck)
                : null;
        }
        catch (Exception ex) when (ex is CryptographicException or ArgumentException)
        {
            // Erwartbar bei fremden Eingaben: kein Zertifikat, anderes Schlüsselverfahren, kaputte Erweiterung.
            // ArgumentException wirft .NET unter Windows bei einer Erweiterung mit unlesbarer OID.
            return null;
        }
    }

    private static Role? LeseRolle(X509Certificate2 zwischenstelle)
    {
        var werte = zwischenstelle.Extensions.Where(e => e.Oid?.Value == AusweisFormat.RollenOid).ToList();
        if (werte.Count != 1)
        {
            return null;
        }

        foreach (var rolle in Enum.GetValues<Role>())
        {
            if (werte[0].RawData.AsSpan().SequenceEqual(AusweisFormat.RollenWert(rolle)))
            {
                return rolle;
            }
        }

        return null;
    }

    private static bool KetteGilt(X509Certificate2 geraet, X509Certificate2 zwischenstelle, X509Certificate2 wurzel)
    {
        using var kette = new X509Chain();
        var regeln = kette.ChainPolicy;
        regeln.TrustMode = X509ChainTrustMode.CustomRootTrust;
        regeln.CustomTrustStore.Add(wurzel);
        regeln.ExtraStore.Add(zwischenstelle);
        regeln.RevocationMode = X509RevocationMode.NoCheck;
        regeln.DisableCertificateDownloads = true;
        regeln.VerificationFlags = X509VerificationFlags.IgnoreNotTimeValid;

        var gilt = kette.Build(geraet);
        try
        {
            // Windows darf beim Kettenbau auch eigene Speicher heranziehen; es zählen nur die übergebenen Zertifikate.
            return gilt
                && kette.ChainElements.Count == 3
                && IstGleich(kette.ChainElements[0], geraet)
                && IstGleich(kette.ChainElements[1], zwischenstelle)
                && IstGleich(kette.ChainElements[2], wurzel);
        }
        finally
        {
            foreach (var glied in kette.ChainElements)
            {
                glied.Certificate.Dispose();
            }
        }
    }

    private static bool IstGleich(X509ChainElement glied, X509Certificate2 erwartet) =>
        glied.Certificate.RawDataMemory.Span.SequenceEqual(erwartet.RawDataMemory.Span);
}
