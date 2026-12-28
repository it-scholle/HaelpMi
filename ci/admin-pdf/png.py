"""PNG lesen und schreiben, nur Standardbibliothek (für beschriften.py)."""

import struct
import zlib
from pathlib import Path

KANAELE = {2: 3, 6: 4}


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
