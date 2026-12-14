using UnityEngine;

namespace ChaosFlame {
    // World-space stone edges, sampled identically for the illustration and the pit.
    // All reveal frames share one narrow texture; nothing cuts through the backdrop.
    internal static class DialFracture {
        private const int Scale=16,Height=438,Width=100,Steps=30;
        internal const float Radius=Height/(2f*Scale);
        private static readonly Sprite[] strips=new Sprite[Steps+1];
        private static Sprite staff;
        private static int Noise(int k){
            unchecked{int v=k*636413+97531;v=(v^(v>>11))*71993;return (v^(v>>13))&0x7fffffff;}
        }
        private static int Row(float y)=>Mathf.Clamp(Mathf.FloorToInt(y*Scale+Height/2),0,Height-1);
        private static int Ridge(int row){
            return Mathf.RoundToInt(2.3f*Mathf.Sin(row*.096f)+1.8f*Mathf.Sin(row*.27f))+(Noise(row/4)%3)-1;
        }
        private static int Edge(int row,int sign)=>Width/2+Ridge(row)+sign*(13+Noise(row/3+sign*651)%4);
        internal static bool OverVoid(Vector2 local){
            if(Mathf.Abs(local.y)>=Radius)return false;
            int row=Row(local.y);
            float x=local.x*Scale+Width/2;
            return x>=Edge(row,-1) && x<Edge(row,1);
        }
        internal static Sprite Slice(float t){
            int i=Mathf.Clamp(Mathf.CeilToInt(t*Steps),1,Steps);
            if(strips[i]!=null)return strips[i];
            var px=new Color32[Width*Height];
            Color32 black=new Color32(5,3,12,255),shade=new Color32(19,11,34,255),
                recess=new Color32(41,23,56,255),stone=new Color32(73,48,79,255),
                edge=new Color32(123,86,132,255),glint=new Color32(182,135,173,255);
            for(int y=0;y<Height;y++){
                int a=Edge(y,-1),b=Edge(y,1);
                for(int x=0;x<Width;x++){
                    int dx=x-Width/2,dy=y-Height/2;
                    if(dx*dx+dy*dy>Height*Height/4)continue;
                    int side=x<Width/2?-1:1;
                    int d=side<0?a-1-x:x-b;
                    int n=Noise(y/6+side*390);
                    Color32 c;
                    if(d<0)c=black;
                    else if(d==0)c=shade;
                    else if(d<4+(n%4))c=(d+y/7)%3==0?recess:shade;
                    else if(d==4+(n%4))c=(n%6==0 || (y+side)%17==0)?glint:edge;
                    else if(d<9+(n%4))c=(y/3+side)%3==0?recess:stone;
                    else if(d<11+n%4)c=shade;
                    else continue;
                    px[y*Width+x]=c;
                }
            }
            for(int iBranch=0;iBranch<30;iBranch++){
                int seed=Noise(iBranch),side=iBranch%2==0?-1:1;
                int y=7+(iBranch*14+seed%10),x=Edge(y,side)+side*9;
                int dir=seed%3==0?-1:1;
                for(int z=0;z<9+seed%16;z++){
                    if(y<2 || y>=Height-2 || x<1 || x>=Width-1)break;
                    int dx=x-Width/2,dy=y-Height/2;
                    if(dx*dx+dy*dy>Height*Height/4)break;
                    int at=y*Width+x;
                    px[at]=shade;
                    if(z<5)px[at+Width]=recess;
                    if(z<9 && z%4!=0)px[at-Width]=edge;
                    if(z%5==0)dir=-dir;
                    y+=z%3==0?0:dir;x+=side;
                }
            }
            var texture=new Texture2D(Width,Height,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            texture.SetPixels32(px);texture.Apply(false,true);
            for(int k=1;k<=Steps;k++){
                int h=Height*k/Steps;
                strips[k]=Sprite.Create(texture,new Rect(0,Height-h,Width,h),new Vector2(.5f,1),Scale,0,SpriteMeshType.FullRect);
            }
            return strips[i];
        }
        // The striking end sits at the pivot. A turned brass collar leads into dark wood.
        internal static Sprite Cane(){
            if(staff!=null)return staff;
            const int w=192,h=22;
            var px=new Color32[w*h];
            for(int x=0;x<w;x++)for(int y=0;y<h;y++){
                float v=y-10.5f,d=Mathf.Abs(v);
                bool band=x<14 || x==17 || x==18 || x>169 && x<175;
                int width=x<2?4:x<9?8:x<13?7:band?6:4+(x>90?1:0);
                if(d>width+1)continue;
                var c=new Color32(29,16,34,255);
                if(d<=width){
                    if(band)c=v>3?new Color32(245,205,135,255):v>-1?new Color32(181,123,67,255):new Color32(112,61,49,255);
                    else c=v>2?new Color32(137,81,54,255):v>0?new Color32(95,48,38,255):new Color32(57,31,35,255);
                    if(x==8 || x==12)c=new Color32(65,32,45,255);
                    if(x<6 && d<4)c=new Color32(179,115,239,255);
                    if(x<4 && d<2)c=new Color32(249,204,255,255);
                }
                px[y*w+x]=c;
            }
            var tex=new Texture2D(w,h,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            tex.SetPixels32(px);tex.Apply(false,true);
            return staff=Sprite.Create(tex,new Rect(0,0,w,h),new Vector2(0,.5f),w,0,SpriteMeshType.FullRect);
        }
    }
}
