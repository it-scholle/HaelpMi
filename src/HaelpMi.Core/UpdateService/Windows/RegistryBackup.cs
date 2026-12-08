using System.Text.Json;
using HaelpMi.Core.Storage;
using Microsoft.Win32;

namespace HaelpMi.Core.UpdateService.Windows;

/// <summary>Sichert und stellt den Deinstallations-Eintrag („Installierte Apps“) wieder her. Der Installer ändert ihn bei jedem Update.</summary>
public sealed class RegistryBackup(string backupFile, string subKey, RegistryHive hive = RegistryHive.LocalMachine)
{
    public const string UninstallRoot = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";

    /// <summary>Wie in <c>HaelpMiKonstanten.iss.inc</c> (MyAppGuid); ein Test hält beides gleich.</summary>
    public const string AppUninstallKey = UninstallRoot + @"\{4B6C0A6E-6D9C-4A2E-8C7E-2E7B7E1A5F3D}_is1";

    public void Save()
    {
        using var key = OpenBase(hive).OpenSubKey(subKey);
        var values = key is null
            ? []
            : key.GetValueNames().Select(name => new Value(name, key.GetValueKind(name), Serialize(key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames), key.GetValueKind(name)))).ToList();
        JsonFileStore.Save(backupFile, new Backup { Existed = key is not null, Values = values });
    }

    public void Restore()
    {
        if (JsonFileStore.Load<Backup>(backupFile) is not { } backup)
        {
            throw new InvalidDataException("Die Sicherung des Registry-Eintrags fehlt.");
        }

        using var root = OpenBase(hive);
        if (!backup.Existed)
        {
            root.DeleteSubKeyTree(subKey, throwOnMissingSubKey: false);
            return;
        }

        using var key = root.CreateSubKey(subKey, writable: true);
        foreach (var name in key.GetValueNames().Except(backup.Values.Select(v => v.Name)))
        {
            key.DeleteValue(name, throwOnMissingValue: false);
        }

        foreach (var value in backup.Values)
        {
            key.SetValue(value.Name, Deserialize(value.Data, value.Kind), value.Kind);
        }
    }

    public static string? ReadDisplayVersion()
    {
        using var key = OpenBase(RegistryHive.LocalMachine).OpenSubKey(AppUninstallKey);
        return key?.GetValue("DisplayVersion") as string;
    }

    private static RegistryKey OpenBase(RegistryHive hive) => RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);

    private static string Serialize(object? value, RegistryValueKind kind) => kind switch
    {
        RegistryValueKind.Binary => Convert.ToBase64String((byte[])value!),
        RegistryValueKind.MultiString => JsonSerializer.Serialize((string[])value!),
        _ => Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? "",
    };

    private static object Deserialize(string data, RegistryValueKind kind) => kind switch
    {
        RegistryValueKind.Binary => Convert.FromBase64String(data),
        RegistryValueKind.MultiString => JsonSerializer.Deserialize<string[]>(data) ?? [],
        RegistryValueKind.DWord => int.Parse(data, System.Globalization.CultureInfo.InvariantCulture),
        RegistryValueKind.QWord => long.Parse(data, System.Globalization.CultureInfo.InvariantCulture),
        _ => data,
    };

    private sealed record Value(string Name, RegistryValueKind Kind, string Data);

    private sealed class Backup
    {
        public bool Existed { get; init; }

        public List<Value> Values { get; init; } = [];
    }
}
