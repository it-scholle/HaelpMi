using HaelpMi.Core.Models;
using HaelpMi.Core.Vertrauen;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>
/// Fest eingecheckte, einmalig mit Wegwerfschlüsseln erzeugte Daten (nur öffentliche Teile). Schlägt hier etwas fehl,
/// könnte die neue Version Ausweise, Sperren und Konfigurationen ausgelieferter Geräte nicht mehr lesen: Dann den Code
/// berichtigen, nicht die Daten neu erzeugen.
/// </summary>
public class VertrauenFormatTests
{
    private const string Wurzel =
        "MIIBSDCB8KADAgECAg1AqKmC2lUDoawU5tPTMAoGCCqGSM49BAMCMBUxEzARBgNVBAMTClRlc3R3dXJ6ZWwwIBcNMDAwMTAxMDAwMDAwWhgPMjEwMDAxMDEw" +
        "MDAwMDBaMBUxEzARBgNVBAMTClRlc3R3dXJ6ZWwwWTATBgcqhkjOPQIBBggqhkjOPQMBBwNCAATpgk4EEX/D+hvRiNWCukCXiUJVVJCbTgY6VP1srfc2rDRr" +
        "wbprYJWi4+PLM/eTIowNwxs94rLRpc0tYuXT0d2+oyMwITAPBgNVHRMBAf8EBTADAQH/MA4GA1UdDwEB/wQEAwICBDAKBggqhkjOPQQDAgNHADBEAiBvbOeK" +
        "9bBp8ZhTuEkUhPWIl5BofC0FsEvHtl328sxPWgIgRnpbUMjlpEeIRTOKAgyNc8QvC9wzRF43dtwb7x1xuew=";

    private const string Liste =
        "AAAAEEhhZWxwTWkuVW1zY2hsYWcAAAACAAUAAAACAAEAAAAQABEiM0RVZneImaq7zN3u/wAAAO97Im51bW1lciI6NywiZXBvY2hlIjozLCJnZXNwZXJydGVB" +
        "dXN3ZWlzZSI6WyJlYjM5NDZiMmFmOGViYjg4NGJiYTk1ZDQ5OGIzMjE4ODRkYjA5OGE4NTE1MTQwMDFlYjRiYzQwZTZkNGIzODc3Il0sImdlc3BlcnJ0ZUJl" +
        "aXRyaXR0c3NjaGx1ZXNzZWwiOlsiZjI2NzViNzNjZmRhNjQ1YTIxMjUxNjQ3YzdiZThlYmNhM2JlOWI4YmI4M2IwYjJkZjg5ZTlmYmI2Y2Q4ZjdhOCJdLCJn" +
        "dWVsdGlnZUFkbWluQXVzd2Vpc2UiOltdfQAAAAAAAAAAAAAAQCuNOjGTcekR19wSFmEgtO0kblWeUI7XaWN8znTNj0dd04xO9hbq09Up/fAhyDwmZE9mgH10" +
        "6uiY8c1Bpj7GdhI=";

    private const string LeereListe =
        "AAAAEEhhZWxwTWkuVW1zY2hsYWcAAAACAAUAAAACAAEAAAAQABEiM0RVZneImaq7zN3u/wAAAGt7Im51bW1lciI6MSwiZXBvY2hlIjoxLCJnZXNwZXJydGVB" +
        "dXN3ZWlzZSI6W10sImdlc3BlcnJ0ZUJlaXRyaXR0c3NjaGx1ZXNzZWwiOltdLCJndWVsdGlnZUFkbWluQXVzd2Vpc2UiOltdfQAAAAAAAAAAAAAAQG3vV7Od" +
        "a2i6RvV7a7OxerfL5S99WpH95cfWuPrp3H3Rzq+D9k7oROMf2FxeBK3gkILaY65swZIRk5XbyMOQoU0=";

