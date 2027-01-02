#!/usr/bin/env python3
"""Falha se alguma imagem de marca nao for PNG RGBA (bug 0.13.1: PNG RGB
sem alfa dentro do .ico 32bpp foi rejeitado pelo decodificador do Windows
e o ZEUS fechava na abertura)."""
import io, struct, sys
from PIL import Image
paths = ['src/ZeusAudioControl/ZEUS-Logo.png'] + [
    f'src/ZeusAudioControl/Assets/logo-{c}.png'
    for c in ['vermelho', 'roxo', 'amarelo', 'azul', 'verde']]
bad = []
for p in paths:
    im = Image.open(p); im.load()
    if im.format != 'PNG' or im.mode != 'RGBA': bad.append(f'{p}: {im.format}/{im.mode}')
ico = open('src/ZeusAudioControl/Zeus.ico', 'rb').read()
count = struct.unpack('<H', ico[4:6])[0]
for i in range(count):
    w, h, _, _, _, bpp, size, off = struct.unpack('<BBBBHHII', ico[6+i*16:22+i*16])
    im = Image.open(io.BytesIO(ico[off:off+size])); im.load()
    if bpp != 32 or im.mode != 'RGBA': bad.append(f'Zeus.ico {w}x{h}: bpp={bpp} {im.mode}')
if bad:
    print('IMAGENS DE MARCA INVALIDAS:'); [print(' ', b) for b in bad]; sys.exit(1)
print(f'brand images ok: {len(paths)} logos RGBA + ico {count} tamanhos RGBA')
