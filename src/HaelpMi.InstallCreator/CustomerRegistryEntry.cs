using System;

namespace HaelpMi.InstallCreator;

/// <summary>
/// Ein Kunde mit seinem Kundenkreis. Gebaute Installer stehen in <see cref="Kundendaten.InstallerBuild"/>,
/// das Ablaufdatum in <see cref="LicenseRegistryEntry"/>. <see cref="Kontakt"/> ist reserviert und noch ungenutzt.
/// </summary>
internal sealed record CustomerRegistryEntry(
    int Kundennummer,
    Guid CustomerGroupId,
    string Kundenname,
    DateTime ErstelltAm,
    string? Kontakt);
