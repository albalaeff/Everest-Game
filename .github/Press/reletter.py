"""One-off replacement in the original shaped shop atlas. Retain each sign's ink box."""
from html import unescape
import re
from wayfinding import ROOT, lettering

atlas = ROOT / "textures/kt_signs.svg"
lines = atlas.read_text().splitlines()
jobs = [
    ("PHARMACY", "Overpass", 819,64,350,60), ("PHARMACY", "Overpass",128,204,210,38),
    ("CITY PHOTO", "ArchivoBlack",590,47,710,62), ("PHOTO", "ArchivoBlack",128,51,216,60),
    ("2","Mukta",82,75,29,34), ("Summit","Mukta",370,49,290,60),
    ("2","Mukta",82,75,27,34), ("SUMMIT","Mukta",128,160,208,66),
    ("& TOURS","Khand",128,146,200,47), ("SERVICE","Overpass",128,146,200,48),
    ("AIR","ArchivoBlack",128,68,178,80)]
for n, (words, face, x, y, w, h) in zip([i for i,s in enumerate(lines) if "/ inter -->" in s], jobs, strict=True):
    assert unescape(lines[n][5:].split(" / ")[0]) == words
    fill = re.search(r'fill="(#[0-9a-fA-F]+)"', lines[n+1]).group(1)
    lines[n] = lines[n].replace("/ inter", "/ "+face.lower())
    lines[n+1] = lettering(words,face,x,y,w,h,fill,0.025)
atlas.write_text("\n".join(lines)+"\n", encoding="utf-8", newline="\n")
