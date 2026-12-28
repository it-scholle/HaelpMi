namespace HaelpMi.Core.Updates;

/// <summary>
/// Öffentliche Ed25519-Schlüssel des Anbieters für Update-Manifeste (getrennt von der Lizenzsignatur).
/// Update-Schlüssel: geheimer Teil in Vaultwarden. Reserve: geheimer Teil nur offline, getrennt von Vaultwarden.
///
/// Eingetragen am 13.12.2026 (#362). Wer diese Werte ändert, ändert auch die Kennungsliste im Test
/// <c>EingebauteSchluessel_HabenDieErwartetenKennungen</c> und braucht die Freigabe des Repo-Owners (docs/wissen/anbieter-schluessel.md).
/// Der Build mit <c>-p:HaelpMiRelease=true</c> bricht bei <c>IstPlatzhalter = true</c> ab (Ticket #123).
/// </summary>
internal static class EingebauteAnbieterSchluessel
{
    public const bool IstPlatzhalter = false;

    public const string Update = "ZKrxStwnryvVnwR2TTgEgNr6V4ROmIaI71DP95AdeKw=";

    public const string Reserve = "aDy82xvQ/bFr28F7LHsQhlx9E1wvcPEcvMo8BUpkjh8=";
}
