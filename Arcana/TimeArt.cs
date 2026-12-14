using System.Collections.Generic;
using UnityEngine;

namespace ChaosFlame
{
    internal static class TimeArt
    {
        private static readonly Dictionary<string,Sprite> cache=new Dictionary<string,Sprite>();
        private static readonly Color32 Ink=new Color32(38,19,57,255), Brass=new Color32(195,135,75,255),
            Gold=new Color32(255,214,118,255), Glass=new Color32(137,114,201,255), Light=new Color32(248,211,249,255);
        internal static Sprite Sprite(string key)
        {
            Sprite found;if(cache.TryGetValue(key,out found))return found;
            if(key=="time_emblem")
            {
                found=CreateTimeEmblem();
                cache.Add(key,found);
                return found;
            }
            Sprite custom = ArcanaPixels.Icon(key) ?? TryCreateNewArcanaSprite(key);
            if (custom != null)
            {
                cache.Add(key, custom);
                return custom;
            }
            bool floor=key=="face" || key=="sandfield";
            int n=floor?160:24;
            var tex=new Texture2D(n,n,TextureFormat.RGBA32,false);
            tex.filterMode=FilterMode.Point;tex.wrapMode=TextureWrapMode.Clamp;
            var pix=new Color32[n*n];float c=(n-1)*0.5f;
            for(int y=0;y<n;y++) for(int x=0;x<n;x++)
            {
                float dx=x-c,dy=y-c,r=Mathf.Sqrt(dx*dx+dy*dy),a=Mathf.Atan2(dy,dx);
                Color32 color=default(Color32);
                if(floor)
                {
                    if(r<78) color=new Color32(43,28,58,82);
                    if(Mathf.Abs(r-77)<1.3f || Mathf.Abs(r-61)<0.7f)color=new Color32(190,145,102,190);
                    if(r>66 && r<74 && Mathf.Abs(Mathf.Sin(a*30))*r<25)color=Brass;
                    if(r>61 && r<75 && Mathf.Abs(Mathf.Sin(a*6))*r<8)color=Gold;
                    if(r<4)color=Gold;
                    if(key=="sandfield" && r<78)
                    {
                        color=new Color32(86,28,153,115);
                        if(Mathf.Abs(r-75)<1.8f || Mathf.Abs(r-61)<1f || (r>62 && Mathf.Abs(Mathf.Sin(a*12))*r<11))
                            color=new Color32(222,164,255,232);
                        else if(Mathf.Abs(r-42)<1 && Mathf.Sin(a*6)>0)color=new Color32(183,101,248,174);
                    }
                }
                else if(key=="ring"){if(r>10f && r<11.6f)color=Light;}
                else if(key=="hand")
                {
                    if(x<20 && Mathf.Abs(dy)<=1.4f || x>=18 && x<24 && Mathf.Abs(dy)<=0.6f*(24-x))color=Color.white;
                }
                else if(key=="chaosSprite" || key=="timeSprite"){
                    bool chaos=key=="chaosSprite";
                    var edge=chaos?new Color32(78,27,102,255):new Color32(62,35,124,255);
                    var body=chaos?new Color32(225,73,181,255):new Color32(123,103,246,255);
                    float u=Mathf.Abs(dx);
                    if(r>9 && r<10 && (y%2==0 || !chaos))color=chaos?body:Gold;
                    if(u>4 && u<10 && dy>0 && dy<u-2 && dy>u-7)color=u<8?body:Light;
                    if(r<7 || (dy>4 && u<6 && dy+u<11))color=edge;
                    if(r<5.9 || (dy>4 && u<4 && dy+u<9))color=dy>1?Light:body;
                    if(u<4 && dy>=-2 && dy<1)color=edge;
                    if(u>1 && u<3 && dy>=-1 && dy<1)color=Light;
                    if(!chaos && u<2 && dy>2 && dy<6)color=Gold;
                }
                else if(key=="beads")
                {
                    if(Mathf.Abs(r-6.5f)<1.4f)color=Brass;
                    for(int i=0;i<3;i++)
                    {
                        float a0=i*2.0944f+1.5708f;
                        float x0=dx-6.5f*Mathf.Cos(a0),y0=dy-6.5f*Mathf.Sin(a0);
                        float q=x0*x0+y0*y0;
                        if(q<15)color=Ink;
                        if(q<9)color=Glass;
                        if(q<3 && x0+y0>0)color=Light;
                    }
                }
                else if(key=="mend")
                {
                    if(r<9)color=r<7?Glass:Brass;
                    if((Mathf.Abs(dx)<1.6f && Mathf.Abs(dy)<5)||(Mathf.Abs(dy)<1.6f && Mathf.Abs(dx)<5))color=Light;
                    if(dy>7 && dy<11 && Mathf.Abs(dx)<2)color=Gold;
                }
                else if(key=="sand")
                {
                    float crest=4-Mathf.Abs(dx+1)*0.78f;
                    if(dy>=-6 && dy<=crest && Mathf.Abs(dx)<10)color=Ink;
                    if(dy>-5 && dy<=crest-1 && Mathf.Abs(dx)<9)color=(x*7+y*3)%8<2?Gold:Brass;
                    if((x==11 && y==19) || (x==14 && y==17))color=Gold;
                }
                else if(key=="hourglass" || key=="glass" || key=="debt")
                {
                    float w=Mathf.Abs(dy)*0.68f+1;
                    if(Mathf.Abs(dy)<=9 && Mathf.Abs(dx)<=w)color=Ink;
                    if(Mathf.Abs(dy)<=8 && Mathf.Abs(dx)<w-1)color=Glass;
                    if(dy<0 && dy<-Mathf.Abs(dx)-2 || dy>0 && dy<5 && Mathf.Abs(dx)<w-1) {if(Mathf.Abs(dx)<w-1 && dy>=-8)color=Gold;}
                    if(Mathf.Abs(dy)>8 && Mathf.Abs(dy)<11 && Mathf.Abs(dx)<8)color=dy>9||dy<-9?Ink:Brass;
                    if(key=="debt" && x==6 && y>4 && y<11)color=Light;
                }
                else if(key=="shadow" || key=="portal")
                {
                    float v=key=="shadow"?Mathf.Sqrt(dx*dx+dy*dy*4):Mathf.Sqrt(dx*dx*1.7f+dy*dy);
                    if(v<10+Mathf.Sin(a*6)*0.8f)color=Ink;
                    if(v<8 && Mathf.Sin(v-a*2)>0.1f)color=Glass;
                }
                else
                {
                    if(r<=10.5f) color=Ink;
                    if(r<=9.6f && r>=7.9f)color=(key=="spring"||key=="borrow")?Glass:Brass;
                    if(r<8 && r>6 && Mathf.Abs(Mathf.Sin(a*6))<0.35f)color=Gold;
                    if(key=="gear" && r<11 && r>8 && Mathf.Sin(a*8)>0.25f)color=Gold;
                    if(key=="spring" || key=="borrow"){if(r<7 && Mathf.Cos(r*1.48f-a)>0.2f)color=Light;}
                    else if(key=="anchor"){if(Mathf.Abs(dx)<1.4f && Mathf.Abs(dy)<6 || dy<-2&&Mathf.Abs(r-6)<1.2f)color=Light;}
                    else if(key=="replay"){if(dx>-5 && dx<4 && Mathf.Abs(dy+dx*0.45f)<1.2f || dx<-2 && Mathf.Abs(dy-1)<3)color=Light;}
                    else if(key!="needleless" && r<7 && (Mathf.Abs(dx-0.3f*dy)<1&&dy>=0 || Mathf.Abs(dy+0.35f*dx)<1&&dx<0))color=Gold;
                    if(r<1.4f)color=Light;
                }
                pix[y*n+x]=color;
            }
            tex.SetPixels32(pix);tex.Apply(false,true);
            found=UnityEngine.Sprite.Create(tex,new Rect(0,0,n,n), key=="hand"?new Vector2(0,0.5f):new Vector2(0.5f,0.5f),n);
            cache.Add(key,found);return found;
        }

