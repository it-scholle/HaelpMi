using HaelpMi.Core.Vertrauen;

namespace HaelpMi.Core.UpdateDistribution;

/// <param name="Reached">Admin-PCs, die geantwortet haben.</param>
/// <param name="Adopted">Davon Freigaben, die höher waren und übernommen wurden.</param>
public sealed record ReconcileSummary(int Asked, int Reached, int Adopted, bool Synced);

/// <summary>
/// Gleicht den Freigabestand mit den anderen Admin-PCs ab, bevor dieser PC Aktualität bestätigt. Ein Ersatz-Admin-PC übernimmt so
/// die höchste bekannte Nummer und gibt danach mit einer höheren neu frei. Als abgeglichen gilt der PC, wenn kein anderer Admin-PC
/// bekannt ist oder mindestens einer geantwortet hat. Ist jemand bekannt, aber keiner erreichbar, bleibt er ungeglichen und
/// bestätigt nichts; der nächste Boot-Call eines Admin-PCs stößt den Abgleich erneut an.
/// </summary>
public sealed class ApprovalReconciler(DistributionClient client, ApprovalStore approvals, ReconcileState state, IUpdateAudit audit)
{
    public async Task<ReconcileSummary> ReconcileAsync(IReadOnlyList<PeerEndpoint> otherAdmins, CancellationToken ct)
    {
        var reached = 0;
        var adopted = 0;
        foreach (var peer in otherAdmins)
        {
            var reply = await client.GetApprovalAsync(peer, ct);
            if (reply.Ok)
            {
                reached++;
                var offer = approvals.Offer(reply.Payload);
                if (offer.Outcome == OfferOutcome.Accepted)
                {
                    adopted++;
                }
            }
            else if (reply.Rejection == PeerRejection.NotFound)
            {
                // Ein Admin-PC ohne Freigabe ist ein gültiger Stand; er ist nicht authentifiziert (bekanntes Restrisiko, siehe Plan).
                reached++;
            }
        }

        var synced = otherAdmins.Count == 0 || reached > 0;
        if (synced)
        {
            state.MarkSynced();
        }

        audit.Record("update.approval.reconciled", "-", $"asked={otherAdmins.Count} reached={reached} adopted={adopted}");
        return new ReconcileSummary(otherAdmins.Count, reached, adopted, synced);
    }
}
