using UnityEngine;

namespace ChaosFlame
{
    internal static class ClockElderArt
    {
        private static Sprite dial,glass,hand,mark,gate;
        internal static Sprite Dial => dial ?? (dial=Draw(0));
        internal static Sprite Glass => glass ?? (glass=Draw(1));
        private static Sprite hour,hub,ring,second;
        internal static Sprite Second => second ?? (second=Needle(false,true));
        internal static Sprite Hand => hand ?? (hand=Needle(false));
        internal static Sprite Hour => hour ?? (hour=Needle(true));
        internal static Sprite Hub => hub ?? (hub=Round(false));
        internal static Sprite Ring => ring ?? (ring=Round(true));
        private static Sprite Finish(Color32[] pixels,int w,int h,Vector2 pivot){
            var tex=new Texture2D(w,h,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            tex.SetPixels32(pixels);tex.Apply(false,true);
            return Sprite.Create(tex,new Rect(0,0,w,h),pivot,w,0,SpriteMeshType.FullRect);
        }
        private static Sprite Needle(bool heavy,bool broken=false){
            int w=heavy?124:BrokenSecond.Width,h=18;
            var px=new Color32[w*h];
            Color32 ink=new Color32(34,23,48,255),shadow=new Color32(88,55,76,255),
                gold=new Color32(202,153,87,255),edge=new Color32(241,204,135,255),
                body=new Color32(110,75,136,255),stone=new Color32(194,151,219,255);
            for(int x=0;x<w;x++)for(int y=0;y<h;y++){
                if(broken && !BrokenSecond.Solid(x))continue;
                int cap=broken?BrokenSecond.FaceDistance(x):int.MaxValue;
                float v=y+.5f-h/2f,a=Mathf.Abs(v),d=w-1-x;
                float b=heavy?3:2;
                if(x<15)b=6-x*.19f;
                if(d<37)b=Mathf.Max(b,7-Mathf.Abs(d-20)*.36f);
                if(d<16)b=d*.31f+.4f;
                if(Mathf.Abs(d-39)<2 || Mathf.Abs(x-17)<2)b+=1.5f;
                if(cap<7)b=Mathf.Max(b,4.7f-Mathf.Abs(2-cap)*.77f);
                if(a>b+1.3f)continue;
                Color32 c=ink;
                if(a<=b)c=v<0?shadow:edge;
                if(a<=b-1)c=heavy?gold:body;
                if(a<1)c=heavy?shadow:stone;
                float jewel=Mathf.Abs(d-20)*.5f+a;
                if(jewel<4.5f)c=ink;
                if(jewel<3)c=heavy?stone:gold;
                if(d<13 && a<=b)c=v>0?edge:gold;
                if(cap<6 && a<=b){
                    c=cap==0 || cap==4?ink:cap==1?edge:cap==2?gold:body;
                    if(cap<=2 && a<1.7f)c=new Color32(255,238,248,255);
                }
                px[y*w+x]=c;
            }
            return Finish(px,w,h,new Vector2(0,.5f));
        }
        private static Sprite Round(bool outline){
            int w=outline?96:24;var px=new Color32[w*w];
            for(int x=0;x<w;x++)for(int y=0;y<w;y++){
                float u=x+.5f-w*.5f,v=y+.5f-w*.5f;
                float d=Mathf.Sqrt(u*u+v*v);
                if(outline){
                    if(d<47)px[y*w+x]=d<44.8f?new Color32(86,37,119,78):d<46?new Color32(200,142,240,255):new Color32(65,28,94,255);
                }else if(d<12){
                    px[y*w+x]=d>10.6f?new Color32(33,23,46,255):d>8?new Color32(185,132,82,255):
                        d>6?new Color32(247,208,143,255):d>4?new Color32(59,35,72,255):
                        u-v<0?new Color32(212,171,231,255):new Color32(130,77,154,255);
                }
            }
            return Finish(px,w,w,Vector2.one*.5f);
        }
        internal static Sprite Mark => mark ?? (mark=Draw(3));
        internal static Sprite Gate => gate ?? (gate=Draw(4));

        private static Sprite Draw(int kind)
        {
            int n=kind==0?512:32;
            var pixels=new Color32[n*n];
            Color32 brass=new Color32(177,138,79,255), gold=new Color32(224,192,124,255),
                dark=new Color32(55,42,65,255), glassColor=new Color32(110,156,162,255);
            for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                float u=x+.5f-n/2f,v=y+.5f-n/2f;
                float r=Mathf.Sqrt(u*u+v*v), angle=Mathf.Atan2(v,u);
                Color32 c=default(Color32);
                if(kind==0){
                    // Paired railway tracks, split lozenges, quarter jewels and an open guilloche centre.
                    float f=r*.25f;
                    float sector=Mathf.Abs(Mathf.Repeat(angle+Mathf.PI/12,Mathf.PI/6)-Mathf.PI/12);
                    float axis=sector*f;
                    float tick=Mathf.Abs(Mathf.Repeat(angle+Mathf.PI/60,Mathf.PI/30)-Mathf.PI/60)*f;
                    bool quarter=Mathf.Abs(Mathf.Cos(2*angle))>.90f;
                    Color32 rim=new Color32(100,73,85,255),plum=new Color32(64,47,83,240);
                    if(f<62)c=new Color32(34,25,53,72);
                    if(f<=62 && f>55)c=plum;
                    if(f<62 && f>60.6f)c=f>61.4f?rim:brass;
                    if(Mathf.Abs(f-59.7f)<.18f || Mathf.Abs(f-55.4f)<.26f)c=brass;
                    if(f<59.7f && f>57 && tick<.29f)c=gold;
                    if(f<60 && f>52 && axis<.66f)c=gold;
                    if(Mathf.Abs(f-49.5f)<.18f && axis>2.7f)c=rim;
                    float bezel=Mathf.Abs(f-52.5f)+axis*1.6f;
                    float width=quarter?6.1f:4;
                    if(bezel<width)c=brass;
                    if(bezel<width-1)c=dark;
                    if(bezel<width-2.2f)c=quarter?new Color32(189,147,225,255):gold;
                    if(bezel<width-2.4f && v>0 && f<52)c=new Color32(125,86,154,255);
                    float rose=Mathf.Cos(12*angle);
                    if(Mathf.Abs(f-43-3.3f*rose)<.21f || Mathf.Abs(f-43+3.3f*rose)<.21f)c=new Color32(153,113,165,128);
                    if(Mathf.Abs(f-38.6f)<.28f || Mathf.Abs(f-37.5f)<.17f)c=new Color32(186,143,104,168);
                    if(Mathf.Abs(f-38)+axis<1.3f)c=gold;
                    if(Mathf.Abs(f-15-4*rose)<.22f || Mathf.Abs(f-23)<.2f)c=new Color32(155,124,184,105);
                    if(f<8)c=f>7.4f?brass:plum;
                    if(f<5)c=f>4.3f?gold:rim;
                    if(f<2.5f)c=gold;
                }else if(kind==1){
                    if(Mathf.Abs(v)>11 && Mathf.Abs(v)<14 && Mathf.Abs(u)<10)c=brass;
                    if(Mathf.Abs(v)>10 && Mathf.Abs(v)<12 && Mathf.Abs(u)<9)c=gold;
                    if(Mathf.Abs(v)<11 && Mathf.Abs(u)<Mathf.Abs(v)*.78f+1){
                        c=dark;
                        if(Mathf.Abs(u)>Mathf.Abs(v)*.78f-1)c=glassColor;
                        else if((v>0 && v<7) || (v<0 && -v>6+Mathf.Abs(u)*.55f) || Mathf.Abs(u)<.8f)c=gold;
                    }
                }else if(kind==3){
                    if(r<14)c=new Color32(133,74,64,80);
                    if(Mathf.Abs(r-13)<1 || (Mathf.Abs(u)+Mathf.Abs(v)<4))c=gold;
                }else{
                    float oval=Mathf.Sqrt(u*u*1.65f+v*v*.72f);
                    if(oval<12.9f)c=new Color32(39,29,49,248);
                    if(oval<10.4f)c=new Color32(68,45,91,245);
                    if(oval<9 && Mathf.Abs(Mathf.Sin(angle*2+oval*.64f))<.35f)c=new Color32(106,79,135,220);
                    if(Mathf.Abs(oval-10.3f)<.52f)c=new Color32(151,117,188,255);
                    if(Mathf.Abs(oval-12)<.58f)c=u<0?brass:new Color32(136,99,70,255);
                    if(oval>10.6f && oval<13.2f && Mathf.Abs(Mathf.Sin(angle*6))<.27f)c=gold;
                    if(Mathf.Abs(u)+Mathf.Abs(Mathf.Abs(v)-13.5f)<2.4f)c=brass;
                    if(Mathf.Abs(u)+Mathf.Abs(Mathf.Abs(v)-13.5f)<1.1f)c=new Color32(203,162,243,255);
                }
                pixels[y*n+x]=c;
            }
            var tex=new Texture2D(n,n,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            tex.SetPixels32(pixels);tex.Apply();
            return Sprite.Create(tex,new Rect(0,0,n,n),new Vector2(.5f,.5f),n);
        }

        internal static SpriteRenderer Place(Transform parent,string label,Sprite sprite,Vector2 pos,float width,bool floor,int order)
        {
            var r=TimeSkillIds.Art(label,pos,sprite,Color.white,width);
            r.transform.SetParent(parent,true);r.sortingLayerName=floor?"FloorDoodad2":"Overlay";r.sortingOrder=order;return r;
        }
    }
}
