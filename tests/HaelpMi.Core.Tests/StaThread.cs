namespace HaelpMi.Core.Tests;

/// <summary>WPF-Elemente verlangen ein STA-Apartment; xUnit-Testthreads laufen standardmäßig MTA. Eigener Runner statt einer Zusatzbibliothek.</summary>
internal static class StaThread
{
    public static void Run(Action aktion)
    {
        Exception? fehler = null;
        var thread = new Thread(() =>
        {
            try
            {
                aktion();
            }
            catch (Exception ex)
            {
                fehler = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (fehler is not null)
        {
            throw new InvalidOperationException("Der Test im STA-Thread ist fehlgeschlagen: " + fehler.Message, fehler);
        }
    }
}
