"""Original sprite rig. Each 96px tile uses the same foot pivot (48,72).
Rows: rest, stride, windup, flourish, kneel, rush, dizzy, rewind, stagger, bow, crosscut, rise.
"""
from PIL import Image,ImageDraw
from math import pi,sin,cos
from pathlib import Path
R=Path(__file__).parent
tau=pi*2
def tile():
 global art,d
 art=Image.new("RGBA",(96,96));d=ImageDraw.Draw(art)
def col(c):return "#"+c
def pts(*v):return [round(x) for x in v]
def L(c,w,*p):d.line(pts(*p),fill=col(c),width=w,joint='curve')
def P(c,*p):d.polygon(pts(*p),fill=col(c))
def B(c,x,y,u,v):d.rectangle(pts(x,y,u,v),fill=col(c))
def O(c,x,y,r,h=None,w=0):
 if h is None:h=r
 if w:d.ellipse(pts(x-r,y-h,x+r,y+h),outline=col(c),width=w)
 else:d.ellipse(pts(x-r,y-h,x+r,y+h),fill=col(c))
ink='211a2b'; low='38283f'; coat='50364d';wine='76475d'; rim='9e6264'
metal='9b663e';gold='dcaa60';lt='ffe3a0';hair='d8ccd0';shade='897694';vio='9a64cf';ice='e2cbff'
def joint(c,w,*p):
 L(ink,w+2,*p);L(c,w,*p)
def person(k,i):
 t=i/11;a=tau*i/12;s=sin(a);f=sin(t*pi);e=t*t*(3-2*t)
 step=s if k==1 else 0
 squat=[0,0,2*e,3*(1-e),10*sin(min(1,t*1.55)*pi/2),6,9,0,4*f,6*e,2*f,10*(1-e)][k]
 lean=[0,2,-3*e,5*(1-e),3*e,9,5+2*s,-1,-5*f,6*e,5*sin(a-1),-2][k]
 h=round(58+squat+(-abs(s)*2 if k==1 else .6*s if k in [0,7] else 0))
 x=48+round(lean*.35);u=48+round(lean);y=h-13
 gust=round((10 if k==5 else 4 if k in (1,3,10) else 2)+sin(a)*1.8)
 # Winged coat tails, with a different secondary swing from the stride
 for b in [1,-1]:
  tip=x+b*5-gust;end=68-abs(gust)*.32+b*cos(a)
  P(ink,u-5,y,x+5,h-3,tip+3,end-2,tip-2,end+1,tip-6,end,x-6,h)
  P(coat,u-4,y+1,x+4,h-3,tip+1,end-3,tip-4,end-1,x-5,h)
  L(metal,1,u-4,y+2,tip-5,end-1,tip,end-2)
 for b in [-1,1]:
  shoe=48+b*(3+step*6)+(b*6-6 if k==5 else (b*3 if k==4 else 0))
  z=71-(max(0,b*cos(a))*5 if k==1 else 3 if k==5 and b<0 else 0)
  knee=48+(shoe-48)*.42+2+squat*.4
  joint(low,3,x+b*2,h-1,knee,(h+z)*.5,shoe,z-1)
  L(coat,1,knee,(h+z)*.5,shoe,z-2)
  B(ink,shoe-2,z-1,shoe+3,z);L(metal,1,shoe,z-1,shoe+2,z-1)
 # rear arm
 reach=round(6*step)
 joint(coat,3,u-4,y+2,u-9-reach,y+8,u-5-reach,y+11)
 B(hair,u-6-reach,y+10,u-4-reach,y+12)
 # Tailored waistcoat, lapel, braid, chain
 P(ink,u-7,y-1,u+5,y-2,x+5,h+4,x+1,h+2,x-5,h+5)
 P(coat,u-6,y,u+4,y-1,x+4,h+2,x+1,h,x-4,h+3)
 P(wine,u-4,y,u+3,y,x+3,h-1,x,h-2)
 P(lt,u-3,y,u+3,y-1,x+2,h-6)
 L(metal,1,u-5,y,u-3,y+4,x-1,h-3,x-5,h+3)
 L(gold,1,u-5,y,u-4,y+2,u-1,y+4)
 for j in range(3):B(gold,x+1,h-6+j*2,x+1,h-6+j*2)
 L(gold,1,x-4,h-3,x-3,h-1,x,h-2)
 O(ink,x-4,h-3,2);O(gold,x-4,h-3,1);O(vio,x-4,h-3,0)
 # White sideburns, monocle, hand curled moustache
 X=u+1;Y=y-6+(2 if k in (6,9,4) else 0)
 O(ink,X,Y,6,6);O(shade,X-2,Y+1,4,5)
 B('b47a62',X-1,Y-2,X+4,Y+3);B('efba88',X+2,Y-1,X+5,Y+2)
 B(ink,X+1,Y,X+4,Y+1);L(hair,2,X-5,Y-1,X-4,Y+3,X-3,Y+4)
 O(metal,X+3,Y,2,w=1);L(lt,1,X+2,Y-1,X+3,Y-2)
 if k not in (6,9):B(ice,X+3,Y,X+3,Y)
 L(hair,1,X+4,Y+2,X+1,Y+3,X-1,Y+2)
 L('fff1df',1,X+5,Y+2,X+7,Y+3)
 P(shade,X+1,Y+4,X+5,Y+3,X+3,Y+7);L(hair,1,X+2,Y+4,X+3,Y+6)
 # Top hat
 r=round((2 if k in (4,6,9) else 0)-lean*.14)
 P(ink,X-7,Y-13,X+5,Y-14,X+5,Y-5+r,X-5,Y-4)
 P(low,X-6,Y-12,X+4,Y-13,X+4,Y-6+r,X-4,Y-5)
 L(coat,2,X-4,Y-12,X-3,Y-6)
 L(rim,1,X-5,Y-12,X+2,Y-13)
 L(metal,2,X-5,Y-6,X+4,Y-7+r);L(gold,1,X,Y-7,X+4,Y-7+r)
 L(ink,3,X-8,Y-4,X+8,Y-5+r);L(wine,1,X-7,Y-5,X+7,Y-6+r)
 O(gold,X-2,Y-6,1);B(lt,X-2,Y-7,X-2,Y-7)
 # Front arm follows the cane arc. End points are independent of the body bob.
 hx=u+8;hy=h-5;angle=1.61
 if k==1:hx-=reach;hy-=max(0,-step*4);angle+=step*.35
 if k==2:hx-=e*5;hy-=e*14;angle+=e*2.3
 if k==3:hx+=7*(1-e);hy-=9*(1-e);angle=-.2+e*1.81
 if k==4:hx+=2;hy-=3;angle=1.8
 if k==5:hx+=8;hy-=6;angle=-.12
 if k==6:hx+=2;hy-=2;angle=.66
 if k==7:hx+=4;hy-=14+f*4;angle=-1.24
 if k==8:hx-=6*f;hy-=7*f;angle+=2*f
 if k==9:hx-=8*e;hy-=6*e
 if k==10:hx+=6*f;hy-=12*f;angle=3.8-5.3*t
 if k==11:hy-=14*e;angle=1.6-3*e
 joint(wine,3,u+3,y+3,(hx+u)*.5+2,(hy+y)*.5+4,hx,hy)
 dx=cos(angle);dy=sin(angle);length=min(16,(71-hy)/dy) if dy>.01 else 16
 joint(metal,1,hx-dx*3,hy-dy*3,hx+dx*length,hy+dy*length)
 L(gold,1,hx+dx*(length-2),hy+dy*(length-2),hx+dx*length,hy+dy*length)
 O(ink,hx-dx*3,hy-dy*3,3);O(gold,hx-dx*3,hy-dy*3,2);O(vio,hx-dx*3,hy-dy*3,1)
 B(hair,hx-1,hy-1,hx+1,hy+1);L('fff6e8',1,hx-1,hy-1,hx+1,hy-1)
 if k in [2,7,10,11] and i>=6:
  L(lt,1,hx-dx*3-4,hy-dy*3,hx-dx*3+4,hy-dy*3);L(ice,1,hx-dx*3,hy-dy*3-4,hx-dx*3,hy-dy*3+4)
