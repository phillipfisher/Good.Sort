"""Original authored geometric shelf art and cosmetic frames, reproducible Pillow sources."""
from PIL import Image, ImageDraw, ImageFont
from math import cos,sin,pi
from content import *
ART=ROOT/'design'
INK='#263B50'
def scaled_art(size,draw_fn):
    im=Image.new('RGBA',(size*3,size*3))
    # Coordinates are authored in 128-unit viewbox then scaled.
    d=ImageDraw.Draw(im)
    class D:
        def box(self,b): return tuple(round(v*size*3/128) for v in b)
        def ellipse(self,b,fill,outline=INK,w=3):d.ellipse(self.box(b),fill,outline,width=max(1,round(w*size*3/128)))
        def rectangle(self,b,fill,r=8,outline=INK,w=3):d.rounded_rectangle(self.box(b),radius=round(r*size*3/128),fill=fill,outline=outline,width=max(1,round(w*size*3/128)))
        def polygon(self,points,fill,outline=INK,w=3):
            pts=[self.box(p) for p in points];d.polygon(pts,fill)
            if outline:d.line(pts+[pts[0]],outline,width=max(1,round(w*size*3/128)),joint='curve')
        def line(self,points,fill=INK,w=4):d.line([self.box(p) for p in points],fill,width=max(1,round(w*size*3/128)),joint='curve')
    draw_fn(D())
    return im.resize((size,size),Image.Resampling.LANCZOS)
def object_art(k):
    def draw(d):
        if k=='apple':
            d.polygon([(64,43),(51,35),(36,35),(23,43),(16,58),(18,77),(28,97),(43,110),(57,109),(64,104),(73,110),(87,107),(101,93),(110,74),(110,56),(101,42),(88,35),(76,36)],'#ED5B67');d.line([(63,43),(68,19)],INK,6);d.ellipse((66,12,106,33),'#65BD86');d.ellipse((30,49,43,70),'#FFC2B9',None)
        elif k=='pear':
            d.ellipse((41,21,85,72),'#E7C44C');d.ellipse((20,49,106,113),'#E7C44C');d.line([(63,26),(69,12)],INK,5);d.ellipse((69,11,101,27),'#6FBE82');d.ellipse((36,64,48,84),'#FFF2A7',None)
        elif k=='leaf':
            d.polygon([(15,98),(23,46),(60,19),(111,14),(102,66),(73,99),(42,108)],'#68BE85');d.line([(26,105),(96,28)],INK,5);d.line([(51,78),(44,49)],INK,3);d.line([(67,58),(90,64)],INK,3)
        elif k=='ball':
            d.ellipse((15,15,113,113),'#65BDE7');d.line([(23,40),(47,55),(64,65),(88,57),(108,38)],INK,5);d.line([(22,88),(47,73),(64,65),(86,76),(108,93)],INK,5);d.ellipse((38,30,50,41),'#DDF7FF',None)
        elif k=='book':
            d.rectangle((19,18,109,110),'#876BD3',7);d.rectangle((31,23,105,102),'#FDF2CC',4);d.rectangle((29,18,99,93),'#AD93E9',6);d.line([(40,29),(40,81)],INK,3);d.line([(53,40),(88,40)],INK,4);d.line([(53,52),(80,52)],INK,3)
        elif k=='cup':
            d.ellipse((74,43,115,87),'#F6B84D');d.ellipse((82,53,105,77),(0,0,0,0),INK);d.rectangle((18,34,91,105),'#F6B84D',16);d.ellipse((18,23,91,47),'#FFF1CC');d.line([(33,58),(33,84)],'#FFF4D4',6)
        elif k=='boat':
            d.polygon([(15,81),(113,81),(94,108),(37,108)],'#E47C51');d.line([(63,16),(63,80)],INK,5);d.polygon([(57,19),(25,71),(57,71)],'#F7DC75');d.polygon([(68,28),(100,71),(68,71)],'#75C7E2')
        elif k=='kite':
            d.polygon([(64,12),(107,54),(64,90),(21,54)],'#EE668C');d.polygon([(64,12),(64,90),(21,54)],'#FFBE58');d.line([(21,54),(107,54)],INK,3);d.line([(64,90),(76,101),(61,115)],INK,4)
        elif k=='flower':
            for a in range(5):
                x=64+30*cos(2*pi*a/5-pi/2);y=57+30*sin(2*pi*a/5-pi/2)
                d.ellipse((x-21,y-21,x+21,y+21),'#F37BA9')
            d.ellipse((43,36,85,78),'#F8CE4C');d.line([(64,79),(64,113)],INK,5);d.ellipse((65,91,97,111),'#6CC18C')
        elif k=='shell':
            d.polygon([(17,62),(25,42),(43,24),(64,19),(85,24),(103,42),(111,62),(98,85),(79,108),(49,108),(30,85)],'#F4AB83')
            for x,y in [(23,51),(40,31),(64,24),(88,31),(105,51)]:d.line([(64,105),(x,y)],'#9C574F',3)
            d.rectangle((47,98,81,111),'#F9D6B9',5)
    return scaled_art(128,draw)
