"""Build the gameplay flipbooks. Each frame uses hard pixel edges and a limited palette."""
from PIL import Image, ImageDraw
from math import sin, cos, pi, sqrt, atan2
from pathlib import Path
import random

root=Path(__file__).parent
tau=2*pi
ink='#22162e'; rim='#59356c'; violet='#9658ba'; lilac='#c392db'; ice='#f6e6f4'
ember=['#532840','#943c40','#bf5343','#e47948','#f9aa59','#ffe29a','#fff2cd']

def frame(kind,f,count):
    w=96
    im=Image.new('RGBA',(w,w)); d=ImageDraw.Draw(im)
    t=f/count; a=t*tau; x0=y0=47
    def oval(x,y,rx,ry,col,fill=False):
        box=(round(x-rx),round(y-ry),round(x+rx),round(y+ry))
        if fill: d.ellipse(box,fill=col)
        else: d.ellipse(box,outline=col)
    def pts(cx,cy,rx,ry,start,end,n):
        return [(round(cx+rx*cos(start+(end-start)*i/n)),round(cy+ry*sin(start+(end-start)*i/n))) for i in range(n+1)]
    if kind=='Sun':
        # Protostar, hot main sequence, cooler expanded envelope, collapsing white core.
        palettes=[
            ['442c39','794238','ac6144','ce8054','e29f6a','edbc89','f2d0aa'],
            ['3d4659','54667c','8593a3','a6b4c6','c3cfdb','d9dfe1','ece9d9'],
            ['542d3b','854139','a9533c','c66a46','da8053','e79764','efab7b'],
            ['555164','7e7b8b','a4a1ad','c3bfcb','d5d1d4','e0dcde','ede9df']]
        thermal=min(1,t/.28) if t<.35 else 1+min(1,(t-.35)/.28) if t<.78 else 2+min(1,(t-.78)/.13)
        k=min(2,int(thermal)); mix=thermal-k
        paint=[tuple(round(u+(v-u)*mix) for u,v in zip(bytes.fromhex(c),bytes.fromhex(e))) for c,e in zip(palettes[k],palettes[k+1])]
        r=7+12*min(1,t/.32)+10*max(0,min(1,(t-.42)/.36))
        if t>=.78:r=max(3,25*(1-(t-.78)/.17))
        if t>=.92:r=3
        if t<.91:
            # The diffuse outer corona and the chromospheric arches rotate with the surface.
            for extra,alpha in ((4,28),(2,54),(1,83)):
                oval(47,47,r+extra,r+extra,paint[3]+(alpha,),True)
            for j in range(9):
                angle=j*tau/9+.16*sin(a*2+j*.9)+a*.22
                loop=[]
                height=2+(j%3)*1.3+1.1*sin(a*3+j)
                for step in range(17):
                    u=step/16
                    theta=angle+u*.42
                    dist=r-.9+height*sin(pi*u)
                    loop.append((round(47+dist*cos(theta)),round(47+dist*sin(theta))))
                d.line(loop,fill=paint[4]+(177,),width=1)
                if j%3==1:d.line(loop[5:10],fill=paint[5]+(211,),width=1)
        for y in range(int(-r),int(r)+1):
            for x in range(int(-r),int(r)+1):
                v=(x*x+y*y)/(r*r)
                if v>1:continue
                z=sqrt(1-v); lat=y/r; lon=atan2(x/r,z)+a*2.6
                fil=sin(lon*9+lat*8+sin(lat*12+a))+0.6*cos(lon*4-lat*15)
                light=.26+.22*z+.10*fil+.085*sin(a*3+lat*10)+.09*sin(lon*18-lat*12)
                idx=max(0,min(6,int(2+light*4)))
                im.putpixel((47+x,47+y),paint[idx]+(255,))
        if .87<t<.98:
            k=(t-.87)/.11
            for j,c in enumerate([ember[2],ember[4],ember[6]]):oval(47,47,10+k*34-j,10+k*34-j,c)
        if t>.91:
            oval(47,47,3,3,ice,True);d.line((40,47,54,47),fill=ice)
    elif kind=='Horizon':
        # Project continuous annuli. The near side occludes the two lensed images.
        size=1 if t<.86 else max(.015,((1-t)/.14)**.84)
        palette=[(56,39,51),(84,50,54),(120,68,61),(165,92,68),(200,124,81),(236,163,101),(249,199,135),(255,226,168)]
        for sy in range(20,76):
            for sx in range(5,90):
                x=(sx-47)/size; y=(sy-47)/size
                X=.979*x-.202*y; Y=.202*x+.979*y
                r=sqrt(X*X+Y*Y)
                if r>40:continue
                color=(17,13,21) if r<14.2 else None
                if 13.35<r<14.4:color=(165,92,68)
                near=sqrt(X*X+((Y-1.55)/.175)**2)
                back=sqrt(X*X+(Y/(.54 if Y<0 else .46))**2)
                if near<39.9 and (r>13.7 or Y>2.6):
                    lane=3;rr=max(14.8,near)
                elif back<39.6 and r>=13.9:
                    lane=1 if Y<0 else 2
                    # Invert projected radius to sample the same texture at both limbs.
                    lo=max(14.3,abs(X));hi=39.6
                    for _ in range(6):
                        rr=(lo+hi)*.5
                        h=sqrt(max(0,1-(X/rr)**2))
                        if h*(14.3+(rr-14.3)*(.28 if lane==1 else .153))<abs(Y):lo=rr
                        else:hi=rr
                    rr=(lo+hi)*.5
                else:lane=0
                if lane:
                    k=atan2((1 if lane==3 else -1)*sqrt(max(0,1-(X/rr)**2)),X/rr)
                    ripple=sin(rr*1.64-3*k+a*(12-.15*rr))+.55*sin(rr*.76+k*5-a*9)
                    light=(.66-.008*X+.17*ripple)*(1-.021*(rr-15))
                    if lane==2:light*=.52
                    if rr<17:light+=.15
                    color=palette[min(7,max(0,int(light*8)))]
                if color:im.putpixel((sx,sy),(*color,255))
    elif kind=='Firewave':
        r=3+t*42
        for j in range(22):
            k=j*tau/22
            d.line(pts(47,47,r,r,k,k+.23,9),fill=ember[3+j%3],width=2)
            d.line(pts(47,47,max(1,r-2),max(1,r-2),k+.07,k+.18,5),fill=ember[6])
    elif kind=='Cut':
        # A single curved, scooped wound: the upper lip turns over a hollow, asymmetric blade belly.
        phases=[(.28,.38),(.73,.83),(1,1),(1,.95),(1,.82),(1,.58),(.94,.36),(.76,.18)]
        extent,fat=phases[f]; fat*=.63; N=40
        top=[];low=[];ridge=[];hollow=[];shine=[]
        for i in range(N+1):
            u=i/N; x=3+round(88*u*extent)
            base=55-19*u+8*sin(pi*u)-2*sin(2*pi*u)
            belly=(sin(pi*u)**.8)*(1.34-.72*u)*fat
            nick=(2 if i in (9,10,24,32) else 0)*belly
            top.append((x,round(base-8*belly+nick)))
            low.append((x,round(base+5.2*belly)))
            ridge.append((x,round(base-4.7*belly)))
            hollow.append((x,round(base+2.5*belly)))
            shine.append((x,round(base-6.8*belly)))
        d.polygon(top+low[::-1],fill='#432946')
        d.polygon(top+ridge[::-1],fill='#a57fa6')
        d.polygon(ridge+hollow[::-1],fill='#241d31')
        d.line(low[5:-3],fill='#69496d',width=1)
        d.line(shine[8:22],fill='#dfc7d0',width=1)
        if f in (1,2,3,4):
            for ix in (10,26):
                x,y=top[ix];d.polygon([(x-3,y),(x+3,y-4),(x+2,y-3),(x+7,y-7),(x+4,y-2)],fill='#966d9c')
    elif kind=='Gate':
        oval(47,47,14,39,(33,25,49,215),True)
        for j,c in enumerate(['#514465','#77668c','#92859b']):oval(47,47,14-j,39-j,c)
        for j in range(6):
            k=a+j*tau/6; d.line(pts(47,47,15,40,k,k+.40,10),fill='#c3b3cc',width=1)
            if j%2==0:
                x,y=pts(47,47,15,40,k,k,1)[0]
                d.line([(x,y),(x+3,y-4),(x+1,y-6),(x+5,y-10)],fill='#a196b7')
        oval(46,47,8,30,'#5b476f')
        d.line(pts(46,47,8,30,a,a+1.9,12),fill='#9787a6')
    elif kind in ('SolarReach','GravityReach','Scatter'):
        if kind=='Scatter':
            for j in range(23):
                k=j*2.399; u=t**.68; rr=3+u*(24+(j*13)%20)
                x=47+rr*cos(k);y=47+rr*sin(k)*.8
                d.line([(round(x-2*cos(k)),round(y-2*sin(k))), (round(x),round(y))],fill=(220,224,221,round(230*(1-t))))
        else:
            for j in range(16):
                k=j*tau/16; rr=45; shade='#bc825f' if kind=='SolarReach' else '#877584'
                d.line(pts(47,47,rr,rr,k+.02,k+.22,6),fill=shade)
                if kind=='SolarReach':
                    d.line(pts(47,47,42,42,k+a,k+a+.07,3),fill='#c7976f')
                else:
                    spiral=[(round(47+(44-i*.36)*cos(k+a+i*.019)),round(47+(44-i*.36)*sin(k+a+i*.019))) for i in range(11)]
                    d.line(spiral,fill='#756776')
    elif kind in ('Seal','Field'):
        for j in range(8):
            k=j*tau/8;d.line(pts(47,47,44,44,k+.025,k+.65,14),fill=rim,width=2)
            d.line(pts(47,47,43,43,k+a,k+a+.19,5),fill=lilac,width=2)
            tri=pts(47,47,39,39,k,k,1)[0]
            d.line([tri,pts(47,47,43,43,k,k,1)[0]],fill=ice)
        if kind=='Field':
            for j in range(4):
                k=j*pi/2-a; d.line(pts(47,47,36,36,k,k+.26,7),fill=violet)
    elif kind=='Mark':
        for j in range(4):
            k=j*pi/2; p=pts(47,47,19+2*sin(a),19+2*sin(a),k-.30,k+.30,4)
            d.line([p[0],pts(47,47,14,14,k,k,1)[0],p[-1]],fill=lilac,width=3)
    elif kind in ('Atlas','Horde'):
        # At the game's native character grid, each pixel is a fold, braid or hair highlight.
        avatar=Image.new('RGBA',(32,38));p=ImageDraw.Draw(avatar);sage=kind=='Atlas'
        dark,mid,light=(('#263643','#38596b','#86a7a1') if sage else ('#402c39','#79434c','#c27760'))
        def poly(v,c):p.polygon(v,fill=c)
        poly([(8,34),(8,31),(11,24),(20,24),(25,32),(24,35),(18,35),(16,33),(13,35)],ink)
        poly([(6,27),(8,17),(11,14),(20,14),(25,18),(27,29),(23,31),(21,27),(23,33),(17,32),(13,33),(8,32),(9,27)],dark)
        poly([(8,24),(10,17),(14,15),(20,15),(25,21),(24,26),(19,23),(21,31),(15,30),(11,32),(12,22)],mid)
        p.line([(11,17),(14,20),(20,16)],fill=light,width=2);p.line([(14,21),(13,28),(11,31)],fill=dark,width=2)
        p.line([(15,24),(21,23)],fill='#c89966');p.rectangle((7,25,10,27),fill='#b68968');p.rectangle((23,24,25,26),fill='#ae8068')
        poly([(8,12),(9,7),(12,4),(20,4),(23,7),(23,12),(21,16),(14,18),(10,15)],ink)
        poly([(11,8),(20,7),(22,10),(20,14),(17,17),(12,13)],'#b88e75')
        p.line([(12,10),(14,10)],fill=ink);p.point((19,10),fill=ink)
        if sage:
            poly([(8,10),(8,7),(11,4),(13,1),(17,4),(20,4),(23,8),(20,7),(16,6),(12,8),(10,13)],dark)
            p.line([(10,7),(14,4),(17,5)],fill=light)
            poly([(12,12),(16,14),(20,12),(19,16),(15,21),(14,17)],'#b7b8aa')
            p.line([(15,15),(16,17),(15,19)],fill='#e2d5b9')
        else:
            poly([(8,9),(9,6),(12,3),(21,4),(24,7),(23,13),(20,8),(15,7),(11,10)],'#aaa2a3')
            p.line([(11,6),(16,4),(20,5)],fill='#ddd0b8')
            poly([(10,11),(13,13),(17,14),(21,11),(21,15),(18,18),(14,18),(10,15)],'#776b76')
            p.line([(12,14),(16,16),(19,14)],fill='#ccc1af')
            p.line([(7,18),(17,21),(24,18)],fill=light,width=2)
        im.paste(avatar.resize((64,76),Image.Resampling.NEAREST),(16,8))
    elif kind=='Sword':
        d.polygon([(43,60),(45,20),(48,5),(51,21),(48,61)],fill=ink);d.polygon([(45,57),(47,18),(48,10),(48,57)],fill=ice)
        d.line([(37,57),(45,62),(55,57)],fill=lilac,width=3);d.line((46,62,45,75),fill=violet,width=3)
    return im

