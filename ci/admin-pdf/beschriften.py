"""Zeichnet Rahmen, Nummern und Schilder auf die Bildschirmfotos (Ergebnis: SVG, Originale bleiben unverändert).

Aufruf aus dem Repo-Wurzelordner: python3 ci/admin-pdf/beschriften.py
Positionen stehen in beschriftung.json. „ausschnitt“, „spalten_weg“, „zeilen_weg“ und „rahmen“ sind Koordinaten
im Originalbild (links, oben, rechts, unten); „schild“ ist die linke obere Ecke auf der Zeichenfläche,
also Ausschnitt nach dem Entfernen der Streifen plus „rand“ (links, oben, rechts, unten).
Statt „rahmen“ kann eine Marke mit „einschub“ (Nummer ab 0) auf ein eingesetztes Teilbild zeigen.
"""

import base64
import json
import re
import sys
import tempfile
from pathlib import Path
from xml.sax.saxutils import escape

sys.path.insert(0, str(Path(__file__).parent))
from png import lesen, schreiben  # noqa: E402

QUELLE = Path("docs/handbuch/bilder/admin")
ZIEL = QUELLE / "einrichtung"
DESIGN = Path("design/xaml/Design.xaml")
SCHRIFT = "'Segoe UI Variable Text','Segoe UI',sans-serif"


def farbe(name: str) -> str:
    return re.search(rf'<Color x:Key="{name}">(#[0-9A-Fa-f]{{6}})</Color>', DESIGN.read_text("utf-8-sig"))[1]


class Ausschnitt:
    """Bildteil ohne leere Streifen; rechnet Originalkoordinaten in Ausschnittkoordinaten um."""

    def __init__(self, teil: dict):
        breite, hoehe, n, zeilen = lesen(QUELLE / f"{teil['bild']}.png")
        links, oben, rechts, unten = teil["ausschnitt"]
        if rechts > breite or unten > hoehe:
            raise ValueError(f"{teil['bild']}: Ausschnitt liegt außerhalb des Bildes ({breite}x{hoehe})")

        def behalten(von: int, bis: int, weg: list) -> list[int]:
            return [i for i in range(von, bis) if not any(a <= i < b for a, b in weg)]

        self.spalten = behalten(links, rechts, teil.get("spalten_weg", []))
        self.zeilen = behalten(oben, unten, teil.get("zeilen_weg", []))
        pixel = [bytearray(b"".join(zeilen[y][x * n : (x + 1) * n] for x in self.spalten)) for y in self.zeilen]
        with tempfile.TemporaryDirectory() as ordner:
            datei = Path(ordner) / "teil.png"
            schreiben(datei, len(self.spalten), n, pixel)
            self.daten = base64.b64encode(datei.read_bytes()).decode()
        self.breite, self.hoehe = len(self.spalten), len(self.zeilen)

    def punkt(self, x: int, y: int) -> tuple[int, int]:
        return sum(s < x for s in self.spalten), sum(z < y for z in self.zeilen)

    def svg(self, x: float, y: float, zoom: float, rand: str) -> str:
        w, h = self.breite * zoom, self.hoehe * zoom
        return (
            f'<image x="{x}" y="{y}" width="{w}" height="{h}" href="data:image/png;base64,{self.daten}"/>'
            f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="none" stroke="{rand}" stroke-width="2"/>'
        )


def schildmasse(marke: dict, groesse: int) -> tuple[float, float]:
    # ohne Schriftmessung: mittlere Zeichenbreite von Segoe UI Semibold, großzügig gerundet
    laengste = max(len(z) for z in marke["text"])
    return laengste * groesse * 0.55 + groesse * 2.6, len(marke["text"]) * groesse * 1.25 + groesse * 0.7


