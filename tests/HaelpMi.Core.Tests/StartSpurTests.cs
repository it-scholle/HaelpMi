using System.Runtime.InteropServices;
using HaelpMi.Core.Diagnostics;
using Xunit;

namespace HaelpMi.Core.Tests;

public sealed class StartSpurTests : IDisposable
{
    private readonly string _ordner = Path.Combine(Path.GetTempPath(), "HaelpMi-StartSpurTests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            Directory.Delete(_ordner, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateHardLink(string neu, string vorhanden, IntPtr reserviert);

    [Fact]
    public void Schreibe_haengtZeilenAnEigeneDatei()
    {
        StartSpur.Schreibe(_ordner, "eins");
        StartSpur.Schreibe(_ordner, "zwei");

        var zeilen = File.ReadAllLines(Path.Combine(_ordner, StartSpur.DateiName));
        Assert.Equal(new[] { "eins", "zwei" }, zeilen);
    }

    [Fact]
    public void Schreibe_VerweigertHardlinkAufFremdeDatei()
    {
        Directory.CreateDirectory(_ordner);
        var ziel = Path.Combine(_ordner, "fremd.txt");
        File.WriteAllText(ziel, "unveraendert");
        Assert.True(CreateHardLink(Path.Combine(_ordner, StartSpur.DateiName), ziel, IntPtr.Zero), "Hardlink nicht anlegbar");

        StartSpur.Schreibe(_ordner, "darf nicht ankommen");

        Assert.Equal("unveraendert", File.ReadAllText(ziel));
    }

    [Fact]
    public void Schreibe_VerweigertSymlinkAufAndereDatei()
    {
        Directory.CreateDirectory(_ordner);
        var ziel = Path.Combine(_ordner, "fremd.txt");
        File.WriteAllText(ziel, "unveraendert");
        try
        {
            File.CreateSymbolicLink(Path.Combine(_ordner, StartSpur.DateiName), ziel);
        }
        catch (UnauthorizedAccessException)
        {
            return; // ohne Symlink-Recht nicht herstellbar; der Hardlink-Test deckt die Handle-Prüfung ab
        }

        StartSpur.Schreibe(_ordner, "darf nicht ankommen");

        Assert.Equal("unveraendert", File.ReadAllText(ziel));
    }

    [Fact]
    public void Schreibe_SchreibtNichtMehrAbDerGroessengrenze()
    {
        Directory.CreateDirectory(_ordner);
        var pfad = Path.Combine(_ordner, StartSpur.DateiName);
        using (var f = File.Create(pfad))
        {
            f.SetLength(StartSpur.MaxBytes + 1);
        }

        StartSpur.Schreibe(_ordner, "zu viel");

        Assert.Equal(StartSpur.MaxBytes + 1, new FileInfo(pfad).Length);
    }
}
