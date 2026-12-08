using System.Security.AccessControl;
using System.Security.Principal;

namespace HaelpMi.Core.Vertrauen;

/// <summary>Prüft, dass normale Nutzer im Programmordner nichts ändern können. Sonst wären Kundenwurzel und Programme austauschbar.</summary>
public static class Ordnerrechte
{
    private const int GenericAll = 0x10000000;
    private const int GenericWrite = 0x40000000;
    private const int Aendern = (int)(FileSystemRights.WriteData | FileSystemRights.AppendData | FileSystemRights.Delete
        | FileSystemRights.DeleteSubdirectoriesAndFiles | FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership)
        | GenericAll | GenericWrite;

    private static readonly HashSet<string> Vertraut =
    [
        "S-1-5-18", // SYSTEM
        "S-1-5-32-544", // Administratoren
        "S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464", // TrustedInstaller
    ];

    /// <returns>Erster unsicherer Pfad mit Grund, <c>null</c>, wenn alles stimmt.</returns>
    public static string? FindeSchwachstelle(string ordner)
    {
        var offen = new Stack<DirectoryInfo>([new DirectoryInfo(ordner)]);
        while (offen.TryPop(out var verzeichnis))
        {
            // Vor dem Auflisten, damit eine Umleitung nie verfolgt wird.
            if (Pruefe(verzeichnis, verzeichnis.GetAccessControl) is { } fund)
            {
                return fund;
            }

            foreach (var eintrag in verzeichnis.EnumerateFileSystemInfos())
            {
                if (eintrag is DirectoryInfo unterordner)
                {
                    offen.Push(unterordner);
                }
                else if (Pruefe(eintrag, ((FileInfo)eintrag).GetAccessControl) is { } dateifund)
                {
                    return dateifund;
                }
            }
        }

        return null;
    }

    internal static string? FindeSchwachstelle(FileSystemSecurity rechte, SecurityIdentifier? installierer)
    {
        var besitzer = rechte.GetOwner(typeof(SecurityIdentifier))?.Value;
        // Je nach Richtlinie gehört neuen Dateien der installierende Administrator statt der Gruppe Administratoren.
        if (besitzer is null || (!Vertraut.Contains(besitzer) && besitzer != installierer?.Value))
        {
            return $"Besitzer ist {besitzer ?? "unbekannt"}";
        }

        foreach (FileSystemAccessRule regel in rechte.GetAccessRules(true, true, typeof(SecurityIdentifier)))
        {
            var konto = regel.IdentityReference.Value;
            // ERSTELLER-BESITZER wirkt nur vererbt auf Dateien, die ohnehin nur Administratoren anlegen dürfen.
            var nurVererbt = konto == "S-1-3-0" && regel.PropagationFlags.HasFlag(PropagationFlags.InheritOnly);
            if (regel.AccessControlType == AccessControlType.Allow && !nurVererbt && !Vertraut.Contains(konto)
                && ((int)regel.FileSystemRights & Aendern) != 0)
            {
                return $"{konto} darf ändern";
            }
        }

        return null;
    }

    private static string? Pruefe(FileSystemInfo eintrag, Func<FileSystemSecurity> rechte)
    {
        if (eintrag.Attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            return $"{eintrag.FullName}: Umleitung";
        }

        using var ich = WindowsIdentity.GetCurrent();
        return FindeSchwachstelle(rechte(), ich.User) is { } grund ? $"{eintrag.FullName}: {grund}" : null;
    }
}
