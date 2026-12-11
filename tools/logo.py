import cairosvg, io
from PIL import Image
svg = '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64" width="{s}" height="{s}">
<defs><linearGradient id="g" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#F29A55"/><stop offset="1" stop-color="#C2602A"/></linearGradient></defs>
<circle cx="32" cy="32" r="30" fill="url(#g)"/>
<circle cx="32" cy="32" r="25.5" fill="none" stroke="#FFFFFF" stroke-opacity="0.35" stroke-width="2"/>
<path d="M32 13 L43 30 L35.5 49 L28.5 49 L21 30 Z" fill="#FFFFFF"/>
<path d="M32 30 L32 41" stroke="#D2733A" stroke-width="2.6" stroke-linecap="round"/>
<circle cx="32" cy="29" r="3.2" fill="#D2733A"/>
</svg>'''
imgs = []
for s in [16,20,24,32,40,48,64,128,256]:
    png = cairosvg.svg2png(bytestring=svg.format(s=s).encode())
    imgs.append(Image.open(io.BytesIO(png)).convert("RGBA"))
imgs[-1].save("/home/claude/penny/src/Penny/Assets/penny.ico", sizes=[(i.width,i.height) for i in imgs], append_images=imgs[:-1])
imgs[-1].save("/home/claude/penny/src/Penny/Assets/penny.png")
imgs[-1].save("/home/claude/tools/logo_preview.png")
