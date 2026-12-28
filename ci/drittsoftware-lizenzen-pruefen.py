#!/usr/bin/env python3
"""Prüft die NuGet-Pakete aller Projekte gegen ci/drittsoftware-erlaubnisliste.txt.

Voraussetzung: dotnet restore ist gelaufen (obj/project.assets.json) und das NuGet-Paketverzeichnis ist gefüllt.
Rot bei: Paket fehlt in der Erlaubnisliste, Lizenz im Paket weicht von der Liste ab, Lizenz enthält ein
Verbotswort (GPL, NonCommercial ...), ausgeliefertes Paket fehlt in THIRD-PARTY-NOTICES.
"""
import glob
import json
import os
import re
import sys

repo = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
paketordner = os.environ.get("NUGET_PACKAGES") or os.path.expanduser("~/.nuget/packages")
VERBOTEN = re.compile(r"GPL|SSPL|BUSL|NonCommercial|(^|[-\W])NC([-\W]|$)|Proprietary|Commercial-Only|Elastic", re.I)


def lies_liste():
    erlaubt = {}
    with open(os.path.join(repo, "ci", "drittsoftware-erlaubnisliste.txt"), encoding="utf-8") as f:
        for zeile in f:
            zeile = zeile.split("#", 1)[0].strip()
            if zeile:
                name, lizenz = zeile.split(None, 1)
                erlaubt[name.lower()] = lizenz.strip()
    return erlaubt


def _json(datei):
    with open(datei, encoding="utf-8") as f:
        return json.load(f)


def pakete():
    """Liefert {(name, version): ausgeliefert} über alle Projekte; ausgeliefert = Paket kommt in einem Projekt unter src/ vor."""
    ergebnis = {}
    for datei in glob.glob(os.path.join(repo, "*", "*", "obj", "project.assets.json")):
        ausgeliefert = os.path.relpath(datei, repo).split(os.sep)[0] == "src"
        for ziel in _json(datei)["targets"].values():
            for schluessel, eintrag in ziel.items():
                if eintrag.get("type") == "package":
                    name, version = schluessel.split("/")
                    ergebnis[(name, version)] = ergebnis.get((name, version), False) or ausgeliefert
    return ergebnis


def lizenz_im_paket(name, version):
    nuspec = os.path.join(paketordner, name.lower(), version, name.lower() + ".nuspec")
    if not os.path.exists(nuspec):
        return None
    with open(nuspec, encoding="utf-8-sig") as f:
        text = f.read()
    ausdruck = re.search(r"<license type=\"expression\">([^<]*)</license>", text)
    if ausdruck:
        return ausdruck.group(1).strip()
    datei = re.search(r"<license type=\"file\">([^<]*)</license>", text)
    return "Datei:" + datei.group(1).strip() if datei else "keine"


def main():
    erlaubt = lies_liste()
    with open(os.path.join(repo, "THIRD-PARTY-NOTICES"), encoding="utf-8") as f:
        notices = f.read()
    fehler = []
    alle = pakete()
    if not alle:
        fehler.append("Keine project.assets.json gefunden: zuerst dotnet restore ausführen.")
    for (name, version), ausgeliefert in sorted(alle.items()):
        lizenz = lizenz_im_paket(name, version)
        soll = erlaubt.get(name.lower())
        if lizenz is None:
            fehler.append(f"{name} {version}: Paket nicht im NuGet-Verzeichnis ({paketordner}), Lizenz nicht prüfbar.")
        elif VERBOTEN.search(lizenz):
            fehler.append(f"{name} {version}: Lizenz '{lizenz}' enthält ein verbotenes Merkmal (kommerzielle Nutzung nicht gesichert).")
        elif soll is None:
            fehler.append(f"{name} {version} ({lizenz}): fehlt in ci/drittsoftware-erlaubnisliste.txt. Lizenz prüfen und in "
                          "docs/wissen/drittsoftware-lizenzen.md eintragen, dann in die Liste aufnehmen.")
        elif soll != lizenz:
            fehler.append(f"{name} {version}: Lizenz im Paket '{lizenz}', in der Liste '{soll}'. Neue Lizenz prüfen und beide Stellen anpassen.")
        if ausgeliefert and not re.search(r"^(Paket|Komponente): " + re.escape(name) + r"$", notices, re.M):
            fehler.append(f"{name} {version}: wird ausgeliefert, steht aber nicht in THIRD-PARTY-NOTICES.")
    for zeile in fehler:
        print("FEHLER: " + zeile)
    if fehler:
        return 1
    print(f"Lizenzprüfung: {len(alle)} NuGet-Pakete, alle in der Erlaubnisliste.")
    return 0


sys.exit(main())