    private const string Konfiguration =
        "AAAAEEhhZWxwTWkuVW1zY2hsYWcAAAACAAEAAAACAAEAAAAQABEiM0RVZneImaq7zN3u/wAAAAJ7fQAAAZIwggGOMIIBM6ADAgECAhBhkfQ5tvQbeEvuqO+T" +
        "DST7MAoGCCqGSM49BAMCMD4xPDA6BgNVBAMTM0JlaXRyaXR0IEFkbWluIDkyNWMxOWE1LWJhNDYtNGU5Yi04ZjY5LWZkNGRiZjk5OWEyMzAgFw0wMDAxMDEw" +
        "MDAwMDBaGA8yMTAwMDEwMTAwMDAwMFowLzEtMCsGA1UEAxMkMTExMTExMTEtMjIyMi0zMzMzLTQ0NDQtNTU1NTU1NTU1NTU1MFkwEwYHKoZIzj0CAQYIKoZI" +
        "zj0DAQcDQgAEi+bhHSU0opBDTo0oSul4YX8Fi8fZwJLzz73k+gIv1arsnyjOB+jhvf7zGYxGzXvo65XgYvFcpPdEE/V7yDRVwKMgMB4wDAYDVR0TAQH/BAIw" +
        "ADAOBgNVHQ8BAf8EBAMCB4AwCgYIKoZIzj0EAwIDSQAwRgIhAIq6U6+K3jJp8kh4cS/BV2iQZXTJAP9qmFztSYEnpszPAiEAtxdR7wm3ZHYI938eVvCww9gx" +
        "JXdh30P/Qz8HRagxUlAAAAGrMIIBpzCCAUygAwIBAgINQIWHWAHUpN2At13CkDAKBggqhkjOPQQDAjAVMRMwEQYDVQQDEwpUZXN0d3VyemVsMCAXDTAwMDEw" +
        "MTAwMDAwMFoYDzIxMDAwMTAxMDAwMDAwWjA+MTwwOgYDVQQDEzNCZWl0cml0dCBBZG1pbiA5MjVjMTlhNS1iYTQ2LTRlOWItOGY2OS1mZDRkYmY5OTlhMjMw" +
        "WTATBgcqhkjOPQIBBggqhkjOPQMBBwNCAARYQPdbVrtMqIFUH6M7O5L+AkfdRyt3BfFi/pSmLqmrGdDZZlXZU6e8ZtIEr7S/DsTvNcCVFzGXHRTAvKAw86xf" +
        "o1YwVDASBgNVHRMBAf8ECDAGAQH/AgEAMA4GA1UdDwEB/wQEAwICBDAuBiMqhkiG9xQBvkCTeoPGcoLwbYHRc4GELYKCVIOc5w+G/p8mAQQHDAVBZG1pbjAK" +
        "BggqhkjOPQQDAgNJADBGAiEAuIObOXcKRnYCmX+dbIsGx+84xlcouOx0lDEOtnFQdbkCIQC2xDYUF5LVI8+51bQ76qEYnwHsCfsl0T8Uec5fR1XLXAAAAEDO" +
        "N+2odA2Z3n1jrqx7WI0SoWPpxDNYlXyjXJcPG7opUbeaFQTBsv3IPVDVojhumR/dG5nVV1TiIk5iOh0dJMnK";

