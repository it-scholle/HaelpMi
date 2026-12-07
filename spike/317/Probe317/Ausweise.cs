using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;

namespace Probe317;

/// <summary>X.509-Prüfung gegen genau eine eigene Wurzel mit den Optionen aus dem Plan.</summary>
internal static class Ausweise
{
    private const string RollenOid = "1.3.6.1.4.1.99999.317.1"; // nur für diesen Versuch
    private static readonly DateTimeOffset Von = new(2000, 1, 1, 0, 0, 0, TimeSpan.Zero), Bis = new(2100, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private sealed record Stelle(X509Certificate2 Zertifikat, ECDsa Schluessel);

    private static Stelle Stelle_(string name, Stelle? aussteller, bool ca, int? pfad = null, bool? rolleKritisch = null, DateTimeOffset? von = null, DateTimeOffset? bis = null, string? url = null)
    {
        var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var r = new CertificateRequest("CN=" + name, key, HashAlgorithmName.SHA256);
        r.CertificateExtensions.Add(new X509BasicConstraintsExtension(ca, pfad.HasValue, pfad ?? 0, true));
        r.CertificateExtensions.Add(new X509KeyUsageExtension(ca ? X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign : X509KeyUsageFlags.DigitalSignature, true));
        var ski = new X509SubjectKeyIdentifierExtension(r.PublicKey, false);
        r.CertificateExtensions.Add(ski);
        if (rolleKritisch is { } kritisch) r.CertificateExtensions.Add(new X509Extension(RollenOid, [0x0C, 0x04, (byte)'U', (byte)'s', (byte)'e', (byte)'r'], kritisch));
        if (url is not null)
        {
            r.CertificateExtensions.Add(new X509AuthorityInformationAccessExtension(null, [url + "/aussteller.cer"]));
            r.CertificateExtensions.Add(CertificateRevocationListBuilder.BuildCrlDistributionPointExtension([url + "/sperrliste.crl"]));
        }
        if (aussteller is not null)
            r.CertificateExtensions.Add(X509AuthorityKeyIdentifierExtension.CreateFromSubjectKeyIdentifier(
                aussteller.Zertifikat.Extensions.OfType<X509SubjectKeyIdentifierExtension>().Single()));
        // Überladung mit Signaturgenerator: prüft den Aussteller nicht, sonst ließen sich die Angriffsfälle nicht bauen.
        var zert = r.Create(aussteller?.Zertifikat.SubjectName ?? r.SubjectName, X509SignatureGenerator.CreateForECDsa(aussteller?.Schluessel ?? key),
            von ?? Von, bis ?? Bis, RandomNumberGenerator.GetBytes(12).Prepend((byte)1).ToArray());
        return new(zert, key);
    }

    private static Antwort Pruefe(Stelle blatt, Stelle[] zwischen, Stelle wurzel, bool netzErlaubt = false, bool zeitPruefen = false)
    {
        using var kette = new X509Chain();
        var p = kette.ChainPolicy;
        p.TrustMode = X509ChainTrustMode.CustomRootTrust;
        p.CustomTrustStore.Add(wurzel.Zertifikat);
        foreach (var z in zwischen) p.ExtraStore.Add(z.Zertifikat);
        p.RevocationMode = netzErlaubt ? X509RevocationMode.Online : X509RevocationMode.NoCheck;
        p.DisableCertificateDownloads = !netzErlaubt;
        p.UrlRetrievalTimeout = TimeSpan.FromSeconds(5);
        p.VerificationFlags = zeitPruefen ? X509VerificationFlags.NoFlag : X509VerificationFlags.IgnoreNotTimeValid;
        var ok = kette.Build(blatt.Zertifikat);
        var status = string.Join(", ", kette.ChainStatus.Select(s => s.Status).Distinct());
        if (ok && !kette.ChainElements[^1].Certificate.RawDataMemory.Span.SequenceEqual(wurzel.Zertifikat.RawDataMemory.Span)) return new(false, "andere Wurzel");
        return new(ok, $"{kette.ChainElements.Count} Glieder{(status.Length > 0 ? ", " + status : "")}");
    }

    public static void Alle(Bericht b)
    {
        var w = Stelle_("Spike317 Wurzel", null, true);
        var user = Stelle_("Spike317 Beitritt", w, true, 0, false);
        var geraet = Stelle_("Spike317 Geraet", user, false);
        b.Pruefe("X1", "gültige Kette Wurzel → Zwischenstelle → Gerät, Wurzel in keinem Windows-Speicher", true, Pruefe(geraet, [user], w));

        DateTimeOffset alt = new(2001, 1, 1, 0, 0, 0, TimeSpan.Zero), neu = new(2090, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var abgelaufen = Stelle_("Spike317 Abgelaufen", user, false, bis: alt);
        b.Pruefe("X2", "abgelaufener Geräteausweis mit IgnoreNotTimeValid", true, Pruefe(abgelaufen, [user], w));
        b.Pruefe("X2g", "Gegenprobe: derselbe Ausweis ohne IgnoreNotTimeValid", false, Pruefe(abgelaufen, [user], w, zeitPruefen: true));
        b.Pruefe("X3", "noch nicht gültiger Geräteausweis (PC-Uhr geht nach)", true, Pruefe(Stelle_("Spike317 Zukunft", user, false, von: neu), [user], w));
        var userAlt = Stelle_("Spike317 Beitritt alt", w, true, 0, false, bis: alt);
        b.Pruefe("X4", "abgelaufene Zwischenstelle", true, Pruefe(Stelle_("Spike317 Geraet 4", userAlt, false), [userAlt], w));
        var wAlt = Stelle_("Spike317 Wurzel alt", null, true, bis: alt);
        var zAlt = Stelle_("Spike317 Beitritt 4b", wAlt, true, 0, false);
        b.Pruefe("X4b", "abgelaufene Wurzel", true, Pruefe(Stelle_("Spike317 Geraet 4b", zAlt, false), [zAlt], wAlt));

        var fremd = Stelle_("Spike317 Wurzel", null, true);
        var fremdZ = Stelle_("Spike317 Beitritt", fremd, true, 0, false);
        var fremdG = Stelle_("Spike317 Geraet", fremdZ, false);
        b.Pruefe("X5", "Kette einer fremden Wurzel mit gleichem Namen", false, Pruefe(fremdG, [fremdZ, fremd], w));
        using (var speicher = new X509Store(StoreName.Root, StoreLocation.LocalMachine, OpenFlags.ReadWrite))
        {
            speicher.Add(fremd.Zertifikat);
            try { b.Pruefe("X6", "fremde Wurzel steht als vertrauenswürdig im Windows-Speicher", false, Pruefe(fremdG, [fremdZ], w)); }
            finally { speicher.Remove(fremd.Zertifikat); }
        }

        var zwei = Stelle_("Spike317 Unterstelle", user, true, 0, false);
        b.Pruefe("X7", "Zwischenstelle stellt weitere Zwischenstelle aus (pathLen=0 verletzt)", false, Pruefe(Stelle_("Spike317 Geraet 7", zwei, false), [zwei, user], w));
        b.Pruefe("X8", "Geräteausweis stellt selbst einen Ausweis aus (CA=false)", false, Pruefe(Stelle_("Spike317 Geraet 8", geraet, false), [geraet, user], w));

        var kritisch = Stelle_("Spike317 Beitritt kritisch", w, true, 0, true);
        b.Pruefe("X9", "Rolle als kritische eigene Erweiterung", false, Pruefe(Stelle_("Spike317 Geraet 9", kritisch, false), [kritisch], w));
        b.Pruefe("X9b", "Rolle als nicht kritische Erweiterung (Kette wie X1)", true, Pruefe(geraet, [user], w));
        b.Pruefe("X10", "Gerät direkt von der Wurzel, ohne Zwischenstelle: X509Chain allein lehnt das nicht ab", true, Pruefe(Stelle_("Spike317 Geraet 10", w, false), [], w));
    }

    /// <summary>Läuft in einem eigenen Prozess, damit sich Netzereignisse eindeutig zuordnen lassen.</summary>
    public static string Netz(bool erlaubt)
    {
        using var lauscher = new Lauscher();
        var w = Stelle_("Spike317 Netzwurzel " + lauscher.Url, null, true);
        var z = Stelle_("Spike317 Netzstelle", w, true, 0, false, url: lauscher.Url + "/z");
        var g = Stelle_("Spike317 Netzgeraet", z, false, url: lauscher.Url + "/g");
        var uhr = Stopwatch.StartNew();
        var mit = Pruefe(g, [z], w, erlaubt);
        var ohne = Pruefe(g, [], w, erlaubt);
        var ms = uhr.ElapsedMilliseconds;
        Thread.Sleep(1000);
        return $"{lauscher.Anfragen} Abrufe; mit Zwischenstelle: {mit.Ok}, ohne: {ohne.Ok}; {ms} ms";
    }

    public static string Zeiten()
    {
        var w = Stelle_("Spike317 Wurzel", null, true);
        var z = Stelle_("Spike317 Beitritt", w, true, 0, false);
        var g = Stelle_("Spike317 Geraet", z, false);
        var uhr = Stopwatch.StartNew();
        if (!Pruefe(g, [z], w).Ok) throw new CryptographicException("Kette ungültig");
        var erst = uhr.Elapsed.TotalMilliseconds;
        List<double> werte = [];
        for (var i = 0; i < 300; i++) { uhr.Restart(); Pruefe(g, [z], w); werte.Add(uhr.Elapsed.TotalMilliseconds); }

        var privat = new Ed25519PrivateKeyParameters(new Org.BouncyCastle.Security.SecureRandom());
        var daten = RandomNumberGenerator.GetBytes(2000);
        var s = new Ed25519Signer(); s.Init(true, privat); s.BlockUpdate(daten, 0, daten.Length);
        var sig = s.GenerateSignature();
        List<double> ed = [];
        for (var i = 0; i < 200; i++)
        {
            uhr.Restart();
            var v = new Ed25519Signer(); v.Init(false, privat.GeneratePublicKey()); v.BlockUpdate(daten, 0, daten.Length);
            if (!v.VerifySignature(sig)) throw new CryptographicException("Ed25519 falsch");
            ed.Add(uhr.Elapsed.TotalMilliseconds);
        }
        var paket = new byte[100_000_000];
        uhr.Restart();
        SHA256.HashData(paket);
        return FormattableString.Invariant($"Ausweiskette: erste Prüfung {erst:0.0} ms, danach {Statistik.Ms(werte)}; Ed25519 prüfen (BouncyCastle) erste {ed[0]:0.0} ms, {Statistik.Ms(ed)}; SHA-256 über 100 MB {uhr.ElapsedMilliseconds} ms");
    }

    private sealed class Lauscher : IDisposable
    {
        private readonly TcpListener _l = new(IPAddress.Loopback, 0);
        private int _anfragen;
        public int Anfragen => _anfragen;
        public string Url { get; }

        public Lauscher()
        {
            _l.Start();
            // Zufälliger Pfad, damit kein Cache-Eintrag eines früheren Laufs den Abruf erspart.
            Url = $"http://127.0.0.1:{((IPEndPoint)_l.LocalEndpoint).Port}/{Guid.NewGuid():N}";
            _ = Task.Run(async () =>
            {
                try
                {
                    while (true)
                    {
                        using var c = await _l.AcceptTcpClientAsync();
                        Interlocked.Increment(ref _anfragen);
                        var s = c.GetStream();
                        _ = await s.ReadAsync(new byte[4096]);
                        await s.WriteAsync("HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"u8.ToArray());
                    }
                }
                catch (Exception ex) when (ex is SocketException or IOException or ObjectDisposedException or OperationCanceledException) { }
            });
        }

        public void Dispose() => _l.Stop();
    }
}
