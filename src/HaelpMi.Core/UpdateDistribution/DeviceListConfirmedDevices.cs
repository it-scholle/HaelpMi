namespace HaelpMi.Core.UpdateDistribution;

/// <summary>
/// Die bestätigten PCs als Liste von Geräte-IDs. Der Agent übergibt, was er als bestätigt kennt: Bis das signierte Geräteverzeichnis
/// (AP 4, #321) gemerged ist, sind das alle bekannten, nicht deinstallierten PCs samt diesem; danach nur noch die dort zugelassenen.
/// </summary>
public sealed class DeviceListConfirmedDevices(Func<IReadOnlyCollection<Guid>> confirmed) : IConfirmedDevices
{
    public bool IsConfirmed(Guid deviceId) => confirmed().Contains(deviceId);

    public int Count => confirmed().Count;
}