        private static Sprite CreateTimeEmblem()
        {
            const int n = 32;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            var pix = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            Color32 outline = new Color32(28, 14, 46, 255);
            Color32 deepViolet = new Color32(84, 46, 156, 255);
            Color32 brightViolet = new Color32(146, 96, 238, 255);
            Color32 goldRim = new Color32(236, 186, 84, 255);
            Color32 brightGold = new Color32(255, 234, 150, 255);

            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = x - c, dy = y - c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    Color32 col = default(Color32);

                    bool cardinalCrown = (Mathf.Abs(dx) <= 1.6f && Mathf.Abs(dy) <= 14.6f)
                        || (Mathf.Abs(dy) <= 1.6f && Mathf.Abs(dx) <= 14.6f);
                    if (r <= 13.6f || cardinalCrown)
                    {
                        col = outline;
                        if (r <= 12.3f)
                        {
                            col = r >= 10.0f ? goldRim : (dy > 0f ? brightViolet : deepViolet);
                            if (r >= 10.6f && r <= 11.8f && (dx + dy) > 0f)
                                col = brightGold;
                        }
                        if (cardinalCrown && r > 9.2f && r <= 13.5f && Mathf.Abs(dx) <= 1.0f || (cardinalCrown && r > 9.2f && r <= 13.5f && Mathf.Abs(dy) <= 1.0f))
                            col = brightGold;

                        // Crisp gold clock hands (12 o'clock & 4 o'clock) and center jewel
                        bool minuteHand = dy >= -0.5f && dy <= 8.2f && Mathf.Abs(dx) <= 1.05f;
                        bool hourHand = dx >= -0.4f && dx <= 6.2f && Mathf.Abs(dy + dx * 0.55f) <= 1.05f;
                        if (minuteHand || hourHand || r <= 2.1f)
                            col = r <= 1.2f ? new Color32(255, 250, 220, 255) : brightGold;
                    }
                    pix[y * n + x] = col;
                }
            }
            tex.SetPixels32(pix);
            tex.Apply(false, true);
            return UnityEngine.Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        }

        private static Sprite TryCreateNewArcanaSprite(string key)
        {
            if (key == "space_circle") return CreateSpaceCircle();
            if (key == "rift_slash") return CreateRiftSlash();
            if (key == "reticle") return CreateReticle();
            if (key == "fold_gate") return CreateFoldGate();
            if (key == "foresight" || key == "d4c" || key == "rift_blade" || key == "borrow_pos"
                || key == "mirror_domain" || key == "genesis_sun" || key == "genesis_blackhole"
                || key == "fold_gate_icon" || key == "four_d")
                return CreateNewIcon(key);
            return null;
        }

        private static Sprite CreateSpaceCircle()
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            var pix = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = x - c, dy = y - c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    Color32 col = default(Color32);
                    if (r <= 62f)
                    {
                        if (r >= 58.5f) col = new Color32(242, 210, 255, 255);
                        else if (r >= 55.5f) col = new Color32(158, 92, 240, 210);
                        else col = new Color32(130, 72, 220, 76);
                    }
                    pix[y * n + x] = col;
                }
            }
            tex.SetPixels32(pix);
            tex.Apply(false, true);
            return UnityEngine.Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        }

        private static Sprite CreateRiftSlash()
        {
            const int n = 48;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            var pix = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = x - (c - 6f), dy = y - c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Atan2(dy, dx);
                    Color32 col = default(Color32);
                    if (dx > -4f && Mathf.Abs(a) < 1.15f && r >= 13f && r <= 23f)
                    {
                        float thickness = 4.2f * Mathf.Cos(a * 1.25f);
                        float mid = 18.5f;
                        float d = Mathf.Abs(r - mid);
                        if (d <= thickness)
                        {
                            if (d >= thickness - 1.3f) col = new Color32(252, 224, 255, 255);
                            else if (d >= thickness * 0.45f) col = new Color32(174, 82, 248, 245);
                            else col = new Color32(42, 12, 78, 255);
                        }
                    }
                    pix[y * n + x] = col;
                }
            }
            tex.SetPixels32(pix);
            tex.Apply(false, true);
            return UnityEngine.Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        }

        private static Sprite CreateReticle()
        {
            const int n = 32;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            var pix = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = x - c, dy = y - c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    Color32 col = default(Color32);
                    bool ring = r >= 11.2f && r <= 14.0f;
                    bool ticks = (Mathf.Abs(dx) <= 1.2f && r >= 8.0f && r <= 15.0f)
                        || (Mathf.Abs(dy) <= 1.2f && r >= 8.0f && r <= 15.0f);
                    if (ring || ticks)
                        col = r >= 12.6f ? new Color32(255, 242, 255, 255) : new Color32(176, 108, 255, 235);
                    pix[y * n + x] = col;
                }
            }
            tex.SetPixels32(pix);
            tex.Apply(false, true);
            return UnityEngine.Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        }

        private static Sprite CreateFoldGate()
        {
            const int n = 40;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            var pix = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = x - c, dy = y - c;
                    Color32 col = default(Color32);
                    // Thick readable portal bar with front bright rim and side bevel
                    if (Mathf.Abs(dx) <= 7.5f && Mathf.Abs(dy) <= 17.5f)
                    {
                        bool outerEdge = Mathf.Abs(dx) >= 6.0f || Mathf.Abs(dy) >= 16.0f;
                        bool frontFace = dx >= 3.0f && Mathf.Abs(dy) <= 15.0f;
                        if (outerEdge) col = new Color32(28, 14, 48, 255);
                        else if (frontFace) col = new Color32(240, 238, 255, 255);
                        else if (Mathf.Abs(dx) <= 2.5f) col = new Color32(148, 86, 245, 240);
                        else col = new Color32(72, 184, 240, 230);
                    }
                    pix[y * n + x] = col;
                }
            }
            tex.SetPixels32(pix);
            tex.Apply(false, true);
            return UnityEngine.Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        }

        private static Sprite CreateNewIcon(string key)
        {
            const int n = 24;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            var pix = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            Color32 cyan = new Color32(76, 234, 248, 255);
            Color32 emerald = new Color32(82, 238, 152, 255);
            Color32 violet = new Color32(182, 102, 255, 255);
            Color32 deep = new Color32(36, 16, 62, 255);
            Color32 sunCore = new Color32(255, 246, 188, 255);
            Color32 sunGold = new Color32(255, 192, 74, 255);
            Color32 sunOrange = new Color32(226, 102, 42, 255);

            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = x - c, dy = y - c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Atan2(dy, dx);
                    Color32 col = default(Color32);

                    if (key == "genesis_sun")
                    {
                        // Warm gold bright core with outward shock ring (same center & margin as black hole)
                        if (r <= 10.5f && r >= 8.6f) col = sunOrange;
                        if (r <= 8.6f && r >= 6.8f && Mathf.Sin(a * 8f) > -0.2f) col = sunGold;
                        if (r <= 6.2f) col = sunGold;
                        if (r <= 3.6f) col = sunCore;
                    }
                    else if (key == "genesis_blackhole")
                    {
                        // Dark core, crisp cold-violet rim, inward spiral rays (identical center & margin)
                        if (r <= 10.5f && r >= 7.8f && Mathf.Sin(a * 6f + r * 0.8f) > 0.1f) col = violet;
                        if (r <= 7.8f && r >= 5.6f) col = r >= 6.8f ? Light : violet;
                        if (r < 5.6f) col = new Color32(14, 6, 24, 255);
                    }
                    else if (key == "foresight")
                    {
                        // Three rainbow afterimage silhouettes across diagonal
                        if (Mathf.Abs(dx + 5f) <= 2.4f && Mathf.Abs(dy + 3f) <= 4.5f) col = cyan;
                        if (Mathf.Abs(dx) <= 2.4f && Mathf.Abs(dy) <= 4.8f) col = emerald;
                        if (Mathf.Abs(dx - 5f) <= 2.4f && Mathf.Abs(dy - 3f) <= 4.8f) col = violet;
                    }
                    else if (key == "d4c")
                    {
                        // Four linked phantom diamonds around central emblem
                        if (r <= 10.2f && r >= 8.5f) col = deep;
                        if ((Mathf.Abs(dx - 4.5f) + Mathf.Abs(dy - 4.5f)) <= 3.4f) col = cyan;
                        if ((Mathf.Abs(dx + 4.5f) + Mathf.Abs(dy - 4.5f)) <= 3.4f) col = violet;
                        if ((Mathf.Abs(dx - 4.5f) + Mathf.Abs(dy + 4.5f)) <= 3.4f) col = emerald;
                        if ((Mathf.Abs(dx + 4.5f) + Mathf.Abs(dy + 4.5f)) <= 3.4f) col = Gold;
                        if (r <= 2.2f) col = Light;
                    }
                    else if (key == "rift_blade")
                    {
                        // Bright purple diagonal spatial cut
                        float u = (dx + dy) * 0.707f;
                        float v = (dy - dx) * 0.707f;
                        if (Mathf.Abs(u) <= 9.5f && Mathf.Abs(v) <= 2.8f - Mathf.Abs(u) * 0.2f)
                            col = Mathf.Abs(v) <= 1.0f ? Light : violet;
                        if (r <= 10.2f && r >= 9.0f) col = deep;
                    }
                    else if (key == "borrow_pos")
                    {
                        // Dual opposing swap chevrons
                        if (r <= 9.8f && r >= 8.2f) col = deep;
                        if (Mathf.Abs(dy - 3.5f) <= 1.4f && Mathf.Abs(dx) <= 6f) col = cyan;
                        if (Mathf.Abs(dy + 3.5f) <= 1.4f && Mathf.Abs(dx) <= 6f) col = violet;
                        if (dx > 3f && Mathf.Abs(dy - 3.5f) <= (6.5f - dx)) col = Light;
                        if (dx < -3f && Mathf.Abs(dy + 3.5f) <= (6.5f + dx)) col = Light;
                    }
                    else if (key == "mirror_domain")
                    {
                        // Overlapping dual circles (Vesica Piscis)
                        float r1 = Mathf.Sqrt((dx + 3.2f) * (dx + 3.2f) + dy * dy);
                        float r2 = Mathf.Sqrt((dx - 3.2f) * (dx - 3.2f) + dy * dy);
                        if (Mathf.Abs(r1 - 6.6f) <= 1.2f) col = cyan;
                        if (Mathf.Abs(r2 - 6.6f) <= 1.2f) col = violet;
                        if (r1 < 6.2f && r2 < 6.2f) col = new Color32(236, 198, 255, 220);
                    }
                    else if (key == "fold_gate_icon")
                    {
                        // Paired vertical portals with lightning bolt bridging them
                        if (Mathf.Abs(dx + 6.5f) <= 2.0f && Mathf.Abs(dy) <= 8.5f) col = cyan;
                        if (Mathf.Abs(dx - 6.5f) <= 2.0f && Mathf.Abs(dy) <= 8.5f) col = violet;
                        if (Mathf.Abs(dx) <= 4.8f && Mathf.Abs(dy - Mathf.Sin(dx * 0.9f) * 2.2f) <= 1.3f) col = Light;
                    }
                    else if (key == "four_d")
                    {
                        // Nested tesseract / hypercube wireframe
                        bool outerBox = (Mathf.Abs(dx) <= 9f && Mathf.Abs(dy) <= 9f)
                            && (Mathf.Abs(dx) >= 7.5f || Mathf.Abs(dy) >= 7.5f);
                        bool innerBox = (Mathf.Abs(dx) <= 4.5f && Mathf.Abs(dy) <= 4.5f)
                            && (Mathf.Abs(dx) >= 3.2f || Mathf.Abs(dy) >= 3.2f);
                        bool diag = Mathf.Abs(Mathf.Abs(dx) - Mathf.Abs(dy)) <= 1.0f && Mathf.Abs(dx) >= 3.5f && Mathf.Abs(dx) <= 8.5f;
                        if (outerBox) col = violet;
                        if (diag) col = cyan;
                        if (innerBox) col = Light;
                    }

                    pix[y * n + x] = col;
                }
            }
            tex.SetPixels32(pix);
            tex.Apply(false, true);
            return UnityEngine.Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        }
    }
}

