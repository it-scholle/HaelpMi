#!/usr/bin/env python3
"""Prüft, dass die Lizenztexte Dritter in die Installer gehören und aktuell sind (#396).

Immer: THIRD-PARTY-NOTICES und installer/lizenzen/THIRD-PARTY-NOTICES-dotnet.txt sind da und nicht leer; die Skripte
des Admin-/User-Installers (HaelpMiCommon.iss.inc) und des Update-Installers (HaelpMi-Update.iss) installieren beide nach
{app}\\Lizenzen.
Mit --payload <ordner> (nach dem Veröffentlichen der Programme): die Hinweisdatei der .NET-Laufzeit im Repo ist
die des Laufzeitpakets, das tatsächlich in der Nutzlast steckt. Weicht sie ab, die Datei aus dem Laufzeitpaket
(NuGet-Ordner, Datei THIRD-PARTY-NOTICES.TXT) nach installer/lizenzen/THIRD-PARTY-NOTICES-dotnet.txt kopieren.
"""
import argparse
import glob
import os
import re
import sys

repo = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
DOTNET_DATEI = os.path.join(repo, "installer", "lizenzen", "THIRD-PARTY-NOTICES-dotnet.txt")
SKRIPTE = {
    "installer/HaelpMiCommon.iss.inc": [
        r'Source:\s*"\.\.\\THIRD-PARTY-NOTICES";\s*DestDir:\s*"\{app\}\\Lizenzen"',
        r'Source:\s*"lizenzen\\THIRD-PARTY-NOTICES-dotnet\.txt";\s*DestDir:\s*"\{app\}\\Lizenzen"',
    ],
    "installer/HaelpMi-Update.iss": [
        r'Source:\s*"\.\.\\THIRD-PARTY-NOTICES";\s*DestDir:\s*"\{app\}\\Lizenzen"',
        r'Source:\s*"lizenzen\\THIRD-PARTY-NOTICES-dotnet\.txt";\s*DestDir:\s*"\{app\}\\Lizenzen"',
    ],
}
fehler = []


def lies(pfad):
    with open(pfad, encoding="utf-8") as f:
        return f.read()


def normal(text):
    return text.replace("\r\n", "\n").lstrip("﻿").strip()


for datei in (os.path.join(repo, "THIRD-PARTY-NOTICES"), DOTNET_DATEI):
    if not os.path.isfile(datei) or os.path.getsize(datei) < 1000:
        fehler.append(f"{os.path.relpath(datei, repo)} fehlt oder ist (fast) leer")

for skript, muster in SKRIPTE.items():
    text = lies(os.path.join(repo, skript))
    # Auskommentierte Zeilen zählen nicht.
    zeilen = "\n".join(z for z in text.splitlines() if not z.lstrip().startswith(";"))
    for m in muster:
        if not re.search(m, zeilen):
            fehler.append(f"{skript}: kein [Files]-Eintrag nach {{app}}\\Lizenzen für /{m}/")

parser = argparse.ArgumentParser()
parser.add_argument("--payload")
args = parser.parse_args()
if args.payload:
    deps = glob.glob(os.path.join(args.payload, "HaelpMi.Agent.deps.json"))
    treffer = re.search(r"runtimepack\.Microsoft\.NETCore\.App\.Runtime\.win-x64/([0-9][0-9A-Za-z.\-]*)", lies(deps[0])) if deps else None
    if not treffer:
        fehler.append("Laufzeitversion in der Nutzlast nicht ermittelt (HaelpMi.Agent.deps.json ohne runtimepack-Eintrag)")
    else:
        version = treffer.group(1)
        nuget = os.environ.get("NUGET_PACKAGES") or os.path.expanduser("~/.nuget/packages")
        paket = os.path.join(nuget, "microsoft.netcore.app.runtime.win-x64", version, "THIRD-PARTY-NOTICES.TXT")
        if not os.path.isfile(paket):
            fehler.append(f"Hinweisdatei des Laufzeitpakets {version} nicht gefunden: {paket}")
        elif normal(lies(paket)) != normal(lies(DOTNET_DATEI)):
            fehler.append(f"installer/lizenzen/THIRD-PARTY-NOTICES-dotnet.txt weicht von der Hinweisdatei der Laufzeit {version} ab: "
                          f"die Laufzeit wurde aktualisiert und die Hinweisdatei hat sich geändert (Text muss mitgeliefert werden). "
                          f"Beheben: cp {paket} installer/lizenzen/THIRD-PARTY-NOTICES-dotnet.txt, danach die Laufzeitversion "
                          f"in THIRD-PARTY-NOTICES und docs/wissen/drittsoftware-lizenzen.md nachtragen")
        else:
            print(f"OK: Hinweisdatei der .NET-Laufzeit {version} stimmt mit installer/lizenzen überein")

if fehler:
    for f in fehler:
        print("FEHLER:", f)
    sys.exit(1)
print("OK: Lizenztexte sind in Installer-Skripten eingebunden")