def fx(k,i):
 t=i/11;a=i*tau/12;f=sin(t*pi)
 if k==0: # burning silhouette
  for j in range(16):
   x=48+sin(j*2.4)*17;y=68+cos(j*2.4)*4
   q=(t+j*.39)%1;w=5*(1-q);h=11+q*31+6*sin(a+j)
   for r,c in [(1,'3b205f'),(.72,'7339ad'),(.43,'cd72ef'),(.15,'fce5fc')]:
    P(c,x-w*r,y-q*12,x+w*r,y-q*12,x+5*sin(j+a),y-h*r-q*12,x-2,y-7*r-q*12)
 elif k==1: # curved edge
  for j in range(60):
   u=j/60;theta=(u-.5)*2.9-.35+t*.7;rr=42
   width=sin(u*pi)*sin(t*pi)*12
   for z,c in [(1,'42245c'),(.8,'8543b8'),(.45,'c68cff'),(.18,'ffe6db')]:
    L(c,2,48+cos(theta)*rr,48+sin(theta)*rr,48+cos(theta)*(rr-width*z),48+sin(theta)*(rr-width*z))
 elif k in (2,3,4):
  R=5+40*(1-(1-t)**2) if k==2 else 42-37*t if k==3 else 41
  O('50315f',48,48,R,w=3);O(vio if k!=4 else gold,48,48,R-1,w=1)
  for j in range(12):
   p=j*tau/12+(t if k!=4 else -t*pi/6)
   x=cos(p);y=sin(p)
   L(lt,1,48+R*x,48+R*y,48+(R-5)*x,48+(R-5)*y)
   if k==4:L(metal,1,48+x*33,48+y*33,48+cos(p+tau/3)*33,48+sin(p+tau/3)*33)
 elif k==5:
  for j in range(23):
   v=j*2.4;r=(13+j%7*5)*t
   x=48+cos(v)*r;y=48+sin(v)*r+t*t*9
   L([ice,gold,vio][j%3],2,x,y,x-6*cos(v)*f,y-6*sin(v)*f)
for n,rows,fn in [('Elder',12,person),('ElderFx',6,fx)]:
 sheet=Image.new('RGBA',(1152,96*rows))
 for k in range(rows):
  for i in range(12):
   tile();fn(k,i);sheet.paste(art,(96*i,96*k))
 sheet.save(R/('Trial_'+n+'.png'))
