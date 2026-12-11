import sys, cairosvg
sys.path.insert(0, sys.argv[1])
from icons import ICONS
cols = 7
names = list(ICONS)
rows = (len(names) + cols - 1) // cols
cell = 90
svg = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{cols*cell}" height="{rows*cell}">',
       f'<rect width="100%" height="100%" fill="#1E1F22"/>']
for i, n in enumerate(names):
    x, y = (i % cols) * cell, (i // cols) * cell
    svg.append(f'<g transform="translate({x+21},{y+8}) scale(2)"><path d="{ICONS[n]}" fill="none" stroke="#F2F2F2" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"/></g>')
    svg.append(f'<text x="{x+45}" y="{y+82}" fill="#9a9a9a" font-size="11" text-anchor="middle" font-family="sans-serif">{n}</text>')
svg.append('</svg>')
cairosvg.svg2png(bytestring="\n".join(svg).encode(), write_to=sys.argv[2])
