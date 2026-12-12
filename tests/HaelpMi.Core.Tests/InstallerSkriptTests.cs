using System.Text.RegularExpressions;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>
/// Prüft die Installer-Skripte (installer/*.iss, *.iss.inc) am Quelltext. Inno Setup führt die
/// [Run]-Einträge ohne postinstall vor CurStepChanged(ssPostInstall) aus; startet dort ein HälpMi-Prozess ohne
/// Firewall-Programmregel, fragt Windows nach, und eine abgebrochene Abfrage hinterlässt
/// Inbound-Block-Regeln, die die Allow-Regel des Installers schlagen.
/// </summary>
public class InstallerSkriptTests
{
    private static readonly string InstallerOrdner = Path.Combine(FindRepoRoot(), "installer");
    private static readonly string[] HaelpMiProgramme = ["{#MyAgentExeName}", "{#MyConfigExeName}"];

    [Fact]
    public void ErsterRunEintragMitHaelpMiProgramm_LegtVorherDieFirewallRegelnAn()
    {
        var eintraege = RunEintraege().ToList();
        Assert.NotEmpty(eintraege);

        var erster = eintraege.FirstOrDefault(e => HaelpMiProgramme.Any(p => FilenameVon(e.Zeile).Contains(p, StringComparison.Ordinal)));
        Assert.True(erster.Zeile is not null, "Kein [Run]-Eintrag startet HaelpMi.Agent.exe oder HaelpMi.Config.exe - Test an das Skript anpassen.");

        var vorher = eintraege.TakeWhile(e => e != erster)
            .Where(e => e.Zeile.Contains("HaelpMi", StringComparison.OrdinalIgnoreCase))
            .ToList();
        Assert.True(vorher.Count == 0,
            "Vor dem ersten Agent-/Config-Start steht ein weiterer HälpMi-Eintrag ohne Firewall-Regel:\n" +
            string.Join("\n", vorher.Select(e => $"{e.Datei}:{e.Nummer}: {e.Zeile}")));

        var vorbereitung = BeforeInstallVon(erster);
        Assert.True(vorbereitung == "EnsureFirewallRules" || Prozedur(InnoCode(), vorbereitung).Contains("EnsureFirewallRules();", StringComparison.Ordinal),
            $"{erster.Datei}:{erster.Nummer} startet einen HälpMi-Prozess, bevor die Firewall-Regeln angelegt sind " +
            $"(BeforeInstall ruft EnsureFirewallRules nicht auf): {erster.Zeile}");
    }

    /// <summary>
    /// Ohne deployment.json bricht der Agent beim Start mit „Installation unvollständig“ ab. Die Dateien entstanden
    /// früher erst in CurStepChanged(ssPostInstall), also nach dem ersten Agent-Start aus [Run].
    /// </summary>
    [Theory]
    [InlineData("WriteDeploymentJson")]
    [InlineData("WriteSettingsJson")]
    [InlineData("WriteInstalledByJson")]
    public void ErsterRunEintragMitHaelpMiProgramm_SchreibtVorherDieInstallationsdateien(string schreiber)
    {
        var erster = RunEintraege().First(e => HaelpMiProgramme.Any(p => FilenameVon(e.Zeile).Contains(p, StringComparison.Ordinal)));
        var vorbereitung = Prozedur(InnoCode(), BeforeInstallVon(erster));

        Assert.True(vorbereitung.Contains(schreiber + "()", StringComparison.Ordinal) || AufgerufeneProzeduren(vorbereitung).Any(p => Prozedur(InnoCode(), p).Contains(schreiber + "()", StringComparison.Ordinal)),
            $"{erster.Datei}:{erster.Nummer} startet einen HälpMi-Prozess, bevor {schreiber} gelaufen ist: {erster.Zeile}");
    }

    [Theory]
    [InlineData("WriteDeploymentJson")]
    [InlineData("WriteSettingsJson")]
    [InlineData("WriteInstalledByJson")]
    public void Installationsdateien_WerdenNichtErstNachDenRunEintraegenGeschrieben(string schreiber)
    {
        Assert.DoesNotContain(schreiber, Prozedur(InnoCode(), "CurStepChanged"));
    }

