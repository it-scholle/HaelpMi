using HaelpMi.Core.UpdateService;
using HaelpMi.Core.Updates;

namespace HaelpMi.Core.UpdateDistribution;

public enum ImportFailure
{
    ManifestInvalid,
    PackageDoesNotMatch,
    AlreadyImportedDifferently,
    Io,
}

public sealed record ImportResult(UpdateManifest? Manifest, ImportFailure? Failure, UpdateAblehnung? Reason = null)
{
    public bool Success => Manifest is not null;
}

/// <summary>
/// Ablage der Update-Pakete eines PCs: auf Admin-PCs die eingelesenen Pakete, die weitergegeben werden, auf allen PCs der
/// halb geladene Abruf. Pakete liegen als Manifest-Datei und Installer-Datei je Version. Alles hier ist für normale Nutzer
/// beschreibbar und wird deshalb vor jeder Verwendung erneut gegen Manifest und Freigabe geprüft; der Dienst prüft zuletzt noch
/// einmal auf seiner eigenen Kopie.
/// </summary>
public sealed class PackageStore(string folder, Anbieterschluesselsatz providerKeys)
{
    private const string ManifestName = "paket.manifest";
    private const string PackageName = "paket.exe";
    private const string PartName = "paket.exe.teil";

    public string FolderFor(string version) => Path.Combine(folder, Checked(version));

    public string PartFile(string version) => Path.Combine(FolderFor(version), PartName);

    public bool Has(string version) =>
        File.Exists(Path.Combine(FolderFor(version), ManifestName)) && File.Exists(Path.Combine(FolderFor(version), PackageName));

    public IReadOnlyList<string> Versions() =>
        Directory.Exists(folder)
            ? [.. Directory.EnumerateDirectories(folder).Select(Path.GetFileName).OfType<string>().Where(UpdateApproval.IsVersion).Where(Has)]
            : [];

    public byte[]? ReadManifest(string version)
    {
        var path = Path.Combine(FolderFor(version), ManifestName);
        return File.Exists(path) ? File.ReadAllBytes(path) : null;
    }

    /// <summary>Öffnet das fertige Paket zum Lesen; der Aufrufer prüft den Hash, bevor er etwas damit tut.</summary>
    public FileStream? OpenPackage(string version)
    {
        var path = Path.Combine(FolderFor(version), PackageName);
        return File.Exists(path) ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read) : null;
    }

    /// <summary>
    /// Prüft Manifest und Installer, ohne etwas abzulegen (Dashboard, Admin-PC): Beides muss zusammenpassen und echt sein, und
    /// dieselbe Version mit anderem Inhalt wird nie angenommen.
    /// </summary>
    public ImportResult Check(string manifestFile, string packageFile)
    {
        try
        {
            return CheckBytes(File.ReadAllBytes(manifestFile), packageFile);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new ImportResult(null, ImportFailure.Io);
        }
    }

    private ImportResult CheckBytes(byte[] manifestBytes, string packageFile)
    {
        var authentic = UpdateManifestPruefer.PruefeEchtheit(manifestBytes, providerKeys);
        if (!authentic.Gueltig)
        {
            return new ImportResult(null, ImportFailure.ManifestInvalid, authentic.Grund);
        }

        var manifest = authentic.Manifest!;
        if (!UpdateApproval.IsVersion(manifest.Version))
        {
            return new ImportResult(null, ImportFailure.ManifestInvalid, UpdateAblehnung.VersionUngueltig);
        }

        using (var package = File.OpenRead(packageFile))
        {
            if (!UpdateManifestPruefer.PruefePaket(manifest, package).Gueltig)
            {
                return new ImportResult(null, ImportFailure.PackageDoesNotMatch, UpdateAblehnung.PaketVeraendert);
            }
        }

        return Has(manifest.Version) && !ReadManifest(manifest.Version)!.AsSpan().SequenceEqual(manifestBytes)
            ? new ImportResult(null, ImportFailure.AlreadyImportedDifferently)
            : new ImportResult(manifest, null);
    }

    /// <summary>Liest Manifest und Installer eines Pakets ein (Dashboard, Admin-PC); geprüft wird wie in <see cref="Check"/>.</summary>
    public ImportResult Import(string manifestFile, string packageFile)
    {
        try
        {
            var manifestBytes = File.ReadAllBytes(manifestFile);
            var checkedPackage = CheckBytes(manifestBytes, packageFile);
            if (!checkedPackage.Success)
            {
                return checkedPackage;
            }

            var target = FolderFor(checkedPackage.Manifest!.Version);
            Directory.CreateDirectory(target);
            Copy(packageFile, Path.Combine(target, PackageName));
            File.WriteAllBytes(Path.Combine(target, ManifestName), manifestBytes);
            return checkedPackage;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new ImportResult(null, ImportFailure.Io);
        }
    }

    /// <summary>Legt ein geprüftes, vollständig geladenes Paket ab (Abruf von einem Admin-PC).</summary>
    public void Commit(string version, byte[] manifestFile)
    {
        var target = FolderFor(version);
        File.WriteAllBytes(Path.Combine(target, ManifestName), manifestFile);
        File.Move(PartFile(version), Path.Combine(target, PackageName), overwrite: true);
    }

    public void DiscardPart(string version)
    {
        try
        {
            File.Delete(PartFile(version));
        }
        catch (IOException)
        {
            // Ein Rest wird beim nächsten Abruf überschrieben.
        }
    }

    private static void Copy(string source, string target)
    {
        var temp = target + ".neu";
        File.Copy(source, temp, overwrite: true);
        File.Move(temp, target, overwrite: true);
    }

    private static string Checked(string version) =>
        UpdateApproval.IsVersion(version) ? version : throw new ArgumentException("Ungültige Version.", nameof(version));
}
