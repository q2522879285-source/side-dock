from PIL import Image, ImageDraw
from pathlib import Path
d=Path(__file__).resolve().parent
n=512
img=Image.new('RGBA',(n,n));mask=Image.new('L',(n,n));md=ImageDraw.Draw(mask)
md.rounded_rectangle((34,34,478,478),101,fill=255)
surface=Image.new('RGBA',(n,n));draw=ImageDraw.Draw(surface)
for y in range(n):
    t=y/n
    draw.line((0,y,n,y),fill=(round(42-18*t),round(47-19*t),round(52-19*t),255))
img.paste(surface,(0,0),mask)
g=ImageDraw.Draw(img,'RGBA')
g.rounded_rectangle((36,36,476,476),99,outline=(115,129,132,148),width=6)
g.arc((119,126,382,389),154,316,fill=(120,188,179,255),width=22)
g.ellipse((111,286,143,318),fill=(120,188,179,255))
g.rounded_rectangle((239,209,388,283),37,fill=(219,241,233,255))
g.ellipse((199,288,268,357),fill=(116,180,171,255))
img.save(d/'SideDock.png')
img.save(d/'SideDock.ico',sizes=[(16,16),(20,20),(24,24),(32,32),(48,48),(64,64),(128,128),(256,256)])
