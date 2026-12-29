#!/usr/bin/env python3
"""Makes the soldier textures in Assets/Tidewall/Art/Soldiers from Microsoft Rocketbox originals.

Usage: prepare-soldiers.py <folder with the .tga files> <output folder>
Paints out flags, unit patches, ranks, names and a phone label, then shrinks everything (needs macOS sips).
"""
import os, subprocess, sys, tempfile

source, out = sys.argv[1], sys.argv[2]
# In 1024-pixel coordinates from the top left. Copy: (x0, y0, x1, y1, from x, from y). Blank: (x0, y0, x1, y1).
COPY = {
    'sm004_body_color_acu': [(140, 506, 222, 612, 62, 500), (798, 510, 888, 612, 888, 500)],
    'sm005_body_color_acu': [(136, 536, 214, 642, 58, 640), (810, 536, 898, 654, 900, 600)],
    'sm004_helmet_color_acu': [(620, 560, 686, 604, 520, 470)],
    'sm005_helmet_color_acu': [(620, 560, 686, 604, 520, 470)],
}
BLANK = {
    'sm004_body_color_acu': [(488, 366, 534, 379), (571, 959, 595, 983)],
    'sm005_body_color_acu': [(488, 368, 536, 381), (571, 952, 595, 976)],
    'sm004_equipment_color_acu': [(425, 74, 435, 108)],
}
SIZE = {'body_color_acu': 1024, 'body_normal': 1024, 'head_color': 1024, 'helmet_color_acu': 1024}

for name in sorted(f[:-4] for f in os.listdir(source) if f.endswith('.tga')):
    data = bytearray(open(f'{source}/{name}.tga', 'rb').read())
    w, h = data[12] | data[13] << 8, data[14] | data[15] << 8
    assert data[2] == 2 and data[16] == 24 and not data[17] & 0x20, name
    def at(x, y): return 18 + ((h - 1 - y) * w + x) * 3
    k = 2
    old = bytes(data)
    for x0, y0, x1, y1, fx, fy in COPY.get(name, []):
        x0, y0, x1, y1, fx, fy = (v * k for v in (x0, y0, x1, y1, fx, fy))
        for y in range(y0, y1):
            for x in range(x0, x1):
                edge = min(1, min(x - x0, x1 - 1 - x, y - y0, y1 - 1 - y) / 12)
                a, b = at(x, y), at(fx + x - x0, fy + y - y0)
                for c in range(3): data[a + c] = int(old[a + c] * (1 - edge) + old[b + c] * edge)
    for x0, y0, x1, y1 in BLANK.get(name, []):
        x0, y0, x1, y1 = (v * k for v in (x0, y0, x1, y1))
        base = at(x0, y0)
        for y in range(y0, y1):
            for x in range(x0, x1): data[at(x, y):at(x, y) + 3] = old[base:base + 3]
    size = next((s for end, s in SIZE.items() if name.endswith(end)), 512)
    short = name.replace('_acu', '').replace('_color', '_diff').replace('_normal', '_nor')
    with tempfile.TemporaryDirectory() as t:
        open(f'{t}/a.tga', 'wb').write(data)
        subprocess.run(['sips', '-s', 'format', 'jpeg', '-s', 'formatOptions', '92', '-Z', str(size), f'{t}/a.tga', '--out', f'{out}/{short}.jpg'], check=True, stdout=subprocess.DEVNULL)