def frame_art(n):
    def draw(d):
        # Thin circular frame leaving a clear central circle radius 45.
        d.ellipse((5,5,123,123),None,'#24374E',5)
        d.ellipse((10,10,118,118),None,['#ED668B','#63C4AB','#E9AC46'][n],7)
        for i in range(8):
            a=i*pi/4;x=64+54*cos(a);y=64+54*sin(a)
            col=['#ED668B','#F4C14C','#5DBBE4','#81C990'][i%4]
            if n==0:d.ellipse((x-5,y-5,x+5,y+5),col,INK,1.2)
            elif n==1:d.polygon([(x,y-7),(x+7,y),(x,y+7),(x-7,y)],col,INK,1.2)
            else:d.rectangle((x-5,y-5,x+5,y+5),col,2,INK,1.2)
    return scaled_art(512,draw)

def main():
    for folder in ('sprites','frames'): (ART/folder).mkdir(exist_ok=True)
    sprites=[]
    for k in OBJECTS:
        path=ART/'sprites'/(k+'.png');object_art(k).save(path,optimize=True)
        sprites.append({'id':k,'file':path.name,'sha256':digest(path.read_bytes()),'bytes':path.stat().st_size})
    (ART/'sprites'/'sprites.json').write_bytes(canonical({'schemaVersion':1,'sprites':sprites}))
    frames=[]
    for n,(k,title,criterion) in enumerate([('first-sort','First Sort','first-authored'),('curious-sorter','Curious Sorter','three-modes'),('tidy-trails','Tidy Trails','ten-authored')]):
        path=ART/'frames'/(k+'.png');frame_art(n).save(path,optimize=True)
        frames.append({'id':k,'name':title,'file':path.name,'criterion':criterion,'sha256':digest(path.read_bytes()),'bytes':path.stat().st_size})
    (ART/'frames'/'frames.json').write_bytes(canonical({'schemaVersion':1,'frames':frames}))
    # Design sheet, not a shipping screenshot. Shows every generated sprite at size.
    sheet=Image.new('RGB',(1000,630),'#F6F2E9');d=ImageDraw.Draw(sheet)
    try: title=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf',30);label=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf',18)
    except OSError:title=label=ImageFont.load_default()
    d.text((32,20),'GOOD SORT  /  Toy Box artwork',font=title,fill=INK)
    for n,k in enumerate(OBJECTS):
        x=20+(n%5)*196;y=70+(n//5)*170
        d.rounded_rectangle((x,y,x+184,y+158),radius=18,fill='white')
        im=Image.open(ART/'sprites'/(k+'.png'));sheet.paste(im.resize((104,104)),(x+40,y+8),im.resize((104,104)))
        d.text((x+92,y+137),k.title(),anchor='mm',font=label,fill=INK)
    d.text((32,420),'Earned avatar frames',font=title,fill=INK)
    for n,fr in enumerate(frames):
        x=100+n*330; im=Image.open(ART/'frames'/fr['file']).resize((124,124))
        sheet.paste(im,(x,466),im);d.text((x+62,606),fr['name'],anchor='mm',font=label,fill=INK)
    sheet.save(ART/'toy-box-art-preview.png',optimize=True)
if __name__=='__main__': main()