    /// <summary>Läuft [Run] nicht (z. B. bei nötigem Neustart), holt ssPostInstall das Schreiben nach, aber nicht doppelt.</summary>
    [Fact]
    public void Installationsdateien_RueckfallInPostInstall_NurWennNochNichtGeschrieben()
    {
        var code = InnoCode();
        Assert.Contains("InstallationsdateienGeschrieben := True;", Prozedur(code, "SchreibeInstallationsdateien"));
        Assert.Matches(@"if \(CurStep = ssPostInstall\) and not InstallationsdateienGeschrieben then\s+begin[^\n]*\n(\s*Log\([^\n]*\n)?\s*SchreibeInstallationsdateien\(\);",
            Prozedur(code, "CurStepChanged"));
    }

    [Fact]
    public void Installationsdateien_SettingsNurEinmal_KontoImAdminInstallerUndDeploymentBeiJedemLauf()
    {
        var code = InnoCode();
        var schreiben = AufgerufeneProzeduren(Prozedur(code, BeforeInstallVon(RunEintraege().First(e =>
                HaelpMiProgramme.Any(p => FilenameVon(e.Zeile).Contains(p, StringComparison.Ordinal))))))
            .Select(p => Prozedur(code, p))
            .Single(p => p.Contains("WriteDeploymentJson()", StringComparison.Ordinal));

        Assert.Matches(@"if not FileExists\(ExpandConstant\('\{commonappdata\}\\HaelpMi\\settings\.json'\)\) then\s+begin\s+WriteSettingsJson\(\);", schreiben);
        Assert.Matches(@"#ifdef HaelpMiAdminInstall\s+EntferneAlteVerknuepfung\(\);\s+WriteInstalledByJson\(\);", schreiben);
        Assert.Matches(@"#else\s+if not FileExists\(ExpandConstant\('\{app\}\\installed-by\.json'\)\) then\s+begin\s+WriteInstalledByJson\(\);", schreiben);
        Assert.DoesNotMatch(@"if [^\n]*\n\s*(begin\s+)?WriteDeploymentJson\(\);", schreiben);
    }

    [Fact]
    public void FirewallRegeln_WerdenNichtErstNachDenRunEintraegenAngelegt()
    {
        var code = File.ReadAllText(Path.Combine(InstallerOrdner, "HaelpMiCommon.iss.inc"));
        var start = code.IndexOf("procedure CurStepChanged(", StringComparison.Ordinal);
        Assert.True(start >= 0, "CurStepChanged fehlt in HaelpMiCommon.iss.inc.");
        var ende = code.IndexOf("\nend;", start, StringComparison.Ordinal);
        Assert.True(ende > start, "Ende von CurStepChanged (Zeile \"end;\") nicht gefunden.");
        var prozedur = code[start..ende];

        Assert.DoesNotContain("EnsureFirewallRules", prozedur);
    }

    [Fact]
    public void FirewallRegeln_EntfernenZuerstBlockRegeln_OhneSchalter()
    {
        var code = InnoCode();
        Assert.DoesNotContain("BlockRegelnEntfernen", code);

        var ensure = Prozedur(code, "ErneuereAgentRegel");
        Assert.StartsWith("procedure ErneuereAgentRegel();\nbegin\n  EntferneBlockRegeln();", ensure);
        Assert.Contains("  ErneuereAgentRegel();", Prozedur(code, "EnsureFirewallRules"));
        var entfernen = ensure.IndexOf("EntferneBlockRegeln();", StringComparison.Ordinal);
        Assert.True(entfernen >= 0, "ErneuereAgentRegel ruft EntferneBlockRegeln nicht auf.");
        var ersteRegel = ensure.IndexOf("add rule", StringComparison.Ordinal);
        Assert.True(ersteRegel < 0 || entfernen < ersteRegel, "Block-Regeln werden erst nach dem Anlegen der Allow-Regeln entfernt.");
        Assert.True(!ensure[..entfernen].Contains("#if", StringComparison.Ordinal),
            "Der Aufruf von EntferneBlockRegeln steht in einem Präprozessor-Zweig und läuft nicht in jedem Installer.");
    }