    private const string Freigabe =
        "AAAAEEhhZWxwTWkuVW1zY2hsYWcAAAACAAIAAAACAAEAAAAQABEiM0RVZneImaq7zN3u/wAAAAJ7fQAAAZIwggGOMIIBM6ADAgECAhBhkfQ5tvQbeEvuqO+T" +
        "DST7MAoGCCqGSM49BAMCMD4xPDA6BgNVBAMTM0JlaXRyaXR0IEFkbWluIDkyNWMxOWE1LWJhNDYtNGU5Yi04ZjY5LWZkNGRiZjk5OWEyMzAgFw0wMDAxMDEw" +
        "MDAwMDBaGA8yMTAwMDEwMTAwMDAwMFowLzEtMCsGA1UEAxMkMTExMTExMTEtMjIyMi0zMzMzLTQ0NDQtNTU1NTU1NTU1NTU1MFkwEwYHKoZIzj0CAQYIKoZI" +
        "zj0DAQcDQgAEi+bhHSU0opBDTo0oSul4YX8Fi8fZwJLzz73k+gIv1arsnyjOB+jhvf7zGYxGzXvo65XgYvFcpPdEE/V7yDRVwKMgMB4wDAYDVR0TAQH/BAIw" +
        "ADAOBgNVHQ8BAf8EBAMCB4AwCgYIKoZIzj0EAwIDSQAwRgIhAIq6U6+K3jJp8kh4cS/BV2iQZXTJAP9qmFztSYEnpszPAiEAtxdR7wm3ZHYI938eVvCww9gx" +
        "JXdh30P/Qz8HRagxUlAAAAGrMIIBpzCCAUygAwIBAgINQIWHWAHUpN2At13CkDAKBggqhkjOPQQDAjAVMRMwEQYDVQQDEwpUZXN0d3VyemVsMCAXDTAwMDEw" +
        "MTAwMDAwMFoYDzIxMDAwMTAxMDAwMDAwWjA+MTwwOgYDVQQDEzNCZWl0cml0dCBBZG1pbiA5MjVjMTlhNS1iYTQ2LTRlOWItOGY2OS1mZDRkYmY5OTlhMjMw" +
        "WTATBgcqhkjOPQIBBggqhkjOPQMBBwNCAARYQPdbVrtMqIFUH6M7O5L+AkfdRyt3BfFi/pSmLqmrGdDZZlXZU6e8ZtIEr7S/DsTvNcCVFzGXHRTAvKAw86xf" +
        "o1YwVDASBgNVHRMBAf8ECDAGAQH/AgEAMA4GA1UdDwEB/wQEAwICBDAuBiMqhkiG9xQBvkCTeoPGcoLwbYHRc4GELYKCVIOc5w+G/p8mAQQHDAVBZG1pbjAK" +
        "BggqhkjOPQQDAgNJADBGAiEAuIObOXcKRnYCmX+dbIsGx+84xlcouOx0lDEOtnFQdbkCIQC2xDYUF5LVI8+51bQ76qEYnwHsCfsl0T8Uec5fR1XLXAAAAECU" +
        "VOUy9U0yQOkLRmTdy8NbqMFbbrvz/kaGaQJHLVaBh1jqaux2194DPO//SivOwRqt8Zy1D+BHOrMCf9oIEtAl";

    private const string Aktualitaetsantwort =
        "AAAAEEhhZWxwTWkuVW1zY2hsYWcAAAACAAMAAAACAAEAAAAQABEiM0RVZneImaq7zN3u/wAAAAJ7fQAAAY8wggGLMIIBMqADAgECAhBVi4eguqHNhD5ULcwL" +
        "35K/MAoGCCqGSM49BAMCMD0xOzA5BgNVBAMTMkJlaXRyaXR0IFVzZXIgYmE2ODYwYzgtNGRlNC00YzZlLTkzYmItMmQ3YWVhMGQ5ZWMxMCAXDTAwMDEwMTAw" +
        "MDAwMFoYDzIxMDAwMTAxMDAwMDAwWjAvMS0wKwYDVQQDEyQ2NjY2NjY2Ni03Nzc3LTg4ODgtOTk5OS1hYWFhYWFhYWFhYWEwWTATBgcqhkjOPQIBBggqhkjO" +
        "PQMBBwNCAAT2YTqsWfeiEf0/z5/itf9LCqDCeemaP58dTaUxZmm7KaaI4KWZxZX/uWMrB5IxHELuo04i82T0cYA5n62ui9kmoyAwHjAMBgNVHRMBAf8EAjAA" +
        "MA4GA1UdDwEB/wQEAwIHgDAKBggqhkjOPQQDAgNHADBEAiAB7RxQGUNo7YHO60FFRdUjPX0hH8rHvbSgBpfWmkmJSgIgBFXfe5ZI08u/ZzvpxAuUGb94CO2S" +
        "9En4Aa/Kczvej5QAAAGoMIIBpDCCAUqgAwIBAgINQDLizOhItZmC/L8W4jAKBggqhkjOPQQDAjAVMRMwEQYDVQQDEwpUZXN0d3VyemVsMCAXDTAwMDEwMTAw" +
        "MDAwMFoYDzIxMDAwMTAxMDAwMDAwWjA9MTswOQYDVQQDEzJCZWl0cml0dCBVc2VyIGJhNjg2MGM4LTRkZTQtNGM2ZS05M2JiLTJkN2FlYTBkOWVjMTBZMBMG" +
        "ByqGSM49AgEGCCqGSM49AwEHA0IABM1hDpnVnztze0jN0XhmEV37NBdSpwkBWB/eD1aiIPzbcytl7i5ML3qgDIC0+p5sjshDlo5KdccfScGFHzC09RGjVTBT" +
        "MBIGA1UdEwEB/wQIMAYBAf8CAQAwDgYDVR0PAQH/BAQDAgIEMC0GIyqGSIb3FAG+QJN6g8ZygvBtgdFzgYQtgoJUg5znD4b+nyYBBAYMBFVzZXIwCgYIKoZI" +
        "zj0EAwIDSAAwRQIhAJhQ5nbC4Do4r3Ybg/XeUmw7gOJRfdNv8aWkF6cYT+xHAiBEv04ytpty34ztrIAizJeJd+dPmHkyfmeFtaMpuHfHHgAAAEAsjqXI2qqj" +
        "FOxEoEXG9lfT5Gm3AodSZFWIAii2Qzbk07QCHl65SdYirXEKHmUgxjmplKUBIFuNSL+lx237wn95";

