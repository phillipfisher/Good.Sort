"""Readable headless proof previews of the exact packaged starting boards; not app screenshots."""
from PIL import Image,ImageDraw,ImageFont
from math import cos,sin,pi
from content import *
OUT=ROOT/'design'/'puzzle-previews'
THEME=parse((CONTENT/'toy-box.theme.json').read_bytes())
INK='#263B50'
def font(n):
    try:return ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf',n)
    except OSError:return ImageFont.load_default()
def glyph(d,shape,x,y,r,fill,outline=None):
    box=(x-r,y-r,x+r,y+r)
    if shape=='circle':d.ellipse(box,fill,outline,width=2)
    elif shape=='oval':d.ellipse((x-r,y-r*.65,x+r,y+r*.65),fill,outline,width=2)
    elif shape=='square':d.rounded_rectangle(box,radius=2,fill=fill,outline=outline,width=2)
    elif shape=='diamond':d.polygon([(x,y-r),(x+r,y),(x,y+r),(x-r,y)],fill,outline)
    elif shape=='triangle':d.polygon([(x,y-r),(x+r,y+r),(x-r,y+r)],fill,outline)
    elif shape=='hexagon':d.polygon([(x+r*cos(i*pi/3),y+r*sin(i*pi/3)) for i in range(6)],fill,outline)
    elif shape=='star':d.polygon([(x+(r if i%2==0 else r*.45)*cos(i*pi/5-pi/2),y+(r if i%2==0 else r*.45)*sin(i*pi/5-pi/2)) for i in range(10)],fill,outline)
    elif shape=='cross':
        t=r*.35;d.rectangle((x-t,y-r,x+t,y+r),fill);d.rectangle((x-r,y-t,x+r,y+t),fill)
    elif shape=='heart':
        d.polygon([(x-r,y-r*.1),(x,y+r),(x+r,y-r*.1)],fill);d.ellipse((x-r,y-r,x,y+r*.05),fill);d.ellipse((x,y-r,x+r,y+r*.05),fill)
    elif shape=='crescent':
        d.polygon([(x+r*a,y+r*b) for a,b in [(0.70,-0.70),(0.27,-0.94),(-0.35,-0.94),(-0.80,-0.55),(-1,0),(-0.80,0.55),(-0.35,0.94),(0.27,0.94),(0.70,0.70),(0.12,0.65),(-0.18,0.38),(-0.28,0),(-0.18,-0.38),(0.12,-0.65)]],fill,outline)
def item(im,d,p,k,x,y,r):
    mode=p['mode'];kind=next(v for v in p['kinds'] if v['id']==k)
    if mode=='shelf':
        a=Image.open(ROOT/'design'/'sprites'/(kind['object']+'.png')).resize((int(r*2),int(r*2)),Image.Resampling.LANCZOS)
        im.paste(a,(int(x-r),int(y-r)),a);return
    color=THEME['colors'][kind['color']]
    if mode in ('shape','mixed'):
        glyph(d,kind['shape'],x,y,r,color,INK)
        if mode=='mixed':
            d.ellipse((x+r*.2,y+r*.2,x+r*1.03,y+r*1.03),'#FFFFFF',INK,width=1)
            glyph(d,THEME['colorSymbols'][kind['color']],x+r*.61,y+r*.61,r*.27,INK)
    elif mode=='color':
        d.ellipse((x-r,y-r,x+r,y+r),color,INK,width=1)
        glyph(d,THEME['colorSymbols'][kind['color']],x,y,r*.53,'#FFFFFF',INK)
    else:
        d.rounded_rectangle((x-r,y-r*.65,x+r,y+r*.65),radius=2,fill=color,outline=INK,width=1)
        d.ellipse((x-7,y-7,x+7,y+7),'#FFFFFF')
        glyph(d,THEME['colorSymbols'][kind['color']],x,y,5,INK)
def panel(im,d,p,px,py,w=600,h=270):
    d.rounded_rectangle((px,py,px+w,py+h),radius=16,fill='#FFFFFF',outline='#D1D8DD',width=2)
    d.text((px+15,py+11),p['label'],font=font(19),fill=INK)
    d.text((px+w-15,py+14),f"{len(p['solution'])} proof moves",anchor='ra',font=font(14),fill='#4D6070')
    cs=p['containers']; mode=p['mode']
    if mode=='shape':
        source=cs[0]['items']; nx=min(16,len(source))
        for i,k in enumerate(source):item(im,d,p,k,px+25+(i%nx)*34,py+58+(i//nx)*35,13)
        positions=cs[1:]; bw=(w-26)/len(positions)
        for i,c in enumerate(positions):
            x=px+13+bw*i;d.rounded_rectangle((x+4,py+133,x+bw-4,py+h-15),10,fill='#F3F6F5',outline=INK)
            glyph(d,c['target']['value'],x+bw/2,py+157,13,INK)
            d.text((x+bw/2,py+213),str(c['capacity'])+' slots',anchor='mm',font=font(12),fill=INK)
        return
    bw=(w-26)/len(cs);maxcap=max(c['capacity'] for c in cs)
    rr=min(19,bw*.36,(166-12)/maxcap/2-2)
    for i,c in enumerate(cs):
        x=px+13+bw*i;cx=x+bw/2;top=py+64;bottom=py+h-40
        d.rounded_rectangle((x+4,top,x+bw-4,bottom),radius=10,fill='#F2F5F9',outline='#536779',width=2)
        for idx,k in enumerate(c['items']):
            y=bottom-5-rr-idx*((bottom-top-10-2*rr)/max(1,maxcap-1))
            item(im,d,p,k,cx,y,rr)
        if c['target']:
            tar=c['target']; val=tar['value']
            if tar['attribute']=='shape':
                glyph(d,val,cx,py+47,10,INK)
            else:
                d.ellipse((cx-12,py+35,cx+12,py+59),THEME['colors'][val],INK)
                glyph(d,THEME['colorSymbols'][val],cx,py+47,6,'#FFFFFF',INK)
        if c['role']=='buffer':d.text((cx,bottom+14),'buffer',anchor='mm',font=font(12),fill=INK)
        else:d.text((cx,bottom+14),f"{len(c['items'])}/{c['capacity']}",anchor='mm',font=font(12),fill=INK)
def main():
    OUT.mkdir(exist_ok=True)
    for mode in MODES:
        data=read_zip(CONTENT/f'starter-{mode}.goodsort');m=parse(data['manifest.json'])
        im=Image.new('RGB',(1240,1470),'#F6F2E9');d=ImageDraw.Draw(im)
        d.text((15,13),f'{mode.title()} Sort — exact starter puzzles (proof preview)',font=font(27),fill=INK)
        for i,e in enumerate(m['puzzles']):
            p=parse(data[e['path']]);panel(im,d,p,10+(i%2)*620,50+(i//2)*282)
        im.save(OUT/(mode+'.png'),optimize=True)
if __name__=='__main__':main()
