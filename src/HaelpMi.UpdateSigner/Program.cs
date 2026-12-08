// HaelpMi.UpdateSigner - Release-Werkzeug, niemals an Kunden ausliefern. Der normale Weg ist der Install-Creator, der den
// Update-Schlüssel aus Vaultwarden holt und nie auf die Platte schreibt. Dieses Werkzeug ist der Fallback ohne Vaultwarden und
// der Weg für den Reserveschlüssel im Notfall (Schlüssel als Datei, am besten auf einem Rechner ohne Netz).
//
// Der private Schlüssel gehört nie ins Repo, nie ins Log, nie in eine Fehlermeldung. Update-Signatur und Lizenzsignatur sind
// getrennte Schlüssel (docs/entscheidungen/0006-schluessel-trennung-und-aufbewahrung.md).
//
// Verwendung:
//   HaelpMi.UpdateSigner genkey <privateKeyOut.txt> <publicKeyOut.txt>
//   HaelpMi.UpdateSigner sign <HaelpMi-Update-x.y.z.exe> <manifestOut> <ausgangsversion> <produktiv|test> <privateKey.txt> [<weiterer privateKey.txt> ...]
//   HaelpMi.UpdateSigner check <manifest> <paket.exe> <publicKey.txt> [<weiterer publicKey.txt> ...]
// Die Version steht im Dateinamen des Installers (HaelpMi-Update-1.0.1.exe) und wird daraus gelesen. Mehrere Schlüssel schreiben
// mehrere Signaturen: beim Schlüsselwechsel (Brückenversion) der alte und der neue.

using System.Security.Cryptography;
using System.Text.RegularExpressions;
using HaelpMi.Core.Updates;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;
using Org.BouncyCastle.Security;

if (args.Length == 0)
{
    PrintUsage();
    return 1;
}

try
{
    return args[0] switch
    {
        "genkey" => GenKey(args),
        "sign" => Sign(args),
        "check" => Check(args),
        _ => Unknown(),
    };
}
catch (Exception ex) when (ex is IOException or FormatException or ArgumentException or UnauthorizedAccessException)
{
    // Nur der Typ und die Meldung, nie Dateiinhalte.
    Console.Error.WriteLine($"Fehler: {ex.Message}");
    return 1;
}

static int Unknown()
{
    PrintUsage();
    return 1;
}

static int GenKey(string[] args)
{
    if (args.Length != 3)
    {
        Console.Error.WriteLine("Verwendung: genkey <privateKeyOut.txt> <publicKeyOut.txt>");
        return 1;
    }

    var generator = new Ed25519KeyPairGenerator();
    generator.Init(new Ed25519KeyGenerationParameters(new SecureRandom()));
    var keyPair = generator.GenerateKeyPair();

    var privateKey = (Ed25519PrivateKeyParameters)keyPair.Private;
    var publicKey = (Ed25519PublicKeyParameters)keyPair.Public;

    if (File.Exists(args[1]) || File.Exists(args[2]))
    {
        Console.Error.WriteLine("Eine der Zieldateien gibt es schon; sie wird nie überschrieben. Bitte andere Namen wählen oder die Datei bewusst selbst entfernen.");
        return 1;
    }

    // CreateNew: schlägt fehl statt zu überschreiben; die Datei mit dem geheimen Teil bekommt nur der Benutzer.
    var privateOptions = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
    if (!OperatingSystem.IsWindows())
    {
        privateOptions.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
    }
    using (var privateFile = new StreamWriter(args[1], privateOptions))
    {
        privateFile.Write(Convert.ToBase64String(privateKey.GetEncoded()));
    }
    File.WriteAllText(args[2], Convert.ToBase64String(publicKey.GetEncoded()));

    Console.WriteLine("Schlüsselpaar erzeugt.");
    Console.WriteLine($"PRIVAT (niemals ins Repo, niemals loggen): {Path.GetFullPath(args[1])}");
    Console.WriteLine($"OEFFENTLICH (in HaelpMi.Core/Updates/EingebauteAnbieterSchluessel.cs eintragen): {Path.GetFullPath(args[2])}");
    Console.WriteLine($"Kennung: {Convert.ToHexString(UpdateManifestFormat.KennungVon(publicKey.GetEncoded()))}");
    return 0;
}

