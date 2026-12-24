"""Schneidet die Bildschirmfotos für die bebilderte PDF zu (nur Standardbibliothek).

Leere senkrechte und waagrechte Streifen werden herausgenommen, damit die Schrift größer gedruckt werden kann.

Aufruf aus dem Repo-Wurzelordner: python3 -I ci/admin-pdf/zuschnitt.py
Die Originale bleiben unverändert. Abgedeckt wird nur der Name im Anbieter-Kontakt.
"""

import struct
import zlib
from pathlib import Path

QUELLE = Path("docs/handbuch/bilder/admin")
ZIEL = QUELLE / "pdf"
KANAELE = {2: 3, 6: 4}

# Name: (Ausschnitt links, oben, rechts, unten), abzudeckende Flächen (Rechteck, Farbe)
BILDER: dict[str, tuple[str, tuple[int, int, int, int], list]] = {
    # Zielname: (Originalbild, Ausschnitt links/oben/rechts/unten, abzudeckende Flächen)
    "01-kopf": ("01-dashboard-gesamt", (8, 36, 430, 122), []),
    "02a-felder": ("02a-alarmprofil-hilfe-am-empfang", (8, 124, 1432, 312), []),
    "02a-zuordnung": ("02a-alarmprofil-hilfe-am-empfang", (8, 320, 1432, 776), []),
    "03b-gruppe": ("03b-gruppe-empfang", (8, 86, 1432, 546), []),
    "04-liste": ("04-geraete-updates-normal", (8, 366, 1432, 732), []),
    "05a-verteilung": ("05a-verteilung-laeuft", (8, 268, 1432, 728), []),
    "05c-fehler": ("05c-verteilung-fehler-loesung", (438, 295, 1001, 646), []),
    "05d-eigener-pc": ("05d-eigener-pc-wird-aktualisiert", (8, 268, 1432, 728), []),
    "06-aenderungen": ("06-aenderungen", (24, 130, 880, 500), []),
    "07b-einlesen": ("07b-update-einlesen-geprueft", (231, 60, 1209, 388), []),
    "08b-verifizieren": ("08b-verifizieren-beim-admin", (376, 60, 1064, 603), []),
    "09a-alarm": ("09a-alarmfenster-empfaenger", (260, 60, 1180, 661), []),
    "09b-alarm": ("09b-alarmfenster-eine-person-unterwegs", (260, 60, 1180, 661), []),
    "09d-menue": ("09d-tray-menue", (690, 560, 1420, 798), []),
    "10a-ablauf": ("10a-lizenz-laeuft-ab", (8, 36, 1432, 100), [((22, 68, 320, 85), (25, 80))]),
    "10c-plaetze": ("10c-lizenzkontingent-geraeteliste", (8, 450, 1432, 600), []),
    "11-ueber": ("11-ueber-haelpmi", (347, 60, 1093, 440), []),
    "12-einstellungen": ("12-konfiguration-am-pc", (8, 36, 1432, 640), []),
}


# Zielname: herauszunehmende Streifen in Koordinaten des Originals, (Spalten von-bis, Zeilen von-bis)
STREIFEN: dict[str, tuple[list[tuple[int, int]], list[tuple[int, int]]]] = {
    "02a-felder": ([(345, 660), (1215, 1290)], [(231, 250)]),
    "02a-zuordnung": ([(700, 940), (1125, 1400)], []),
    "03b-gruppe": ([(610, 1390)], []),
    "04-liste": ([(248, 840)], []),
    "05a-verteilung": ([(248, 840)], []),
    "05d-eigener-pc": ([(248, 840)], []),
    "10a-ablauf": ([(440, 1270)], []),
    "10c-plaetze": ([(248, 840)], []),
}


def lesen(pfad: Path) -> tuple[int, int, int, list[bytearray]]:
    daten = pfad.read_bytes()
    pos, idat = 8, b""
    while pos < len(daten):
        laenge, typ = struct.unpack(">I4s", daten[pos : pos + 8])
        block = daten[pos + 8 : pos + 8 + laenge]
        if typ == b"IHDR":
            breite, hoehe, tiefe, farbtyp, _, _, verschachtelt = struct.unpack(">IIBBBBB", block)
            if tiefe != 8 or farbtyp not in KANAELE or verschachtelt:
                raise ValueError(f"{pfad}: PNG-Format nicht unterstützt")
        elif typ == b"IDAT":
            idat += block
        pos += 12 + laenge
    n = KANAELE[farbtyp]
    roh, schritt = zlib.decompress(idat), breite * n
    zeilen, vorher = [], bytearray(schritt)
    for y in range(hoehe):
        start = y * (schritt + 1)
        filter_, zeile = roh[start], bytearray(roh[start + 1 : start + 1 + schritt])
        for i in range(schritt):
            a = zeile[i - n] if i >= n else 0
            b, c = vorher[i], vorher[i - n] if i >= n else 0
            if filter_ == 1:
                wert = a
            elif filter_ == 2:
                wert = b
            elif filter_ == 3:
                wert = (a + b) // 2
            elif filter_ == 4:
                p = a + b - c
                wert = min((abs(p - a), 0, a), (abs(p - b), 1, b), (abs(p - c), 2, c))[2]
            else:
                wert = 0
            zeile[i] = (zeile[i] + wert) & 255
        zeilen.append(zeile)
        vorher = zeile
    return breite, hoehe, n, zeilen


def schreiben(pfad: Path, breite: int, n: int, zeilen: list[bytearray]) -> None:
    def block(typ: bytes, inhalt: bytes) -> bytes:
        return struct.pack(">I", len(inhalt)) + typ + inhalt + struct.pack(">I", zlib.crc32(typ + inhalt))

    farbtyp = {3: 2, 4: 6}[n]
    roh = b"".join(b"\0" + bytes(z) for z in zeilen)
    kopf = struct.pack(">IIBBBBB", breite, len(zeilen), 8, farbtyp, 0, 0, 0)
    pfad.write_bytes(
        b"\x89PNG\r\n\x1a\n" + block(b"IHDR", kopf) + block(b"IDAT", zlib.compress(roh, 9)) + block(b"IEND", b"")
    )


def main() -> None:
    ZIEL.mkdir(exist_ok=True)
    for name, (original, (links, oben, rechts, unten), flaechen) in BILDER.items():
        breite, hoehe, n, zeilen = lesen(QUELLE / f"{original}.png")
        if rechts > breite or unten > hoehe:
            raise ValueError(f"{name}: Ausschnitt liegt außerhalb des Bildes ({breite}x{hoehe})")
        for (x1, y1, x2, y2), (fx, fy) in flaechen:
            farbe = bytes(zeilen[fy][fx * n : (fx + 1) * n])
            for y in range(y1, y2):
                zeilen[y][x1 * n : x2 * n] = farbe * (x2 - x1)
        spalten_weg, zeilen_weg = STREIFEN.get(name, ([], []))
        spalten = [x for x in range(links, rechts) if not any(a <= x < b for a, b in spalten_weg)]
        behalten = [y for y in range(oben, unten) if not any(a <= y < b for a, b in zeilen_weg)]
        ausschnitt = [bytearray(b"".join(zeilen[y][x * n : (x + 1) * n] for x in spalten)) for y in behalten]
        schreiben(ZIEL / f"{name}.png", len(spalten), n, ausschnitt)


if __name__ == "__main__":
    main()
