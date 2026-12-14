using UnityEngine;

namespace ChaosFlame {
    // The two side conductors and the braid above the twins leave the faces clear.
    internal static class TwinVault {
        private const int W=110,H=84;
        internal static Sprite Draw(int frame){
            var pixels=new Color32[W*H];
            var edge=new Color32(36,21,52,255);
            var brass=new Color32(179,115,66,255);
            var gold=new Color32(255,217,127,255);
            var violet=new Color32(120,82,177,255);
            var ice=new Color32(146,196,255,255);
            var white=new Color32(255,252,216,255);
            for(int y=0;y<H;y++)for(int x=0;x<W;x++){
                int u=Mathf.Min(x,W-1-x);
                int k=Mathf.Abs(u-10);
                Color32 c=default(Color32);
                if(u>10 && y>4 && y<70)c=new Color32(76,56,148,(byte)(u<20?64:24));
                if(y>=4 && y<=72 && k<5){
                    c=k==4?edge:k==3?violet:k==2?edge:new Color32(73,51,115,250);
                    int z=(y+frame*3)%24;
                    if(z<6 && k<2)c=z<2?ice:violet;
                }
                if(y>=2 && y<12 && k<10-y/2)c=k==9-y/2 || y<4?edge:y==5 || y==9?gold:brass;
                if(y>=12 && y<17 && k<6)c=y==14?gold:edge;
                float d=k+Mathf.Abs(y-69)*.57f;
                if(d<8)c=d>6?edge:d>5?gold:d>4?brass:d>3?edge:u<10?ice:white;
                if(y>43 && y<62 && k<6 && (y==58 || y==54 || y==53))c=y==54?gold:edge;
                if(u>=11 && u<34 && y==75-(u-11)/3)c=brass;
                float jewel=Mathf.Abs(x-54.5f)+Mathf.Abs(y-73)*.62f;
                if(jewel<7)c=jewel>=6?edge:jewel>=4?gold:jewel>=3?edge:ice;
                if(jewel<1.6f)c=white;
                pixels[y*W+x]=c;
            }
            for(int i=0;i<2;i++){
                int s=i==0?1:-1;
                // Fixed endpoints, forked alternating pulses between the posts and keystone.
                for(int j=0;j<=44;j++){
                    int x=(i==0?10:99)+s*j;
                    int y=69+j/10+Jag(j,frame+i*3,44);
                    Arc(pixels,x,y,true);
                    if(j>11 && j<25)Arc(pixels,x,y-(j-11)/2,false);
                }
                for(int j=0;j<=54;j++)Arc(pixels,(i==0?10:99)+s*Jag(j,frame-i*2,54),14+j,j%23<18);
            }
            var tex=new Texture2D(W,H,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            tex.SetPixels32(pixels);tex.Apply(false,true);
            return Sprite.Create(tex,new Rect(0,0,W,H),new Vector2(.5f,.085f),W,0,SpriteMeshType.FullRect);
        }
        private static int Jag(int i,int f,int span){
            return Mathf.RoundToInt((Mathf.Sin(.65f*i+f*1.57f)*2.3f+Mathf.Sin(.23f*i-f*.785f)*2.5f)*Mathf.Clamp01(Mathf.Min(i,span-i)*.18f));
        }
        private static void Arc(Color32[] px,int x,int y,bool hot){
            int j=y*W+x;
            for(int k=-2;k<=2;k++)for(int l=-2;l<=2;l++){
                int a=Mathf.Abs(k)+Mathf.Abs(l);
                if(a>2)continue;
                int n=j+k+W*l;
                if(a==0)px[n]=hot?new Color32(255,250,193,255):new Color32(184,220,255,255);
                else if(px[n].r<180)px[n]=a==1?new Color32(135,143,250,240):new Color32(95,69,186,137);
            }
        }
    }
}
