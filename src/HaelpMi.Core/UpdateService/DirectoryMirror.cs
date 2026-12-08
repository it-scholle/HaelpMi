namespace HaelpMi.Core.UpdateService;

/// <summary>
/// Spiegelt einen Ordner: Danach hat das Ziel genau die Dateien der Quelle. Folgt nie einer Umleitung; ein Reparse-Point in
/// Quelle oder Ziel bricht ab, weil das beim Programmordner nie vorkommen darf und ein Zeichen für einen Angriff ist.
/// </summary>
public static class DirectoryMirror
{
    /// <summary>Alte PCs mit Virenscanner halten Dateien kurz fest; deshalb ein paar Wiederholungen.</summary>
    private const int Attempts = 4;

    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(500);

    /// <exception cref="InvalidOperationException">Umleitung gefunden.</exception>
    public static void Mirror(string source, string target)
    {
        EnsureNoReparsePoint(new DirectoryInfo(source));
        Directory.CreateDirectory(target);
        EnsureNoReparsePoint(new DirectoryInfo(target));

        foreach (var directory in new DirectoryInfo(source).EnumerateDirectories("*", SearchOption.TopDirectoryOnly))
        {
            EnsureNoReparsePoint(directory);
            Mirror(directory.FullName, Path.Combine(target, directory.Name));
        }

        var sourceNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in new DirectoryInfo(source).EnumerateFiles())
        {
            EnsureNoReparsePoint(file);
            sourceNames.Add(file.Name);
            Retry(() => file.CopyTo(Path.Combine(target, file.Name), overwrite: true));
        }

        var sourceDirectories = new HashSet<string>(
            new DirectoryInfo(source).EnumerateDirectories().Select(d => d.Name), StringComparer.OrdinalIgnoreCase);
        foreach (var extra in new DirectoryInfo(target).EnumerateFileSystemInfos())
        {
            EnsureNoReparsePoint(extra);
            if (extra is DirectoryInfo directory && !sourceDirectories.Contains(directory.Name))
            {
                Retry(() => directory.Delete(recursive: true));
            }
            else if (extra is FileInfo file && !sourceNames.Contains(file.Name))
            {
                Retry(file.Delete);
            }
        }
    }

    public static long Size(string folder) =>
        new DirectoryInfo(folder).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length);

    private static void EnsureNoReparsePoint(FileSystemInfo entry)
    {
        if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            throw new InvalidOperationException($"Umleitung im Ordner: {entry.FullName}");
        }
    }

    private static void Retry(Action action)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                action();
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && attempt < Attempts)
            {
                Thread.Sleep(RetryDelay);
            }
        }
    }
}
