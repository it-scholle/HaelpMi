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
        "MIIBSTCB8KADAgECAg1AMGmcBLuJOdlkQVpFMAoGCCqGSM49BAMCMBUxEzARBgNVBAMTClRlc3R3dXJ6ZWwwIBcNMDAwMTAxMDAwMDAwWhgPMjEwMDAxMDEw" +
        "MDAwMDBaMBUxEzARBgNVBAMTClRlc3R3dXJ6ZWwwWTATBgcqhkjOPQIBBggqhkjOPQMBBwNCAATyZsh/UEX96jT76SZtRGC4zIJLk/wyTtUIRGlDMbUCUHRv" +
        "kGgOErqFFdYysTlZF9waF21ozsJZwuMLzwWPkANUoyMwITAPBgNVHRMBAf8EBTADAQH/MA4GA1UdDwEB/wQEAwICBDAKBggqhkjOPQQDAgNIADBFAiEAox4O" +
        "wCuxI/GqhidpLsW0TO/gCwAk9PNihmJaeUAPUWcCIBdOW7zMWTPPz6vHD2yofnhnZX8y+Vc5IY15yPkA5XWq";

    private const string Liste =
        "AAAAEEhhZWxwTWkuVW1zY2hsYWcAAAACAAUAAAACAAEAAAAQABEiM0RVZneImaq7zN3u/wAAAO97Im51bW1lciI6NywiZXBvY2hlIjozLCJnZXNwZXJydGVB" +
        "dXN3ZWlzZSI6WyJkNzVhMGJlMzQxMzQ0NWY4ODI1MmQzMWI3OWZiMjk1ZGM1NjhmOWQzZGZkZmJjNzQxNjc4N2I5ODBkZThkOGM2Il0sImdlc3BlcnJ0ZUJl" +
        "aXRyaXR0c3NjaGx1ZXNzZWwiOlsiMTRiMWE0MTY5YjE1Njg5MjhiNzQ0ZTZkYjM2ZjQ2OGE0YjhiODg3NTc1ZGYzYzdhZjQzOGFhMTE4NDY0Y2MwYiJdLCJn" +
        "dWVsdGlnZUFkbWluQXVzd2Vpc2UiOltdfQAAAAAAAAAAAAAAQB/o7PEt6dXKJkUVIr9rPqPNQ6Efkzo47RAkT/fjVzajJdr9uTKuTsctBd0r+7XLNcl3awzO" +
        "7YuaDt/6lBGX0WE=";

    private const string LeereListe =
        "AAAAEEhhZWxwTWkuVW1zY2hsYWcAAAACAAUAAAACAAEAAAAQABEiM0RVZneImaq7zN3u/wAAAGt7Im51bW1lciI6MSwiZXBvY2hlIjoxLCJnZXNwZXJydGVB" +
        "dXN3ZWlzZSI6W10sImdlc3BlcnJ0ZUJlaXRyaXR0c3NjaGx1ZXNzZWwiOltdLCJndWVsdGlnZUFkbWluQXVzd2Vpc2UiOltdfQAAAAAAAAAAAAAAQAj2psEO" +
        "sM5J+cahZtvIwO4vsAdvTUGr00gkyriiJBFvd8XqRY9yabOkuzY7CqQY21L20ECPXMlkgbOXG9xA1jo=";

    private const string Konfiguration =
        "AAAAEEhhZWxwTWkuVW1zY2hsYWcAAAACAAEAAAACAAEAAAAQABEiM0RVZneImaq7zN3u/wAAAAJ7fQAAAZAwggGMMIIBM6ADAgECAhBLqIMqRvICZgUmB3y/" +
        "rf7yMAoGCCqGSM49BAMCMD4xPDA6BgNVBAMTM0JlaXRyaXR0IEFkbWluIDZiZmVlNjU1LTIzMDAtNDE2Yi05MTRlLWZkNjQzYjc5NDM0NzAgFw0wMDAxMDEw" +
        "MDAwMDBaGA8yMTAwMDEwMTAwMDAwMFowLzEtMCsGA1UEAxMkMTExMTExMTEtMjIyMi0zMzMzLTQ0NDQtNTU1NTU1NTU1NTU1MFkwEwYHKoZIzj0CAQYIKoZI" +
        "zj0DAQcDQgAEHpVB7dIGAi0G5J3YVekIWBMrL4vIxuR07WIBCse3fZPKvttIEsYPGj+a5y4ce13q9BgKX1oukRlPwm3JmbMPu6MgMB4wDAYDVR0TAQH/BAIw" +
        "ADAOBgNVHQ8BAf8EBAMCB4AwCgYIKoZIzj0EAwIDRwAwRAIgM566XPs95uWwFOe0k67/ysJYEN2BcmyvZpALf/s3QFoCIEvdY9f7oqsYgBWXg1pMT/+/2dCB" +
        "iZyNQYcQgCtiYwq1AAABqjCCAaYwggFMoAMCAQICDUCms0FoJ8ccrN5BltQwCgYIKoZIzj0EAwIwFTETMBEGA1UEAxMKVGVzdHd1cnplbDAgFw0wMDAxMDEw" +
        "MDAwMDBaGA8yMTAwMDEwMTAwMDAwMFowPjE8MDoGA1UEAxMzQmVpdHJpdHQgQWRtaW4gNmJmZWU2NTUtMjMwMC00MTZiLTkxNGUtZmQ2NDNiNzk0MzQ3MFkw" +
        "EwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEW1RAXIjERdObmJxBVRarRPi05yHiheYmwt54RspILP81TtVDSN5JEL4TDjDRo8iYmGC/RO/IM9g+yoSIIE6BlqNW" +
        "MFQwEgYDVR0TAQH/BAgwBgEB/wIBADAOBgNVHQ8BAf8EBAMCAgQwLgYjKoZIhvcUAb5Ak3qDxnKC8G2B0XOBhC2CglSDnOcPhv6fJgEEBwwFQWRtaW4wCgYI" +
        "KoZIzj0EAwIDSAAwRQIhAOaay79EL0+U76uuyFJ/hb6fP5s7GSIuHk8pLmqSzCE8AiA2Y66blBaFRaoHeAxsCCJeKCS289LJQqXdvRZBGCcUFwAAAEBUcp8F" +
        "wJzaVN5YlTBDBp0uQxdDeMhI2CN0LOcv9pFs6yHpNRqemJp9NXSQcV/rbqMdPjl2wVpVFBOgLtQ/Hu23";

    private const string Freigabe =
        "AAAAEEhhZWxwTWkuVW1zY2hsYWcAAAACAAIAAAACAAEAAAAQABEiM0RVZneImaq7zN3u/wAAAAJ7fQAAAZAwggGMMIIBM6ADAgECAhBLqIMqRvICZgUmB3y/" +
        "rf7yMAoGCCqGSM49BAMCMD4xPDA6BgNVBAMTM0JlaXRyaXR0IEFkbWluIDZiZmVlNjU1LTIzMDAtNDE2Yi05MTRlLWZkNjQzYjc5NDM0NzAgFw0wMDAxMDEw" +
        "MDAwMDBaGA8yMTAwMDEwMTAwMDAwMFowLzEtMCsGA1UEAxMkMTExMTExMTEtMjIyMi0zMzMzLTQ0NDQtNTU1NTU1NTU1NTU1MFkwEwYHKoZIzj0CAQYIKoZI" +
        "zj0DAQcDQgAEHpVB7dIGAi0G5J3YVekIWBMrL4vIxuR07WIBCse3fZPKvttIEsYPGj+a5y4ce13q9BgKX1oukRlPwm3JmbMPu6MgMB4wDAYDVR0TAQH/BAIw" +
        "ADAOBgNVHQ8BAf8EBAMCB4AwCgYIKoZIzj0EAwIDRwAwRAIgM566XPs95uWwFOe0k67/ysJYEN2BcmyvZpALf/s3QFoCIEvdY9f7oqsYgBWXg1pMT/+/2dCB" +
        "iZyNQYcQgCtiYwq1AAABqjCCAaYwggFMoAMCAQICDUCms0FoJ8ccrN5BltQwCgYIKoZIzj0EAwIwFTETMBEGA1UEAxMKVGVzdHd1cnplbDAgFw0wMDAxMDEw" +
        "MDAwMDBaGA8yMTAwMDEwMTAwMDAwMFowPjE8MDoGA1UEAxMzQmVpdHJpdHQgQWRtaW4gNmJmZWU2NTUtMjMwMC00MTZiLTkxNGUtZmQ2NDNiNzk0MzQ3MFkw" +
        "EwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEW1RAXIjERdObmJxBVRarRPi05yHiheYmwt54RspILP81TtVDSN5JEL4TDjDRo8iYmGC/RO/IM9g+yoSIIE6BlqNW" +
        "MFQwEgYDVR0TAQH/BAgwBgEB/wIBADAOBgNVHQ8BAf8EBAMCAgQwLgYjKoZIhvcUAb5Ak3qDxnKC8G2B0XOBhC2CglSDnOcPhv6fJgEEBwwFQWRtaW4wCgYI" +
        "KoZIzj0EAwIDSAAwRQIhAOaay79EL0+U76uuyFJ/hb6fP5s7GSIuHk8pLmqSzCE8AiA2Y66blBaFRaoHeAxsCCJeKCS289LJQqXdvRZBGCcUFwAAAEBEF6y8" +
        "X3XDxwU2n/5MKghfde5RfBg5l2SHo7YGiWrcVcjJPpdpFUnKXA320VSUiZsZD6NIHVEIOIMyCX+gOEdb";

    private const string Aktualitaetsantwort =
        "AAAAEEhhZWxwTWkuVW1zY2hsYWcAAAACAAMAAAACAAEAAAAQABEiM0RVZneImaq7zN3u/wAAAAJ7fQAAAY8wggGLMIIBMqADAgECAhBOcz/nETjaUTQszv56" +
        "VwOhMAoGCCqGSM49BAMCMD0xOzA5BgNVBAMTMkJlaXRyaXR0IFVzZXIgZWY3ZjUyNDMtZGFjNy00ZmI0LTliNmEtMzU0YWVhMTVlZjkyMCAXDTAwMDEwMTAw" +
        "MDAwMFoYDzIxMDAwMTAxMDAwMDAwWjAvMS0wKwYDVQQDEyQ2NjY2NjY2Ni03Nzc3LTg4ODgtOTk5OS1hYWFhYWFhYWFhYWEwWTATBgcqhkjOPQIBBggqhkjO" +
        "PQMBBwNCAARkNO2eBQ5DUGlj2GkR87YsOUUy1V5JdHLPHJX7fkIWOFciQl6LArGW07k3ZCVJz1e4UOQk7ibm0rxqHtiTl6zRoyAwHjAMBgNVHRMBAf8EAjAA" +
        "MA4GA1UdDwEB/wQEAwIHgDAKBggqhkjOPQQDAgNHADBEAiAcXPstUDH9BNuJvX59LvubncizrImGiVbMod1oibZBsAIgZlcoXTSonnXVINHGPnoPsFqgCGEK" +
        "g5LmHxM3hY5axsMAAAGoMIIBpDCCAUqgAwIBAgINQOliuXHwqIRANks9/jAKBggqhkjOPQQDAjAVMRMwEQYDVQQDEwpUZXN0d3VyemVsMCAXDTAwMDEwMTAw" +
        "MDAwMFoYDzIxMDAwMTAxMDAwMDAwWjA9MTswOQYDVQQDEzJCZWl0cml0dCBVc2VyIGVmN2Y1MjQzLWRhYzctNGZiNC05YjZhLTM1NGFlYTE1ZWY5MjBZMBMG" +
        "ByqGSM49AgEGCCqGSM49AwEHA0IABConcJwUF5wQEyHxycf0qnOluyvy0gVWE5PBuIA1O2EUSmeyJEfkQRdviTSiqWtJDJoT0c80euMguqTNbkTXCeOjVTBT" +
        "MBIGA1UdEwEB/wQIMAYBAf8CAQAwDgYDVR0PAQH/BAQDAgIEMC0GIyqGSIb3FAG+QJN6g8ZygvBtgdFzgYQtgoJUg5znD4b+nyYBBAYMBFVzZXIwCgYIKoZI" +
        "zj0EAwIDSAAwRQIgK00K/GU8WC5+VhqoQnm7A+NnCAIGJL8uEXT0BF4f0woCIQDWkC00d5A5a72cw/E98ckKcVg9P7YuOvzu4WF4UCcRAgAAAEDa9O4px5UY" +
        "V8ODUpHuEJFhBExfVN3UULa6LFRxNUBxb+jIapIKJsQCpKcdXCcCXSQXmhsxNGpQbzJtmWOnMZDz";

    private const string Updatemeldung =
        "AAAAEEhhZWxwTWkuVW1zY2hsYWcAAAACAAQAAAACAAEAAAAQABEiM0RVZneImaq7zN3u/wAAAAJ7fQAAAY8wggGLMIIBMqADAgECAhBOcz/nETjaUTQszv56" +
        "VwOhMAoGCCqGSM49BAMCMD0xOzA5BgNVBAMTMkJlaXRyaXR0IFVzZXIgZWY3ZjUyNDMtZGFjNy00ZmI0LTliNmEtMzU0YWVhMTVlZjkyMCAXDTAwMDEwMTAw" +
        "MDAwMFoYDzIxMDAwMTAxMDAwMDAwWjAvMS0wKwYDVQQDEyQ2NjY2NjY2Ni03Nzc3LTg4ODgtOTk5OS1hYWFhYWFhYWFhYWEwWTATBgcqhkjOPQIBBggqhkjO" +
        "PQMBBwNCAARkNO2eBQ5DUGlj2GkR87YsOUUy1V5JdHLPHJX7fkIWOFciQl6LArGW07k3ZCVJz1e4UOQk7ibm0rxqHtiTl6zRoyAwHjAMBgNVHRMBAf8EAjAA" +
        "MA4GA1UdDwEB/wQEAwIHgDAKBggqhkjOPQQDAgNHADBEAiAcXPstUDH9BNuJvX59LvubncizrImGiVbMod1oibZBsAIgZlcoXTSonnXVINHGPnoPsFqgCGEK" +
        "g5LmHxM3hY5axsMAAAGoMIIBpDCCAUqgAwIBAgINQOliuXHwqIRANks9/jAKBggqhkjOPQQDAjAVMRMwEQYDVQQDEwpUZXN0d3VyemVsMCAXDTAwMDEwMTAw" +
        "MDAwMFoYDzIxMDAwMTAxMDAwMDAwWjA9MTswOQYDVQQDEzJCZWl0cml0dCBVc2VyIGVmN2Y1MjQzLWRhYzctNGZiNC05YjZhLTM1NGFlYTE1ZWY5MjBZMBMG" +
        "ByqGSM49AgEGCCqGSM49AwEHA0IABConcJwUF5wQEyHxycf0qnOluyvy0gVWE5PBuIA1O2EUSmeyJEfkQRdviTSiqWtJDJoT0c80euMguqTNbkTXCeOjVTBT" +
        "MBIGA1UdEwEB/wQIMAYBAf8CAQAwDgYDVR0PAQH/BAQDAgIEMC0GIyqGSIb3FAG+QJN6g8ZygvBtgdFzgYQtgoJUg5znD4b+nyYBBAYMBFVzZXIwCgYIKoZI" +
        "zj0EAwIDSAAwRQIgK00K/GU8WC5+VhqoQnm7A+NnCAIGJL8uEXT0BF4f0woCIQDWkC00d5A5a72cw/E98ckKcVg9P7YuOvzu4WF4UCcRAgAAAEBz30ax1OkS" +
        "oqR6h01o0qp+RzLq0Rcujf6lVAkJjkXxgWFR3hI1MBL2CZC8VWjYWdqlYKLR6KSbEXdMH0NF3Y2N";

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
                ? "d75a0be3413445f88252d31b79fb295dc568f9d3dfdfbc7416787b980de8d8c6"
                : "248e1726d7ceb64ed675d5b1ceebbb626b0e80361cd4576f5f07767bb6d25909",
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
