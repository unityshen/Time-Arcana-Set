using UnityEngine;
namespace ChaosFlame {
    // A contracting ring meets the fixed burn radius. A pale rim signals ignition.
    internal static class WitnessTell {
        private static readonly Sprite[] fire=new Sprite[12];
        internal static Sprite Ember(int index){
            int k=index%fire.Length;
            if(fire[k]!=null)return fire[k];
            const int w=17,h=23;
            var px=new Color32[w*h];
            float t=k*Mathf.PI/6;
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                float height=18+2*Mathf.Sin(t);
                float v=y/height;
                float bend=2.9f*v*Mathf.Sin(t*2-y*.48f);
                float a=Mathf.Abs(x-8-bend);
                float width=6.9f*(1-v)+Mathf.Sin(y*.51f-t)*.81f;
                if(y<3)width-=Mathf.Max(0,3-y);
                float depth=width-a;
                for(int s=-1;s<=1;s+=2){
                    float q=y/(12+3*Mathf.Sin(t+s));
                    float d=Mathf.Abs(x-8-s*(4+1.8f*q)-Mathf.Cos(q*4-t));
                    depth=Mathf.Max(depth,2.75f*(1-q)-d);
                }
                if(depth<0 && y>14 && Mathf.Abs(x-8-Mathf.Round(Mathf.Sin(2*t)*5))<1 && (y+k)%9==0)
                    px[y*w+x]=new Color32(235,156,255,246);
                if(depth<=0)continue;
                px[y*w+x]=depth<1?new Color32(75,32,129,199):
                    depth<2.5f?new Color32(125,53,198,237):depth<4.4f?
                    new Color32(194,92,239,255):new Color32(251,184,255,255);
            }
            var tex=new Texture2D(w,h,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            tex.SetPixels32(px);tex.Apply(false,true);
            return fire[k]=Sprite.Create(tex,new Rect(0,0,w,h),new Vector2(.5f,.1f),w,0,SpriteMeshType.FullRect);
        }
        private static readonly Sprite[] cache=new Sprite[34];
        internal static Sprite Face(float fraction,bool reverse){
            int frame=Mathf.Clamp((int)(fraction*16),0,16);
            int slot=frame+(reverse?17:0);
            if(cache[slot]!=null)return cache[slot];
            const int n=64;
            var tex=new Texture2D(n,n,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[n*n];
            var ink=new Color32(43,20,61,255);
            var glow=reverse?new Color32(155,130,248,243):new Color32(206,118,251,250);
            var edge=new Color32(255,221,255,255);
            float inner=28-frame*1.67f;
            for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                float dx=x-31.5f,dy=y-31.5f;
                float r=Mathf.Sqrt(dx*dx+dy*dy);
                if(r>31.8f)continue;
                var c=new Color32(89,37,145,(byte)(92+frame*4));
                if(r>28)c=r>30.7f || r<29?ink:frame>=8?edge:glow;
                else if(Mathf.Abs(r-inner)<.85f)c=glow;
                else if(r>17){
                    float a=Mathf.Atan2(dy,dx)*(reverse?-1:1)+frame*.16f;
                    float wave=24+Mathf.Sin(a*5)*2+Mathf.Cos(a*9)*1.9f;
                    if(r>wave)c=r>wave+2?new Color32(142,65,198,194):glow;
                    if(r>wave && r-wave<1.2f && wave<23)c=edge;
                }
                if(frame>=15 && r<6)c=edge;
                pixels[y*n+x]=c;
            }
            tex.SetPixels32(pixels);tex.Apply(false,true);
            return cache[slot]=Sprite.Create(tex,new Rect(0,0,n,n),Vector2.one*.5f,n,0,SpriteMeshType.FullRect);
        }
    }
}
