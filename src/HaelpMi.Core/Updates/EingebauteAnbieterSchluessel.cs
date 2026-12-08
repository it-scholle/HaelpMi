namespace HaelpMi.Core.Updates;

/// <summary>
/// Öffentliche Ed25519-Schlüssel des Anbieters für Update-Manifeste (getrennt von der Lizenzsignatur).
/// Update-Schlüssel: geheimer Teil in Vaultwarden. Reserve: geheimer Teil nur offline, getrennt von Vaultwarden.
///
/// Stand Platzhalter: Die geheimen Teile dieser beiden Schlüssel wurden nach dem Erzeugen verworfen, damit mit ihnen nie
/// etwas signiert werden kann. Vor dem ersten echten Release erzeugt der Repo-Owner beide Paare, trägt hier die
/// öffentlichen Teile ein und setzt <see cref="IstPlatzhalter"/> auf false. Der Build mit
/// <c>-p:HaelpMiRelease=true</c> bricht bei <c>IstPlatzhalter = true</c> ab (Ticket #123; Ablauf: docs/wissen/anbieter-schluessel.md).
/// </summary>
internal static class EingebauteAnbieterSchluessel
{
    public const bool IstPlatzhalter = true;

    public const string Update = "Eo0g8n1C4kQY1K0d4FCn3oQR1+0VOLLsoyhIhs9xdnY=";

    public const string Reserve = "xkirybVtkiaAbfjWr19AMDz0m69I2oxF+u76pY6MidI=";
}