def zeichne(seite: dict, akzent: str, linie: str) -> str:
    bild = Ausschnitt(seite)
    links, oben, rechts, unten = seite["rand"]
    breite, hoehe = links + bild.breite + rechts, oben + bild.hoehe + unten
    groesse = seite["schrift"]
    teile = [bild.svg(links, oben, 1, linie)]

    einschuebe = []
    for einschub in seite.get("einschuebe", []):
        stueck, (ex, ey), zoom = Ausschnitt(einschub), einschub["bei"], einschub["zoom"]
        teile.append(stueck.svg(ex, ey, zoom, linie))
        einschuebe.append((ex, ey, ex + stueck.breite * zoom, ey + stueck.hoehe * zoom))

    for marke in seite["marken"]:
        sx, sy = marke["schild"]
        sw, sh = schildmasse(marke, groesse)
        if sx < 0 or sy < 0 or sx + sw > breite or sy + sh > hoehe:
            raise ValueError(f"{seite['name']}: Schild „{marke['text'][0]}“ ragt aus der Zeichenfläche")
        if "einschub" in marke:
            x1, y1, x2, y2 = einschuebe[marke["einschub"]]
        else:
            x1, y1 = bild.punkt(*marke["rahmen"][:2])
            x2, y2 = bild.punkt(*marke["rahmen"][2:])
            x1, x2, y1, y2 = x1 + links, x2 + links, y1 + oben, y2 + oben
        # Pfeil von der Schildkante zum nächstgelegenen Punkt des Rahmens
        mx, my = sx + sw / 2, sy + sh / 2
        zx, zy = min(max(mx, x1), x2), min(max(my, y1), y2)
        ax, ay = min(max(zx, sx), sx + sw), min(max(zy, sy), sy + sh)
        teile.append(
            f'<rect x="{x1}" y="{y1}" width="{x2 - x1}" height="{y2 - y1}" rx="8" fill="none" '
            f'stroke="{akzent}" stroke-width="5"/>'
        )
        if (ax - zx) ** 2 + (ay - zy) ** 2 > 100:
            teile.append(
                f'<line x1="{ax}" y1="{ay}" x2="{zx}" y2="{zy}" stroke="{akzent}" stroke-width="5" '
                f'marker-end="url(#spitze)"/>'
            )
        teile.append(f'<rect x="{sx}" y="{sy}" width="{sw}" height="{sh}" rx="12" fill="{akzent}"/>')
        kreis = sx + groesse * 1.05
        teile.append(
            f'<circle cx="{kreis}" cy="{my}" r="{groesse * 0.68}" fill="white"/>'
            f'<text x="{kreis}" y="{my + groesse * 0.34}" text-anchor="middle" fill="{akzent}" '
            f'font-weight="700">{marke["nr"]}</text>'
        )
        for i, zeile in enumerate(marke["text"]):
            y = sy + groesse * 1.3 + i * groesse * 1.25
            teile.append(f'<text x="{sx + groesse * 2.1}" y="{y}" fill="white">{escape(zeile)}</text>')

    return (
        f'<svg xmlns="http://www.w3.org/2000/svg" width="{breite}" height="{hoehe}" viewBox="0 0 {breite} {hoehe}" '
        f'font-family="{SCHRIFT}" font-size="{groesse}" font-weight="600">'
        f'<defs><marker id="spitze" viewBox="0 0 10 10" refX="8" refY="5" markerWidth="4" markerHeight="4" '
        f'orient="auto"><path d="M0 0L10 5L0 10Z" fill="{akzent}"/></marker></defs>'
        + "".join(teile)
        + "</svg>\n"
    )


def main() -> None:
    seiten = json.loads(Path(__file__).with_name("beschriftung.json").read_text("utf-8"))
    akzent, linie = farbe("AccentColor"), farbe("HairlineColor")
    ZIEL.mkdir(exist_ok=True)
    for seite in seiten:
        (ZIEL / f"{seite['name']}.svg").write_text(zeichne(seite, akzent, linie), "utf-8", newline="\n")


if __name__ == "__main__":
    main()