    [Fact]
    public void BlockRegeln_PerNetshNurInbound_NurDieZweiHaelpMiProgramme_OhnePowerShell()
    {
        var code = InnoCode();
        var prozedur = Prozedur(code, "EntferneBlockRegeln");
        var loeschen = Prozedur(code, "LoescheRegelnFuerProgramm");

        Assert.Contains("RunNetsh('advfirewall firewall delete rule name=all dir=in program=\"' + Programm + '\"');", loeschen);
        Assert.Contains("LoescheRegelnFuerProgramm(ExpandConstant('{app}\\{#MyAgentExeName}'));", prozedur);
        Assert.Contains("LoescheRegelnFuerProgramm(ExpandConstant('{app}\\{#MyConfigExeName}'));", prozedur);
        Assert.Equal(2, Regex.Matches(prozedur, "LoescheRegelnFuerProgramm").Count);
        Assert.DoesNotContain("powershell", prozedur + loeschen, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("NetFirewall", code);
        Assert.DoesNotContain("dir=out", prozedur + loeschen);
    }

    /// <summary>
    /// Ein Hilfsprogramm ohne Frist kann die Installation beliebig lange blockieren (Fehlerbild: „Installation wird beendet“ minutenlang).
    /// Nur eigene Programme (Agent) werden noch ohne Frist gestartet; alles andere läuft über ExecMitFrist.
    /// </summary>
    [Fact]
    public void HilfsaufrufeDesInstallers_HabenEineFrist()
    {
        var ohneFrist = new List<string>();
        foreach (var datei in Directory.EnumerateFiles(InstallerOrdner).Where(IstInnoSkript).Order(StringComparer.Ordinal))
        {
            var zeilen = File.ReadAllLines(datei);
            for (var i = 0; i < zeilen.Length; i++)
            {
                var code = OhneKommentar(zeilen[i]);
                if (Regex.IsMatch(code, @"(?<![\w.])Exec\s*\(") && code.Contains("ewWaitUntilTerminated", StringComparison.Ordinal)
                    && !code.Contains("{#MyAgentExeName}", StringComparison.Ordinal))
                {
                    ohneFrist.Add($"{Path.GetFileName(datei)}:{i + 1}: {zeilen[i].Trim()}");
                }
            }
        }

        Assert.True(ohneFrist.Count == 0, "Aufruf ohne Frist; ExecMitFrist bzw. RunSystemTool verwenden:\n" + string.Join("\n", ohneFrist));
    }

    /// <summary>
    /// MsgBox und TaskDialogMsgBox erscheinen auch bei /VERYSILENT /SUPPRESSMSGBOXES; eine Softwareverteilung wartet dann
    /// ewig auf OK. Nur die Suppressible-Varianten antworten im stillen Lauf selbst mit ihrer Standardantwort.
    /// </summary>
    [Fact]
    public void Meldungen_SindImStillenLaufUnterdrueckbar()
    {
        var nackt = new Regex(@"(?<![\w.])(MsgBox|TaskDialogMsgBox)\s*\(");
        var unterdrueckbar = 0;
        var fehler = new List<string>();
        foreach (var datei in Directory.EnumerateFiles(InstallerOrdner).Where(IstInnoSkript).Order(StringComparer.Ordinal))
        {
            var zeilen = File.ReadAllLines(datei);
            for (var i = 0; i < zeilen.Length; i++)
            {
                var code = OhneKommentar(zeilen[i]);
                unterdrueckbar += Regex.Matches(code, @"\bSuppressible(TaskDialog)?MsgBox\s*\(").Count;
                if (nackt.IsMatch(code))
                {
                    fehler.Add($"{Path.GetFileName(datei)}:{i + 1}: {zeilen[i].Trim()}");
                }
            }
        }

        Assert.True(unterdrueckbar > 0, "Keine SuppressibleMsgBox gefunden - Test an das Skript anpassen.");
        Assert.True(fehler.Count == 0,
            "Meldung ohne Standardantwort für den stillen Lauf; SuppressibleMsgBox bzw. SuppressibleTaskDialogMsgBox verwenden:\n" +
            string.Join("\n", fehler));
    }

    /// <summary>Ohne Meldung (/SUPPRESSMSGBOXES) steht der Grund für den Abbruch nur noch im Setup-Log.</summary>
    [Fact]
    public void StillerAbbruchDerErstinstallation_SchreibtGrundInsLog()
    {
        var init = Prozedur(InnoCode(), "InitializeSetup", "function");
        var zweig = init.IndexOf("if Result and WizardSilent() and not FileExists(", StringComparison.Ordinal);
        Assert.True(zweig >= 0, "Abbruch der stillen Erstinstallation in InitializeSetup nicht gefunden - Test an das Skript anpassen.");
        var rumpf = init[zweig..];
        rumpf = rumpf[..(rumpf.IndexOf("end;", StringComparison.Ordinal) + "end;".Length)];

        var log = rumpf.IndexOf("Log('Abbruch: ", StringComparison.Ordinal);
        var meldung = rumpf.IndexOf("SuppressibleMsgBox(", StringComparison.Ordinal);
        Assert.True(log >= 0 && meldung > log, $"Der Grund steht nicht vor der Meldung im Log:\n{rumpf}");
        Assert.Contains("Result := False;", rumpf);
    }

    /// <summary>
    /// Ohne Meldung (/SUPPRESSMSGBOXES) bleibt nur das Setup-Log. Es muss auch ohne /LOG entstehen, sonst ist der Abbruchgrund
    /// einer Softwareverteilung nicht mehr nachvollziehbar.
    /// </summary>
    [Theory]
    [InlineData("HaelpMi.iss")]
    [InlineData("HaelpMi-Admin.iss")]
    [InlineData("HaelpMi-Update.iss")]
    public void SetupLog_WirdAuchOhneLogSchalterGeschrieben(string skript)
    {
        var zeilen = File.ReadAllLines(Path.Combine(InstallerOrdner, skript)).Select(z => OhneKommentar(z).Trim()).ToList();
        var start = zeilen.IndexOf("[Setup]");
        Assert.True(start >= 0, $"[Setup] fehlt in {skript}.");
        var abschnitt = zeilen.Skip(start + 1).TakeWhile(z => !z.StartsWith('[')).ToList();

        Assert.Contains(abschnitt, z => Regex.IsMatch(z, @"^SetupLogging\s*=\s*yes$", RegexOptions.IgnoreCase));
    }

    /// <summary>Ein Passwort allein verschlüsselt nichts: Der Beitrittsschlüssel Admin läge lesbar in der Datei.</summary>
    [Fact]
    public void AdminInstaller_IstMitPasswortImmerVerschluesselt()
    {
        var zeilen = File.ReadAllLines(Path.Combine(InstallerOrdner, "HaelpMiBaudaten.iss.inc"))
            .Select(z => z.Trim()).Where(z => z.Length > 0 && !z.StartsWith(';')).ToList();
        var start = zeilen.IndexOf("#ifdef AdminPasswort");
        Assert.True(start >= 0, "#ifdef AdminPasswort fehlt in HaelpMiBaudaten.iss.inc.");

        Assert.Equal(["[Setup]", "Password={#AdminPasswort}", "Encryption=yes", "#endif"], zeilen.Skip(start + 1).Take(4));
    }

    [Theory]
    [InlineData("HaelpMi.iss")]
    [InlineData("HaelpMi-Admin.iss")]
    public void Installationsordner_IstFestUndBindetDenGemeinsamenDeinstallationsCodeEin(string skript)
    {
        var zeilen = Skript(skript).Split('\n').Select(z => z.Trim()).ToList();
        Assert.Contains(@"DefaultDirName={autopf}\HaelpMi", zeilen);
        Assert.Contains("DisableDirPage=yes", zeilen);
        Assert.Contains("UsePreviousAppDir=no", zeilen);
        Assert.Contains("RedirectionGuard=yes", zeilen);
        Assert.Contains("Result := PruefeInstallationsordner();", Prozedur(InnoCode(), "InitializeSetup", "function"));

        Assert.Contains("#include \"HaelpMiCommon.iss.inc\"", zeilen);
        Assert.Contains("#include \"HaelpMiDeinstallation.iss.inc\"", InnoCode());
        Assert.DoesNotContain("procedure CurUninstallStepChanged", InnoCode());
    }

    [Fact]
    public void Deinstallation_EntferntSchluesselNurMitDenDaten_VorDenProgrammdateien()
    {
        var schritt = Prozedur(Skript("HaelpMiDeinstallation.iss.inc"), "CurUninstallStepChanged");
        var entfernen = Regex.Match(schritt, @"if RemoveUserDataOnUninstall then\s+EntferneSchluessel\(\);");
        Assert.True(entfernen.Success);
        Assert.Single(Regex.Matches(schritt, @"EntferneSchluessel\(\)"));
        Assert.True(entfernen.Index < schritt.IndexOf("usPostUninstall", StringComparison.Ordinal));
    }

    /// <summary>Jeder ausgepackte geheime Schlüssel muss auch dann gelöscht werden, wenn HaelpMi.Agent.exe nicht startet.</summary>
    [Fact]
    public void Beitrittsschluessel_WerdenNachDemAuspackenGeloescht()
    {
        var einrichten = Prozedur(Skript("HaelpMiAusweise.iss.inc"), "RichteAusweiseEin");
        var ausgepackt = Regex.Matches(einrichten, @"ExtractTemporaryFile\('([^']+\.p8)'\)");
        Assert.Equal(2, ausgepackt.Count);
        var nachDemVersuch = einrichten[einrichten.LastIndexOf("\n  end;\n\n", StringComparison.Ordinal)..];
        Assert.All(ausgepackt, m => Assert.Contains($@"DeleteFile(ExpandConstant('{{tmp}}\{m.Groups[1].Value}'));", nachDemVersuch));
        Assert.Equal(2, Directory.EnumerateFiles(InstallerOrdner).Where(IstInnoSkript)
            .Sum(d => File.ReadAllLines(d).Count(z => Regex.IsMatch(OhneKommentar(z), @"ExtractTemporaryFile\('[^']+\.p8'\)"))));
    }

    /// <summary>
    /// Reparatur-Rückfrage und Downgrade-Sperre hängen daran, dass GetInstalledVersion den Uninstall-Schlüssel findet,
    /// den Inno aus AppId anlegt. In AppId= ist „{{“ das Escape für „{“, in einem Pascal-String im [Code] nicht.
    /// </summary>
    [Theory]
    [InlineData("HaelpMi.iss")]
    [InlineData("HaelpMi-Admin.iss")]
    [InlineData("HaelpMi-Update.iss")]
    public void GetInstalledVersion_LiestDenUninstallSchluesselDenInnoAnlegt(string skript)
    {
        var defines = IsppDefines();
        var schluesselName = Expandiere(AppIdVon(skript), defines).Replace("{{", "{", StringComparison.Ordinal);

        var treffer = Regex.Match(Prozedur(InnoCode(), "GetInstalledVersion", "function"), @"KeyPath := '([^']*)';");
        Assert.True(treffer.Success, "KeyPath in GetInstalledVersion nicht gefunden - Test an das Skript anpassen.");

        Assert.Equal($@"Software\Microsoft\Windows\CurrentVersion\Uninstall\{schluesselName}_is1", Expandiere(treffer.Groups[1].Value, defines));
    }

    /// <summary>Mit einer anderen AppId erkennt der Installer bestehende Installationen nicht mehr als dasselbe Produkt.</summary>
    [Theory]
    [InlineData("HaelpMi.iss")]
    [InlineData("HaelpMi-Admin.iss")]
    [InlineData("HaelpMi-Update.iss")]
    public void AppId_BleibtUnveraendert(string skript)
    {
        Assert.Equal("{{4B6C0A6E-6D9C-4A2E-8C7E-2E7B7E1A5F3D}", Expandiere(AppIdVon(skript), IsppDefines()));
    }

    /// <summary>
    /// Den Schlüssel mit doppelter Klammer liest der Installer 0.46.1 (und jeder ältere) wegen seines Klammerfehlers in
    /// GetInstalledVersion. Nur wenn dort unsere Version steht, lehnt er ein Downgrade selbst ab.
    /// </summary>
    [Fact]
    public void Altstand_FindetDieInstallierteVersionUnterSeinemFalschenSchluessel()
    {
        const string gelesenVon0461 = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{{4B6C0A6E-6D9C-4A2E-8C7E-2E7B7E1A5F3D}_is1";
        var defines = IsppDefines();
        var eintraege = Abschnitt("[Registry]")
            .Select(z => Regex.Matches(z, @"(\w+):\s*(?:""([^""]*)""|([^;]*))")
                .ToDictionary(m => m.Groups[1].Value, m => (m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value).Trim(), StringComparer.OrdinalIgnoreCase))
            .Where(e => Expandiere(e["Subkey"], defines).Replace("{{", "{", StringComparison.Ordinal) == gelesenVon0461)
            .ToList();

        // Genau ein Wert: Mit einem DisplayName stünde HälpMi doppelt unter „Installierte Apps“.
        var eintrag = Assert.Single(eintraege);
        Assert.Equal("HKLM", eintrag["Root"]);
        Assert.Equal("string", eintrag["ValueType"]);
        Assert.Equal("DisplayVersion", eintrag["ValueName"]);
        Assert.Equal("{#MyAppVersion}", eintrag["ValueData"]);
        // Sonst ließe sich 0.46.1 nach einer Deinstallation nicht mehr installieren.
        Assert.Contains("uninsdeletekey", eintrag["Flags"].Split(' '));
    }

    private static IEnumerable<string> Abschnitt(string name) =>
        File.ReadAllLines(Path.Combine(InstallerOrdner, "HaelpMiCommon.iss.inc"))
            .Select(z => OhneKommentar(z).Trim())
            .SkipWhile(z => z != name)
            .Skip(1)
            .TakeWhile(z => !z.StartsWith('['))
            .Where(z => z.Length > 0 && !z.StartsWith('#'));

    private static string AppIdVon(string skript)
    {
        var zeile = File.ReadAllLines(Path.Combine(InstallerOrdner, skript))
            .Select(z => OhneKommentar(z).Trim())
            .FirstOrDefault(z => z.StartsWith("AppId=", StringComparison.OrdinalIgnoreCase));
        Assert.True(zeile is not null, $"AppId= fehlt in {skript}.");
        return zeile["AppId=".Length..].Trim();
    }

    /// <summary>
    /// #define-Werte aus HaelpMiCommon.iss.inc, soweit sie aus String-Literalen und schon bekannten Namen mit „+“
    /// bestehen (das deckt MyAppId ab); alles andere bleibt unaufgelöst.
    /// </summary>
    private static Dictionary<string, string> IsppDefines()
    {
        var defines = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var zeile in File.ReadAllLines(Path.Combine(InstallerOrdner, "HaelpMiKonstanten.iss.inc"))
            .Concat(File.ReadAllLines(Path.Combine(InstallerOrdner, "HaelpMiCommon.iss.inc"))))
        {
            var define = Regex.Match(zeile, @"^\s*#define\s+(\w+)\s+(.+?)\s*$");
            if (!define.Success)
            {
                continue;
            }

            var wert = new System.Text.StringBuilder();
            var aufgeloest = true;
            foreach (var teil in define.Groups[2].Value.Split('+').Select(t => t.Trim()))
            {
                if (teil.Length >= 2 && teil[0] == '"' && teil[^1] == '"')
                {
                    wert.Append(teil[1..^1]);
                }
                else if (defines.TryGetValue(teil, out var bekannt))
                {
                    wert.Append(bekannt);
                }
                else
                {
                    aufgeloest = false;
                    break;
                }
            }

            if (aufgeloest)
            {
                defines[define.Groups[1].Value] = wert.ToString();
            }
        }

        return defines;
    }

    private static string Expandiere(string text, Dictionary<string, string> defines) =>
        Regex.Replace(text, @"\{#(\w+)\}", m =>
        {
            Assert.True(defines.TryGetValue(m.Groups[1].Value, out var wert), $"#define {m.Groups[1].Value} nicht auflösbar - Test an das Skript anpassen.");
            return wert!;
        });

    private static string OhneKommentar(string zeile)
    {
        if (zeile.TrimStart().StartsWith(';'))
        {
            return string.Empty;
        }

        var kommentar = zeile.IndexOf("//", StringComparison.Ordinal);
        return kommentar < 0 ? zeile : zeile[..kommentar];
    }

    /// <summary>Wertet die Bedingung aus dem Installer-Skript mit PowerShell aus (nur lesend, keine Firewall-Änderung).</summary>
    [Theory]
    [InlineData(@"{app}\HaelpMi.Agent.exe", true)]
    [InlineData(@"{app}\HaelpMi.Config.exe", true)]
    [InlineData(@"{APP}\HAELPMI.AGENT.EXE", true)]
    [InlineData(@"%ProgramFiles%\HaelpMi\HaelpMi.Agent.exe", true)]
    [InlineData(@"C:\Andere\HaelpMi.Agent.exe", false)]
    [InlineData(@"{app}\Unter\HaelpMi.Agent.exe", false)]
    [InlineData(@"{app}\HaelpMi.Agent.exe.alt", false)]
    [InlineData(@"{app}\HaelpMi.UpdateService.exe", false)]
    [InlineData(@"{app}", false)]
    [InlineData("Any", false)]
    [InlineData("", false)]
    public void BlockRegel_Pfadfilter(string programm, bool entfernen)
    {
        var prozedur = Prozedur(InnoCode(), "EntferneBlockRegeln");
        const string Anfang = "if (";
        const string Ende = ") { ''entfernt: ''";
        var ende = prozedur.IndexOf(Ende, StringComparison.Ordinal);
        Assert.True(ende > 0, "Bedingung vor ''entfernt: '' nicht gefunden - Test an das Skript anpassen.");
        var anfang = prozedur.LastIndexOf(Anfang, ende, StringComparison.Ordinal) + Anfang.Length;
        var bedingung = prozedur[anfang..ende].Replace("''", "'", StringComparison.Ordinal);

        var app = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "HaelpMi");
        var kandidat = programm.Replace("{app}", app, StringComparison.Ordinal).Replace("{APP}", app.ToUpperInvariant(), StringComparison.Ordinal);
        var skript =
            $"$p = @('{app}\\HaelpMi.Agent.exe', '{app}\\HaelpMi.Config.exe'); " +
            $"$a = [pscustomobject]@{{ Program = '{kandidat}' }}; " +
            $"if ({bedingung}) {{ 'ja' }} else {{ 'nein' }}";

        Assert.Equal(entfernen ? "ja" : "nein", PowerShell(skript));
    }

