using System.Security.Cryptography;
using System.Text.Json;
using HaelpMi.Core.Models;
using HaelpMi.Core.Storage;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.Core.UpdateService;

/// <summary>Kopie der Kundenwurzel im geschützten Ordner des Dienstes (Vertrauensanker).</summary>
public sealed class AnchorStore(UpdateServicePaths paths, Func<string, string?> findFolderWeakness)
{
    /// <summary>
    /// Der Anker des Dienstes. Beim ersten Mal wird er aus <c>deployment.json</c> im Programmordner übernommen, aber nur, wenn
    /// dessen Ordnerrechte stimmen; danach gilt die eigene Kopie, auch wenn die Datei im Programmordner sich ändert.
    /// </summary>
    /// <returns><c>null</c>, wenn es keinen gibt (kein Anker, Rechte falsch, Datei unbrauchbar).</returns>
    public Vertrauensanker? Load()
    {
        try
        {
            if (JsonFileStore.Load<AnchorFile>(paths.AnchorFile) is { } own)
            {
                return Vertrauensanker.Lade(own.CustomerGroup, Convert.FromHexString(own.RootHex));
            }

            if (findFolderWeakness(paths.ProgramFolder) is not null
                || JsonFileStore.Load<DeploymentInfo>(Path.Combine(paths.ProgramFolder, "deployment.json")) is not { KundenwurzelHex: { Length: > 0 } rootHex } deployment)
            {
                return null;
            }

            var anchor = Vertrauensanker.Lade(deployment.CustomerGroupId, Convert.FromHexString(rootHex));
            JsonFileStore.Save(paths.AnchorFile, new AnchorFile { CustomerGroup = deployment.CustomerGroupId, RootHex = rootHex });
            return anchor;
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or FormatException or IOException)
        {
            return null;
        }
    }

    private sealed class AnchorFile
    {
        public Guid CustomerGroup { get; init; }

        public string RootHex { get; init; } = "";
    }
}

/// <summary>
/// Die höchste angenommene Vertrauensliste. Der Dienst liest eine mit der Installation abgelegte Liste im Programmordner und
/// nimmt neue vom Agent an; gespeichert wird nur eine höhere. Die eigene Datei liegt im geschützten Ordner und ist nie älter als
/// die zuletzt angenommene, auch nach einem Rückweg.
/// </summary>
public sealed class TrustListStore(string ownFile, string installedFile, Vertrauensanker? anchor)
{
    private readonly object _lock = new();
    private Vertrauensliste? _current;
    private bool _loaded;

    public Vertrauensliste? Current()
    {
        lock (_lock)
        {
            EnsureLoaded();
            return _current;
        }
    }

    /// <returns><c>null</c>, wenn die Liste gilt (neu angenommen oder schon bekannt).</returns>
    public Ablehnungsgrund? Submit(ReadOnlyMemory<byte> bytes)
    {
        if (anchor is null)
        {
            return Ablehnungsgrund.AusweisUngueltig;
        }

        lock (_lock)
        {
            EnsureLoaded();
            var result = Vertrauensliste.Pruefe(bytes, anchor, _current);
            if (!result.Gueltig)
            {
                return result.Grund;
            }

            if (!ReferenceEquals(result.Wert, _current))
            {
                WriteAtomic(ownFile, bytes.Span);
                _current = result.Wert;
            }

            return null;
        }
    }

    private void EnsureLoaded()
    {
        if (_loaded || anchor is null)
        {
            return;
        }

        foreach (var file in new[] { ownFile, installedFile })
        {
            if (!File.Exists(file))
            {
                continue;
            }

            try
            {
                var result = Vertrauensliste.Pruefe(File.ReadAllBytes(file), anchor, _current);
                if (result.Gueltig)
                {
                    _current = result.Wert;
                }
            }
            catch (IOException)
            {
                // Eine unlesbare Datei zählt nicht; eine andere Quelle oder die nächste Übergabe ersetzt sie.
            }
        }

        _loaded = true;
    }

    private static void WriteAtomic(string path, ReadOnlySpan<byte> bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".neu";
        File.WriteAllBytes(temp, bytes.ToArray());
        File.Move(temp, path, overwrite: true);
    }
}