    private const string Updatemeldung =
        "AAAAEEhhZWxwTWkuVW1zY2hsYWcAAAACAAQAAAACAAEAAAAQABEiM0RVZneImaq7zN3u/wAAAAJ7fQAAAY8wggGLMIIBMqADAgECAhBVi4eguqHNhD5ULcwL" +
        "35K/MAoGCCqGSM49BAMCMD0xOzA5BgNVBAMTMkJlaXRyaXR0IFVzZXIgYmE2ODYwYzgtNGRlNC00YzZlLTkzYmItMmQ3YWVhMGQ5ZWMxMCAXDTAwMDEwMTAw" +
        "MDAwMFoYDzIxMDAwMTAxMDAwMDAwWjAvMS0wKwYDVQQDEyQ2NjY2NjY2Ni03Nzc3LTg4ODgtOTk5OS1hYWFhYWFhYWFhYWEwWTATBgcqhkjOPQIBBggqhkjO" +
        "PQMBBwNCAAT2YTqsWfeiEf0/z5/itf9LCqDCeemaP58dTaUxZmm7KaaI4KWZxZX/uWMrB5IxHELuo04i82T0cYA5n62ui9kmoyAwHjAMBgNVHRMBAf8EAjAA" +
        "MA4GA1UdDwEB/wQEAwIHgDAKBggqhkjOPQQDAgNHADBEAiAB7RxQGUNo7YHO60FFRdUjPX0hH8rHvbSgBpfWmkmJSgIgBFXfe5ZI08u/ZzvpxAuUGb94CO2S" +
        "9En4Aa/Kczvej5QAAAGoMIIBpDCCAUqgAwIBAgINQDLizOhItZmC/L8W4jAKBggqhkjOPQQDAjAVMRMwEQYDVQQDEwpUZXN0d3VyemVsMCAXDTAwMDEwMTAw" +
        "MDAwMFoYDzIxMDAwMTAxMDAwMDAwWjA9MTswOQYDVQQDEzJCZWl0cml0dCBVc2VyIGJhNjg2MGM4LTRkZTQtNGM2ZS05M2JiLTJkN2FlYTBkOWVjMTBZMBMG" +
        "ByqGSM49AgEGCCqGSM49AwEHA0IABM1hDpnVnztze0jN0XhmEV37NBdSpwkBWB/eD1aiIPzbcytl7i5ML3qgDIC0+p5sjshDlo5KdccfScGFHzC09RGjVTBT" +
        "MBIGA1UdEwEB/wQIMAYBAf8CAQAwDgYDVR0PAQH/BAQDAgIEMC0GIyqGSIb3FAG+QJN6g8ZygvBtgdFzgYQtgoJUg5znD4b+nyYBBAYMBFVzZXIwCgYIKoZI" +
        "zj0EAwIDSAAwRQIhAJhQ5nbC4Do4r3Ybg/XeUmw7gOJRfdNv8aWkF6cYT+xHAiBEv04ytpty34ztrIAizJeJd+dPmHkyfmeFtaMpuHfHHgAAAEASj6Ho3olE" +
        "QUuhUhZVjAR/+PlCyLiYch/IpAuV0AKmSFHnTlYWtfONc5aLnMfH8KGdNeDHAUnpAeYFmDXQNZB+";

