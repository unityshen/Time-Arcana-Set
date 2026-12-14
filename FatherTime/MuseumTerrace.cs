using UnityEngine;

namespace ChaosFlame
{
    // Draw at the native sixteen pixels per world unit. Separate sky, roof and terrace
    // plates let the camera travel without stretching any of the character sprites.
    internal sealed class MuseumTerrace
    {
        internal const int W=512,H=288;
        private readonly Color32[] pixels=new Color32[W*H];
        private readonly System.Random rng=new System.Random(1876);
        private const int Ink=0x211e30,Gold=0xb48653;
        private static Color32 C(int rgb)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        private void Dot(int x,int y,int c){
            if((uint)x<W && (uint)y<H)pixels[(H-y-1)*W+x]=C(c);
        }
        private void Box(int x,int y,int w,int h,int c){
            var color=C(c);
            for(int j=Mathf.Max(0,y);j<Mathf.Min(H,y+h);j++)
                for(int i=Mathf.Max(0,x);i<Mathf.Min(W,x+w);i++)pixels[(H-j-1)*W+i]=color;
        }
        private void Oval(int x,int y,int w,int h,int c){
            for(int i=-h;i<=h;i++){
                int span=Mathf.RoundToInt(w*Mathf.Sqrt(1-i*i/(float)(h*h)));
                Box(x-span,y+i,2*span+1,1,c);
            }
        }
        private void Spire(int x,int y,int w,int stone,int roof,int lit){
            Box(x-w,y,2*w,160-y,stone);
            Box(x-w+1,y,2,160-y,roof);
            for(int i=0;i<w*3;i++){
                int a=i/3+((i>w*2)?2:0);Box(x-a,y-w*3+i,a*2+1,1,roof);
            }
            Box(x,y-w*3-5,1,6,roof);Dot(x,y-w*3-6,lit);
            for(int j=y+4;j<151;j+=8)for(int k=x-w+3;k<x+w-1;k+=5)
                if(rng.Next(4)==0)Box(k,j,2,3,lit);
        }
        internal Sprite Sky(){
            int[] tones={0x15152a,0x201d37,0x2c2546,0x382c51,0x4e395d,0x654863,0x825768,0xae726e,0xd08b75};
            for(int y=0;y<H;y++)for(int x=0;x<W;x++){
                int band=Mathf.Clamp((y+((x+y)%2==0?1:-1)*rng.Next(4))/15,0,8);
                Dot(x,y,tones[band]);
            }
            for(int x=0;x<W;x++)for(int y=0;y<128;y++){
                float cloud=Mathf.PerlinNoise((x+6*y)*.010f,y*.071f);
                if(cloud>.56f && rng.NextDouble()<(cloud-.56f)*2.5)
                    Dot(x,y,y<70?0x534264:0x825d78);
            }
            for(int i=0;i<135;i++){
                int x=rng.Next(W),y=rng.Next(95);
                Dot(x,y,i%5==0?0xe6c9ab:0x847798);
                if(i%21==0){Box(x-1,y,3,1,0x9086a9);Box(x,y-2,1,5,0x9086a9);Dot(x,y,0xffedcb);}
            }
            Oval(377,46,29,29,0x65506b);Oval(377,46,25,25,0x87687a);
            Oval(377,46,22,22,0xdcb392);Oval(376,44,20,20,0xf0d4a9);
            Oval(368,41,3,2,0xe6c29e);Oval(383,54,5,3,0xe4bf9a);
            for(int i=0;i<18;i++){
                int x=rng.Next(W),y=rng.Next(52,106);
                int d=y>75?0x75516b:0x51405f;
                Oval(x,y,rng.Next(22,61),2,d);Oval(x-12,y-2,20,3,d);Oval(x+9,y-3,15,4,d);
                Box(x-52,y+2,64,1,y>75?0xb77978:0x87607a);
            }
            Box(0,157,W,H-157,0x211d31);
            for(int x=0;x<W;x++){
                int v=(int)(102+11*Mathf.Sin(x*.033f)+5*Mathf.Sin(x*.072f)+3*Mathf.Sin(x*.17f))+rng.Next(3);
                Box(x,v,1,60,0x51405b);
                Box(x,v+10,1,50,0x443851);
            }
            return Finish();
        }
        internal Sprite City(){
            for(int x=0;x<W;x+=9)Spire(x,rng.Next(109,140),rng.Next(3,6),0x48384f,0x40334c,0xac7371);
            for(int i=0;i<7;i++){
                int x=52+i*62;int y=105+(i%3)*8;
                Spire(x,y,5,0x383046,0x302841,0xe3a573);
            }
            Spire(148,91,9,0x393047,0x302840,0xefba7a);Spire(163,107,5,0x3e344a,0x302840,0xffc684);
            Spire(347,100,7,0x393047,0x302840,0xefba7a);
            for(int x=0;x<W;x+=15){
                int y=rng.Next(117,139);
                Box(x,y,17,157-y,0x2c293b);
                for(int i=0;i<8;i++)Box(x+7-i,y-8+i,3+2*i,1,Ink);
                for(int j=0;j<3;j++)if(rng.Next(3)!=1)Box(x+j*4+2,y+2,2,3,Gold);
            }
            return Finish();
        }
        // Backlit silhouette. The face and the fissure open independently of the sky.
        internal Sprite Breach(int phase){
            float p=phase/11f;
            int w=26+(int)(p*194),h=2+(int)(p*p*59);
            for(int x=-w;x<w;x++){
                float a=x/(float)w;
                float n=Mathf.PerlinNoise((x+300)*.091f,6.72f);
                float jag=(Mathf.PerlinNoise((x+300)*.029f,17.1f)-.5f)*31;
                int mid=75+(int)(jag*.6f-a*9);
                int span=(int)((1-Mathf.Abs(a))*h*(1+n*.69f)+1);
                for(int i=-span-12;i<=span+12;i++){
                    int r=span-Mathf.Abs(i);
                    if(r<-8)continue;
                    int col=r>7?0x0c0a19:r>4?0x211236:r>1?0x4e235d:r==1?0xf5d1fa:r==0?0xb66fc9:0x702790;
                    if(r>=0)Dot(x+256,mid+i,col);
                    else if(rng.Next(10)>-r)Dot(x+256,mid+i,col);
                }
                if(x%9==0){
                    int v=rng.Next(4,21),side=x%2==0?1:-1;
                    for(int j=0;j<v;j++)Dot(x+256+(int)(j*a),mid+side*(span+j),j<v*.5f?0xc684e0:0x83459a);
                }
            }
            return Finish();
        }
        internal Sprite Collision(int frame){
            // One short white cross, then the gold and lilac fragments travel past the core.
            float t=frame*.2f;
            int radius=8+frame*10;
            for(int i=0;i<22;i++){
                float a=i*2.39996f;
                int lo=(int)((9+36*t)*(i%3==0?1.16f:.83f)),hi=lo+8+(i*17)%23;
                for(int j=lo;j<hi;j++){
                    int x=256+(int)(Mathf.Cos(a)*j*1.4f),y=144+(int)(Mathf.Sin(a)*j*.74f);
                    int w=j>hi-6 || frame>=4?1:2;
                    Box(x,y,w,w,j<lo+6?0xffedb7:i%2==0?0xcf86f4:0xffb056);
                }
            }
            for(int i=0;i<300;i++){
                if((i+2*frame)%36<4+frame*4)continue;
                float a=i*(2*Mathf.PI/300);
                int x=256+(int)(Mathf.Cos(a)*radius*1.31f),y=144+(int)(Mathf.Sin(a)*radius*.64f);
                Box(x,y,2,frame<3?2:1,frame<2?0xffedab:0xc88cea);
            }
            int n=6-frame;
            for(int i=-n*18;i<=n*18;i++){
                int h=(int)(Mathf.Pow(1-Mathf.Abs(i)/(n*18f),9)*n*2.8f);
                Box(256+i,144-h,1,2*h+1,0xffe5a9);
                if(i%2==0)Box(256-h,144+i/2,2*h+1,1,0xfff0cc);
            }
            Oval(256,144,n*2,n,0xfffdef);
            return Finish();
        }
        internal Sprite Eye(){
            for(int x=-23;x<=23;x++){
                int half=(int)(12*(1-Mathf.Pow(Mathf.Abs(x/23f),1.42f)));
                for(int y=-half;y<=half;y++){
                    float r=Mathf.Abs(x)+Mathf.Abs(y)*.49f;
                    int c=Mathf.Abs(y)>half-2?0x953952:r<5?0x170d1f:r<7?0xffe9a7:r<11?0xfd9557:0xe95152;
                    Dot(256+x,144+y,c);
                }
            }
            return Finish();
        }
        private Sprite Finish(){
            var tex=new Texture2D(W,H,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            tex.SetPixels32(pixels);tex.Apply(false,true);
            System.Array.Clear(pixels,0,pixels.Length);
            return Sprite.Create(tex,new Rect(0,0,W,H),Vector2.one*.5f,16,0,SpriteMeshType.FullRect);
        }
    }
}