for key,n in [('Atlas',1),('Horde',1),('Firewave',12),('Sun',240),('Horizon',240),('SolarReach',24),('GravityReach',24),('Scatter',16),('Cut',8),('Gate',12),('Field',12),('Seal',12),('Mark',8),('Sword',1)]:
    sheet=Image.new('RGBA',(96*min(12,n),96*((n+11)//12)))
    for f in range(n):sheet.paste(frame(key,f,n),(f%12*96,f//12*96))
    sheet.save(root/('Trial_'+key+'.png'),optimize=True)

# Inventory icons use the same transparent 16-pixel canvas as the arcana cards.
def relic_icons():
    palette={'b':'#292031','p':'#583955','r':'#9d5274','m':'#d393ad','g':'#a7754e','l':'#e3bb83','s':'#93a69e','t':'#4a7878','w':'#e6d4b5','h':'#e68a48','f':'#f5bf69'}
    motifs={
      'R4_LongHilt':["                ","            bb  ","          bmlb  ","         bmlb   ","        bsmb    ","       bssb     ","      bssb      ","    bbssb       ","   bglmb        ","    bggllb      ","    bgbbgb      ","   bgb  b       ","  bglb          ","  bgb           ","   b            ","                "],
      'R5_StarVeil':["                ","     bbbbb      ","    bppmmrb     ","   bprrmrrpb    ","   bprlmllrb    ","  bprlwwglrb    ","  bprllwglrpb   ","  bprrgllrrpb   "," bprrmrrmmrpb   "," bprmbprmrprpb  "," bprb brpb prb  "," bgb  bgb  bgb  ","  b    b    b   ","                ","                ","                "],
      'R6_Parallax':["                ","       bb       ","      bssb      ","     bgwlgb     ","    bgwsssgb    ","   bgtwmmstgb   ","  bgtswmrrstgb  ","  bgtsmwmrstgb  ","   bgtrmwmstb   ","    bgtswmgb    ","     bgtsgb     ","      bggb      ","       bb       ","                ","                ","                "],
      'R1_RiftSpool':["                ","       bbbb     ","     bbgllgb    ","    bgllgggb    ","   bgggggrbb    ","   bbbrmmrb     ","    brrprmb     ","    brmprb  bb  ","   brrprbb bmb  ","   brmprbbbrb   ","  bgrprb rmrb   "," bglgggb bbb    "," bgllggb        ","  bggbb         ","   bb           ","                "],
      'R2_StellarCinder':["                ","         b      ","       bbhb     ","       bhfb b   ","     bbhhfbphb  ","   b bphffhhb   ","   bhpbhffhb    ","  bphhffwffhb   ","  bpgffwwwfhb   ","  bpgfhwwfghb   ","   bpgfffgpb    ","   bpgghgpb     ","    bpgppb      ","     bppb       ","      bb        ","                "],
      'R3_PassageKnot':["                ","      bbb       ","     btsgb      ","   bbbttgsbb    ","  bgsbbgtstsb   ","  bsggbbtsstb   ","  bbssgbtsgbb   ","   bbtsltgb     ","   bgtgwsgbb    ","  bgtgbbgssgb   "," bgsbb  bggsb   "," bgb    bbbgb   ","  b       bgb   ","         bgllb  ","          bbb   ","                "]}
    for name,rows in motifs.items():
        icon=Image.new('RGBA',(16,16))
        for y,row in enumerate(rows):
            for x,ch in enumerate(row):
                if ch in palette:icon.putpixel((x,y),tuple(bytes.fromhex(palette[ch][1:]))+(255,))
        icon.save(root/(name+'_16x16.png'))
relic_icons()
