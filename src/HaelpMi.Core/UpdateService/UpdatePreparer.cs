namespace HaelpMi.Core.UpdateService;

/// <summary>Was der Dienst aus der Prüfung übernimmt, um ein Update vorzubereiten. Kommt nie vom Aufrufer.</summary>
public sealed record UpdateJob(string Version, string FromVersion, string PackageSha256, long PackageBytes);

public sealed class PreparationException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

/// <summary>
/// Schritte 1 und 2 aus „Helfer und Rückweg“, noch im laufenden alten Dienst: freien Platz prüfen, Programmordner und
/// Registry-Eintrag sichern, Journal schreiben, Aufgabe „beim Hochfahren fortsetzen“ anlegen, Helfer aus der Sicherung starten.
/// Der Dienst selbst kann sich nicht ersetzen und überlässt alles Weitere dem Helfer.
/// </summary>
public sealed class UpdatePreparer(UpdateServicePaths paths, IUpdateEnvironment env, UpdateJournalStore journal, ServiceAuditLog audit)
{
    /// <summary>Für Sicherung, Paket und Installer-Protokoll; Plan: großzügig, weil alte PCs langsam sind.</summary>
    public const int SpaceFactor = 3;

    /// <summary>
    /// Beim Start des Dienstes: Ein Journal, das noch auf „vorbereitet“ steht, stammt aus einem Absturz während der Sicherung. Am Programmordner
    /// ist nichts verändert, und ohne diese Bereinigung wäre jedes weitere Update dauerhaft „beschäftigt“.
    /// </summary>
    public void DiscardStalePreparation()
    {
        if (journal.Load() is { Phase: UpdatePhase.Prepared } stale)
        {
            env.RemoveResumeTask();
            journal.Delete();
            audit.Append("UpdateService", "update.prepare.discarded", stale.Version, stale.FromVersion, stale.FromVersion, "Abgebrochen");
        }
    }

    /// <exception cref="PreparationException">Es läuft schon ein Update, der Platz reicht nicht oder die Sicherung scheitert. Der Programmordner ist dann unverändert.</exception>
    public void Prepare(UpdateJob job)
    {
        if (journal.Load() is not null)
        {
            throw new PreparationException("Beschaeftigt", "Es läuft schon ein Update.");
        }

        if (env.FreeBytes(paths.DataFolder) < env.ProgramFolderBytes() * SpaceFactor + job.PackageBytes)
        {
            throw new PreparationException("PlatzReichtNicht", "Auf dem Laufwerk ist nicht genug Platz für Sicherung und Update.");
        }

        var data = new UpdateJournalData
        {
            Phase = UpdatePhase.Prepared,
            Version = job.Version,
            FromVersion = job.FromVersion,
            PackageSha256 = job.PackageSha256,
            AgentSessions = [.. env.SessionsWithAgent()],
        };
        journal.Save(data);

        try
        {
            env.BackupProgramFolder();
            env.BackupRegistry();
            env.CreateResumeTask();
            data.Phase = UpdatePhase.BackedUp;
            journal.Save(data);
            env.StartHelper();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Bis hierher ist am Programmordner nichts verändert; aufräumen genügt.
            env.RemoveResumeTask();
            journal.Delete();
            audit.Append("UpdateService", "update.prepare.failed", job.Version, job.FromVersion, job.FromVersion, ex.GetType().Name);
            throw new PreparationException("VorbereitungFehlgeschlagen", "Die Sicherung ist gescheitert.");
        }

        audit.Append("UpdateService", "update.started", job.Version, job.FromVersion, job.Version, "Vorbereitet");
    }
}