static int Sign(string[] args)
{
    if (args.Length < 6)
    {
        Console.Error.WriteLine("Verwendung: sign <HaelpMi-Update-x.y.z.exe> <manifestOut> <ausgangsversion> <produktiv|test> <privateKey.txt> [...]");
        return 1;
    }

    var installer = args[1];
    var treffer = Regex.Match(Path.GetFileName(installer), @"^HaelpMi-Update-(\d{1,5}\.\d{1,5}\.\d{1,5})\.exe$");
    if (!treffer.Success)
    {
        Console.Error.WriteLine("Der Installer muss HaelpMi-Update-<HAUPT.NEBEN.FIX>.exe heißen: Die Version wird aus dem Namen gelesen.");
        return 1;
    }
    if (!Regex.IsMatch(args[3], @"^\d{1,5}\.\d{1,5}\.\d{1,5}$"))
    {
        Console.Error.WriteLine("Die kleinste Ausgangsversion muss HAUPT.NEBEN.FIX heißen (z. B. 1.0.0).");
        return 1;
    }
    UpdateKanal kanal;
    if (args[4].Equals("test", StringComparison.OrdinalIgnoreCase))
    {
        kanal = UpdateKanal.Test;
    }
    else if (args[4].Equals("produktiv", StringComparison.OrdinalIgnoreCase))
    {
        kanal = UpdateKanal.Produktiv;
    }
    else
    {
        Console.Error.WriteLine("Der Kanal ist „produktiv“ oder „test“.");
        return 1;
    }

    long groesse;
    byte[] hash;
    using (var datei = File.OpenRead(installer))
    {
        groesse = datei.Length;
        hash = SHA256.HashData(datei);
    }

    var manifest = new UpdateManifest(
        UpdateManifest.ProduktName, treffer.Groups[1].Value, args[3], UpdateArchitektur.X64, kanal, groesse, hash);
    var signierterTeil = UpdateManifestFormat.SignierterTeil(manifest);

    var signaturen = new List<ManifestSignatur>();
    foreach (var pfad in args.Skip(5))
    {
        var privat = new Ed25519PrivateKeyParameters(Convert.FromBase64String(File.ReadAllText(pfad).Trim()), 0);
        var signer = new Ed25519Signer();
        signer.Init(true, privat);
        signer.BlockUpdate(signierterTeil, 0, signierterTeil.Length);
        signaturen.Add(new ManifestSignatur(UpdateManifestFormat.KennungVon(privat.GeneratePublicKey().GetEncoded()), signer.GenerateSignature()));
    }

    File.WriteAllBytes(args[2], UpdateManifestFormat.Schreibe(manifest, signaturen));
    Console.WriteLine($"Manifest geschrieben: {Path.GetFullPath(args[2])}");
    Console.WriteLine($"Version {manifest.Version}, kleinste Ausgangsversion {manifest.KleinsteAusgangsversion}, {kanal}, {groesse} Byte");
    foreach (var s in signaturen)
    {
        Console.WriteLine($"Signiert mit Schlüssel {Convert.ToHexString(s.Schluesselkennung)}");
    }
    return 0;
}

// Prüft Rahmen, Signaturen und Paket gegen die genannten öffentlichen Schlüssel; nicht die Eignung für ein Gerät.
static int Check(string[] args)
{
    if (args.Length < 4)
    {
        Console.Error.WriteLine("Verwendung: check <manifest> <paket.exe> <publicKey.txt> [...]");
        return 1;
    }

    var gelesen = UpdateManifestFormat.Lese(File.ReadAllBytes(args[1]));
    if (gelesen is null)
    {
        Console.Error.WriteLine("Das Manifest ist beschädigt oder hat ein unbekanntes Format.");
        return 1;
    }

    var schluessel = args.Skip(3).Select(p => Convert.FromBase64String(File.ReadAllText(p).Trim())).ToList();
    var gueltig = 0;
    foreach (var signatur in gelesen.Signaturen)
    {
        var passend = schluessel.FirstOrDefault(k => UpdateManifestFormat.KennungVon(k).AsSpan().SequenceEqual(signatur.Schluesselkennung));
        if (passend is null)
        {
            continue;
        }
        var pruefer = new Ed25519Signer();
        pruefer.Init(false, new Ed25519PublicKeyParameters(passend, 0));
        var teil = gelesen.SignierterTeil.ToArray();
        pruefer.BlockUpdate(teil, 0, teil.Length);
        if (pruefer.VerifySignature(signatur.Signatur))
        {
            gueltig++;
            Console.WriteLine($"Signatur von Schlüssel {Convert.ToHexString(signatur.Schluesselkennung)} ist gültig.");
        }
    }
    if (gueltig == 0)
    {
        Console.Error.WriteLine("Keine Signatur stammt von den genannten Schlüsseln.");
        return 1;
    }

    using var paket = File.OpenRead(args[2]);
    if (paket.Length != gelesen.Manifest.Groesse || !CryptographicOperations.FixedTimeEquals(SHA256.HashData(paket), gelesen.Manifest.PaketSha256))
    {
        Console.Error.WriteLine("Größe oder Hash des Pakets passen nicht zum Manifest.");
        return 1;
    }
    Console.WriteLine($"Manifest und Paket stimmen überein (Version {gelesen.Manifest.Version}).");
    return 0;
}

static void PrintUsage()
{
    Console.WriteLine("HaelpMi.UpdateSigner - Release-Werkzeug, niemals an Kunden ausliefern.");
    Console.WriteLine("  genkey <privateKeyOut.txt> <publicKeyOut.txt>");
    Console.WriteLine("  sign <HaelpMi-Update-x.y.z.exe> <manifestOut> <ausgangsversion> <produktiv|test> <privateKey.txt> [<weiterer privateKey.txt> ...]");
    Console.WriteLine("  check <manifest> <paket.exe> <publicKey.txt> [<weiterer publicKey.txt> ...]");
}