    private static string PowerShell(string skript)
    {
        var start = new System.Diagnostics.ProcessStartInfo("powershell.exe",
            "-NoProfile -NonInteractive -EncodedCommand " + Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(skript)))
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        using var p = System.Diagnostics.Process.Start(start) ?? throw new InvalidOperationException("powershell.exe ließ sich nicht starten.");
        var fehler = p.StandardError.ReadToEndAsync();
        var ausgabe = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        Assert.True(p.ExitCode == 0, $"PowerShell endete mit {p.ExitCode}: {fehler.Result}");
        return ausgabe.Trim();
    }

    /// <summary>Der [Code]-Teil der Installer: Common plus die gemeinsamen Bausteine aus HaelpMiGemeinsam.iss.inc.</summary>
    private static string InnoCode() => Skript("HaelpMiCommon.iss.inc") + "\n" + Skript("HaelpMiGemeinsam.iss.inc");

    private static string Skript(string name) => File.ReadAllText(Path.Combine(InstallerOrdner, name)).ReplaceLineEndings("\n");

    private static string Prozedur(string code, string name, string art = "procedure")
    {
        var start = code.IndexOf($"{art} {name}(", StringComparison.Ordinal);
        Assert.True(start >= 0, $"{name} fehlt in HaelpMiCommon.iss.inc.");
        var ende = code.IndexOf("\nend;", start, StringComparison.Ordinal);
        Assert.True(ende > start, $"Ende von {name} (Zeile \"end;\") nicht gefunden.");
        return code[start..ende];
    }

    private static string BeforeInstallVon(RunEintrag eintrag)
    {
        var treffer = Regex.Match(eintrag.Zeile, @"BeforeInstall:\s*(\w+)");
        Assert.True(treffer.Success, $"{eintrag.Datei}:{eintrag.Nummer} hat kein BeforeInstall: {eintrag.Zeile}");
        return treffer.Groups[1].Value;
    }

    /// <summary>Namen der parameterlosen Prozeduraufrufe „Name();“ im Rumpf, die im Skript als procedure definiert sind.</summary>
    private static IEnumerable<string> AufgerufeneProzeduren(string rumpf)
    {
        var code = InnoCode();
        return Regex.Matches(rumpf, @"\b(\w+)\(\);")
            .Select(m => m.Groups[1].Value)
            .Distinct(StringComparer.Ordinal)
            .Where(name => code.Contains($"procedure {name}(", StringComparison.Ordinal));
    }

    private readonly record struct RunEintrag(string Datei, int Nummer, string Zeile);

    private static IEnumerable<RunEintrag> RunEintraege()
    {
        foreach (var datei in Directory.EnumerateFiles(InstallerOrdner).Where(IstInnoSkript).Order(StringComparer.Ordinal))
        {
            var imRun = false;
            var zeilen = File.ReadAllLines(datei);
            for (var i = 0; i < zeilen.Length; i++)
            {
                var zeile = zeilen[i].Trim();
                if (zeile.StartsWith('[') && zeile.EndsWith(']'))
                {
                    imRun = zeile.Equals("[Run]", StringComparison.OrdinalIgnoreCase);
                    continue;
                }

                if (imRun && zeile.StartsWith("Filename:", StringComparison.OrdinalIgnoreCase))
                {
                    yield return new RunEintrag(Path.GetFileName(datei), i + 1, zeile);
                }
            }
        }
    }

    private static string FilenameVon(string zeile)
    {
        var wert = zeile["Filename:".Length..];
        var semikolon = wert.IndexOf(';');
        return semikolon < 0 ? wert : wert[..semikolon];
    }

    private static bool IstInnoSkript(string pfad) =>
        pfad.EndsWith(".iss", StringComparison.OrdinalIgnoreCase) || pfad.EndsWith(".iss.inc", StringComparison.OrdinalIgnoreCase);

    /// <summary>Inno Setup schreibt die Kommandozeile ins Setup-Log: Der stille Admin-Lauf darf das Passwort nie dort übergeben (#340).</summary>
    [Fact]
    public void AdminInstaller_LiestDasPasswortAusDateiUndSkripteUebergebenEsNichtPerKommandozeile()
    {
        var wurzel = FindRepoRoot();
        var common = File.ReadAllText(Path.Combine(InstallerOrdner, "HaelpMiCommon.iss.inc"));
        Assert.Contains("PASSWORTDATEI", common);
        Assert.Contains("WizardForm.PasswordEdit.Text", common);

        var aufrufer = new[] { "ci", "tests/HaelpMi.E2E.Tests" }
            .SelectMany(o => Directory.EnumerateFiles(Path.Combine(wurzel, o), "*.*", SearchOption.AllDirectories))
            .Where(f => f.EndsWith(".ps1") || f.EndsWith(".cs"))
            .Where(f => !f.EndsWith("installer-baudaten-pruefen.ps1")) // Wegwerf-Passwort des Prüf-Installers, kein Kundenlauf
            .Where(f => !f.EndsWith("InstallerSkriptTests.cs"))
            .Where(f => File.ReadAllText(f).Contains("/PASSWORD=", StringComparison.Ordinal))
            .Select(f => Path.GetRelativePath(wurzel, f))
            .ToList();
        Assert.True(aufrufer.Count == 0, "Diese Dateien übergeben das Passwort per /PASSWORD= (landet im Setup-Log): " + string.Join(", ", aufrufer));
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "HaelpMi.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("HaelpMi.sln nicht gefunden - Test muss im Repo-Checkout laufen.");
    }
}
