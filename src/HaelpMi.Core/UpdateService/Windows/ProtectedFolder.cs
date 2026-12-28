using System.Security.AccessControl;
using System.Security.Principal;

namespace HaelpMi.Core.UpdateService.Windows;

/// <summary>Legt den Ordner des Dienstes so an, dass nur SYSTEM und Administratoren ihn ändern oder auch nur lesen können.</summary>
public static class ProtectedFolder
{
    public static void EnsureCreated(string path)
    {
        var security = new DirectorySecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        foreach (var sid in new[] { WellKnownSidType.LocalSystemSid, WellKnownSidType.BuiltinAdministratorsSid })
        {
            security.AddAccessRule(new FileSystemAccessRule(
                new SecurityIdentifier(sid, null), FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        }

        if (!Directory.Exists(path))
        {
            new DirectoryInfo(path).Create(security);
            return;
        }

        new DirectoryInfo(path).SetAccessControl(security);
    }
}
