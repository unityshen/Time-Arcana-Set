using UnityEngine;

namespace ChaosFlame
{
    internal enum WorldKind { Rock, Fire, Ice, Chaos, Storm, Wind, Time, Moon }

    internal static class PlanetAtlas
    {
        // One shared sheet per world. The surface moves through longitude under a
        // fixed terminator. Axial tilt, atmosphere and rings stay in screen space.
        private const int Size=48, Frames=32, Radius=13;
        private static readonly Sprite[][] sheets=new Sprite[8][];
        private static readonly string[] palettes={
            "332736 563f45 805745 aa7956 c6976d deb886 f1d7a2",
            "462435 773338 aa4136 d05a37 ea8246 ffbb60 ffe7a0",
            "26314c 364e71 497498 649ebb 8ecbd1 b5e0e1 e1f1e8",
            "241b37 402753 5a3676 82469c ab63bd d898d9 f4c6ec",
            "2c2742 4d3d61 675577 987079 dca360 f5ce71 fff2b4",
            "243444 36505e 4c7476 69a296 97c8ad bbe1c4 e1efd3",
            "28243e 3a385d 575784 747da6 be945a e2bb79 f9dfa0",
            "352b3f 53445a 756577 938396 b1a0a6 cfc1ba e7dad0"
        };
        private static readonly float[] tilt={.21f,-.09f,.34f,-.38f,.16f,.47f,-.29f,.12f};

        internal static Sprite Frame(WorldKind kind,float turns)
        {
            int id=(int)kind;
            if(sheets[id]==null)sheets[id]=Build(kind);
            return sheets[id][Mathf.FloorToInt(Mathf.Repeat(turns,1f)*Frames)%Frames];
        }

        private static Sprite[] Build(WorldKind kind)
        {
            var shades=new Color32[7];
            string[] hex=palettes[(int)kind].Split(' ');
            for(int i=0;i<hex.Length;i++){
                ColorUtility.TryParseHtmlString("#"+hex[i],out Color shade);
                shades[i]=shade;
            }
            var sheet=new Texture2D(Size*8,Size*4,TextureFormat.RGBA32,false){
                filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp,name=kind+" rotation"};
            var pixels=new Color32[sheet.width*sheet.height];
            float c=Mathf.Cos(tilt[(int)kind]),s=Mathf.Sin(tilt[(int)kind]);
            for(int y=0;y<Size;y++)for(int x=0;x<Size;x++){
                float u=(x-23.5f)/Radius,v=(y-23.5f)/Radius;
                float r2=u*u+v*v;
                float a=c*u+s*v,b=c*v-s*u;
                float depth=Mathf.Sqrt(Mathf.Max(0,1-r2));
                float lon=Mathf.Atan2(a,depth);
                float ring=Mathf.Sqrt(a*a+b*b*13f);
                float angle=Mathf.Atan2(b*3.6055f,a);
                for(int frame=0;frame<Frames;frame++){
                    float spin=frame*Mathf.PI*2/Frames;
                    Color32 color=default(Color32);
                    if(r2<=1){
                        float light=depth*.49f+.27f*(v-u);
                        float relief=Terrain(kind,lon+spin,b);
                        int tone=Mathf.Clamp(Mathf.FloorToInt(2.1f+4*light+relief),0,6);
                        if(r2>.83f)tone=u-v<-.35f?5:Mathf.Min(tone,1);
                        color=shades[tone];
                    }else if(r2<1.32f){
                        color=shades[4];color.a=(byte)(r2<1.12f?92:32);
                    }
                    if((r2>1 || b<0) && ring>1.22f && ring<1.77f){
                        if(kind==WorldKind.Time){
                            if(ring<1.31f || (ring>1.55f && ring<1.65f))color=shades[b<0?5:4];
                            if(Mathf.Abs(Mathf.Sin(6*angle+spin))<.18f)color=shades[6];
                        }else if(kind==WorldKind.Chaos && Mathf.Sin(3*angle+spin)>.05f){
                            if(ring<1.5f)color=shades[b<0?4:2];
                            else if(ring>1.59f && ring<1.69f)color=shades[5];
                        }
                    }
                    int row=(frame/8)*Size+y,col=(frame%8)*Size+x;
                    pixels[row*sheet.width+col]=color;
                }
            }
            sheet.SetPixels32(pixels);sheet.Apply(false,true);
            var frames=new Sprite[Frames];
            for(int i=0;i<Frames;i++)
                frames[i]=Sprite.Create(sheet,new Rect(i%8*Size,i/8*Size,Size,Size),Vector2.one*.5f,Radius*2,0,SpriteMeshType.FullRect);
            return frames;
        }

        // Periodic longitude keeps seams off the visible hemisphere when a clip loops.
        private static float Terrain(WorldKind kind,float lon,float lat)
        {
            float gust=Mathf.Sin(3*lon+lat*4);
            float eddy=Mathf.Sin(6*lon-8*lat+gust*1.6f);
            float band=Mathf.Cos(lat*19+gust*1.5f+eddy*.65f);
            switch(kind){
                case WorldKind.Fire:
                    float fissure=Mathf.Abs(Mathf.Sin(lon*4+lat*5+eddy*1.1f)+.5f*band);
                    return fissure<.22f?2.8f:gust+band-.6f;
                case WorldKind.Ice:
                    return Mathf.Abs(lat)>.56f+.1f*gust?2f:Mathf.Sin(4*lon+lat*12+eddy)+.55f*band;
                case WorldKind.Storm:
                    float bolt=Mathf.Abs(Mathf.Sin(3*lon+lat*2+.45f*Mathf.Sin(lat*22)));
                    return bolt<.26f?4f:band*.8f-1.15f;
                case WorldKind.Wind: return band*1.25f+.6f*eddy+.25f;
                case WorldKind.Chaos: return 1.35f*Mathf.Sin(lon*3+lat*9+2*eddy)+.65f*gust;
                case WorldKind.Time: return Mathf.Sin(5*lon+lat*5)+band*.85f-.45f;
                default:
                    float crust=gust+eddy+.6f*band;
                    return crust>1?1.2f:crust<-.2f?-1.35f:0;
            }
        }
    }
}