    private static readonly Vertrauensanker Anker = Vertrauensanker.Lade(
        Guid.ParseExact("00112233-4455-6677-8899-aabbccddeeff", "D"), Convert.FromBase64String(Wurzel));

    [Theory]
    [InlineData(UmschlagArt.Konfiguration, Konfiguration, Role.Admin)]
    [InlineData(UmschlagArt.Freigabe, Freigabe, Role.Admin)]
    [InlineData(UmschlagArt.Aktualitaetsantwort, Aktualitaetsantwort, Role.User)]
    [InlineData(UmschlagArt.Updatemeldung, Updatemeldung, Role.User)]
    public void FrueherErzeugteUmschlaege_BleibenLesbar(UmschlagArt art, string umschlag, Role rolle)
    {
        var ergebnis = UmschlagPruefer.Pruefe(Convert.FromBase64String(umschlag), art, Lies(LeereListe), null);

        Assert.Null(ergebnis.Grund);
        Assert.Equal("{}"u8.ToArray(), ergebnis.Wert!.Inhalt.ToArray());
        Assert.Equal(rolle, ergebnis.Wert.Unterzeichner.Rolle);
        Assert.Equal(
            rolle == Role.Admin ? "11111111-2222-3333-4444-555555555555" : "66666666-7777-8888-9999-aaaaaaaaaaaa",
            ergebnis.Wert.Unterzeichner.GeraeteId.ToString("D"));
        Assert.Equal(
            rolle == Role.Admin
                ? "eb3946b2af8ebb884bba95d498b321884db098a851514001eb4bc40e6d4b3877"
                : "a0242defc32dab1f2251a018948e8b97ce3e5ef1df8394d02ab1eee258d84387",
            ergebnis.Wert.Unterzeichner.Fingerabdruck.ToString());
    }

    [Fact]
    public void FrueherErzeugteVertrauensliste_SperrtWeiter()
    {
        var liste = Lies(Liste);

        Assert.Equal((7, 3), (liste.Nummer, liste.Epoche));
        Assert.Equal(
            Ablehnungsgrund.AusweisGesperrt,
            UmschlagPruefer.Pruefe(Convert.FromBase64String(Konfiguration), UmschlagArt.Konfiguration, liste, null).Grund);
        Assert.Equal(
            Ablehnungsgrund.AusstellerGesperrt,
            UmschlagPruefer.Pruefe(Convert.FromBase64String(Updatemeldung), UmschlagArt.Updatemeldung, liste, null).Grund);
    }

    [Theory]
    [InlineData(UmschlagArt.Konfiguration, 1, 1_048_576)]
    [InlineData(UmschlagArt.Freigabe, 2, 65_536)]
    [InlineData(UmschlagArt.Aktualitaetsantwort, 3, 8_192)]
    [InlineData(UmschlagArt.Updatemeldung, 4, 8_192)]
    [InlineData(UmschlagArt.Vertrauensliste, 5, 262_144)]
    public void NummerUndGroessengrenzeJeArt_SindFest(UmschlagArt art, int nummer, int maxInhalt)
    {
        Assert.Equal(nummer, (int)art);
        Assert.Equal(maxInhalt, UmschlagFormat.MaxInhalt(art));
    }

    private static Vertrauensliste Lies(string bytes)
    {
        var ergebnis = Vertrauensliste.Pruefe(Convert.FromBase64String(bytes), Anker, null);
        Assert.Null(ergebnis.Grund);
        return ergebnis.Wert!;
    }
}
