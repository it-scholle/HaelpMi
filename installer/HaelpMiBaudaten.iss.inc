; Geheime und öffentliche Schlüssel der Kundengruppe sowie das Passwort des Admin-Installers. Der Install-Creator legt sie
; nur für die Dauer des Kompilierens als Dateien ab und nennt den Ordner mit "ISCC /DBaudaten=<Ordner>" (Baudaten.cs).
; Ein Passwort oder Schlüssel als Argument wäre für jedes Programm auf dem Rechner lesbar.
;
; Schlüssel stehen nur unter [Files]: Nur das verschlüsselt Inno. "dontcopy" legt sie in den Installer, ohne sie zu
; installieren; die Installation liest sie mit ExtractTemporaryFile. Inhalt der Dateien: docs/wissen/installer-schluessel.md.
;
; Ohne /DBaudaten (manuelles ISCC, E2E) entsteht nur ein Test-Installer ohne Schlüssel. Beim Admin-Installer muss das
; Weglassen des Passworts mit /DTestOhnePasswort ausdrücklich verlangt werden.

#ifdef InstallerPassword
  #error /DInstallerPassword gibt es nicht mehr: Das Passwort darf nicht auf die Kommandozeile. Bitte über den Install-Creator bauen.
#endif

#ifdef Baudaten
  #ifdef TestOhnePasswort
    #error /DTestOhnePasswort und /DBaudaten schließen sich aus: Ein Installer mit Schlüsseln braucht ein Passwort.
  #endif
#else
  #if IsTestInstaller != "true"
    #error Kunden-Installer (IsTestInstaller=false) ohne /DBaudaten: bitte über den Install-Creator bauen.
  #endif
#endif

#ifdef HaelpMiAdminInstall
  #ifdef Baudaten
    ; Erst ab 6.4 verschlüsselt Inno mit XChaCha20 und leitet den Schlüssel mit PBKDF2 aus dem Passwort ab.
    #if Ver < EncodeVer(6, 4, 0)
      #error Für den Admin-Installer ist Inno Setup 6.4 oder neuer nötig. Bitte Inno Setup aktualisieren.
    #endif
    #define PasswortPfad AddBackslash(Baudaten) + "passwort.txt"
    #define PasswortHandle FileOpen(PasswortPfad)
    #if !PasswortHandle
      #error passwort.txt fehlt im Ordner aus /DBaudaten: bitte über den Install-Creator bauen.
    #endif
    #define AdminPasswort Trim(FileRead(PasswortHandle))
    #expr FileClose(PasswortHandle)
    #if Len(AdminPasswort) < 20
      #error Das Passwort in passwort.txt ist zu kurz: bitte über den Install-Creator bauen.
    #endif
  #else
    #ifndef TestOhnePasswort
      #error Admin-Installer ohne Passwort: bitte über den Install-Creator bauen. Nur für Tests ohne Schlüssel: /DTestOhnePasswort
    #endif
  #endif
#endif

#ifdef AdminPasswort
[Setup]
Password={#AdminPasswort}
; Ohne Encryption prüft Inno das Passwort nur, der Beitrittsschlüssel Admin läge lesbar in der Datei.
Encryption=yes
#endif

#ifdef Baudaten
[Files]
Source: "{#Baudaten}\kundenwurzel.cer"; Flags: dontcopy
Source: "{#Baudaten}\vertrauensliste.bin"; Flags: dontcopy
Source: "{#Baudaten}\beitritt-user.cer"; Flags: dontcopy
Source: "{#Baudaten}\beitritt-user.p8"; Flags: dontcopy
#ifdef HaelpMiAdminInstall
Source: "{#Baudaten}\beitritt-admin.cer"; Flags: dontcopy
Source: "{#Baudaten}\beitritt-admin.p8"; Flags: dontcopy
#endif
#endif
