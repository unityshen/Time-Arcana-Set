using UnityEngine;

namespace ChaosFlame
{
    internal static class FlameArt
    {
        private static Sprite bloodMote;
        internal static Sprite BloodMote {
            get {
                if(bloodMote!=null)return bloodMote;
                var tex=new Texture2D(7,7,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
                for(int y=0;y<7;y++)for(int x=0;x<7;x++){
                    int r=Mathf.Abs(x-3)+Mathf.Abs(y-3);
                    tex.SetPixel(x,y,Ink(r>3?'.':r==3?'m':r>1?'r':'l',2));
                }
                tex.Apply(false,true);
                return bloodMote=Sprite.Create(tex,new Rect(0,0,7,7),Vector2.one*.5f,24f);
            }
        }
        internal static Sprite MakeOrb()
        {
            const int size = 16;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var point = new Vector2(x - 7.5f, y - 7.5f);
                    float distance = point.magnitude;
                    Color32 color = new Color32(0, 0, 0, 0);
                    if (distance < 7.6f)
                        color = new Color32(113, 35, 186, 115);
                    if (distance < 6.3f)
                        color = new Color32(177, 61, 233, 255);
                    if (distance < 5f)
                        color = new Color32(42, 10, 74, 255);
                    if ((point - new Vector2(-1f, 1f)).sqrMagnitude < 8f)
                        color = new Color32(247, 132, 239, 255);
                    if ((point - new Vector2(-1.5f, 2f)).sqrMagnitude < 2f)
                        color = new Color32(255, 228, 255, 255);
                    pixels[y * size + x] = color;
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 24f);
        }

        private static readonly string[][] Icons =
        {
            new[] {
                "..........s.......",
                ".........sv.......",
                "........slv...v...",
                ".....v..slvv.sv...",
                "....v..svlvv.vd...",
                "...sv.vslssvvd....",
                "...svvslsgsvvd.v..",
                "..svvslglssvvdsv..",
                "..vvslgllsvdvdsv..",
                ".vdvslglsvvddsv...",
                ".vdvslssvvddsvv.s.",
                ".vddvssvddvsvv..s.",
                "..vddvvdvssv..svv.",
                "..svddvslglgglsv..",
                "...vddslsvvsssvd..",
                "....vvslvdvvvdd...",
                "......vsvddd......",
                "........vv........"
            },
            new[] {
                "........ss........",
                ".....ssvllvss.....",
                "..ssvlsgllgslvss..",
                ".sllsvvsggsvvsvvs.",
                ".slvddvvssvvddvvs.",
                ".sldpddvllvddpdvs.",
                ".sldsvpdssdpvvdvs.",
                "..ldslsspplssvdv..",
                "..slvsglddlgvvvs..",
                "..slvdvsggsvddvs..",
                "...slvdvssvddvs...",
                "...slvddvvddvvs...",
                "....slvdsldvvs....",
                ".....slvssvvs.....",
                "......slvvvs......",
                ".......slvs.......",
                "........ss........",
                ".................."
            },
            new[] {
                "........r.........",
                "........rr........",
                ".v......lr......v.",
                ".sv....rlsr....vs.",
                ".ssvv..rlsr..vvss.",
                "..vlsvrlssrrvslv..",
                "..vdpsrlsrrrspdv..",
                "..svprlsrrmrspvs..",
                "...lprlsrrmmrpl...",
                "...sprlsrrmmrps...",
                "...s.prsrrmmr.s...",
                "....vprrsmmrpv....",
                "....svpprrrpvs....",
                ".....slvppvls.....",
                "......vlslsv......",
                ".......vssv.......",
                "........rr........",
                "........m........."
            },
            new[]
            {
                "...........pp...",
                "..........pvp...",
                ".........pvsp...",
                "........pvlspp..",
                ".......pvlspp...",
                "......pvlsp.....",
                "....ppvlssppp...",
                "...pvvlllllsp...",
                "..pvsssllsvp....",
                "..ppppvlsp......",
                ".....pvlp.......",
                "....pvlp........",
                "...pvsp.........",
                "..pvp...........",
                ".ppp............",
                "................"
            },
            new[]
            {
                ".....pppppp.....",
                "...ppvggvvvpp...",
                "..pvvpgdpvdvvp..",
                ".pvpdppgpddpvvp.",
                ".pvddddgpdddsvp.",
                "pvdddddgpdvslvvp",
                "pgpdddogpvslvdvp",
                "pgggggogslvdpgvp",
                "pvdddpslsvddgggp",
                "pvddpslvpddddpvp",
                ".pvpssvpdddpdvp.",
                ".pslsvdddpgpvvp.",
                "pslvppvddpgvvp..",
                "psvp.ppvvggpp...",
                "pvp....pppp.....",
                "pp.............."
            }
        };

        internal static Sprite MakeIcon(int index)
        {
            int size = index<3 ? 20 : 16;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            var mask=Icons[index];
            int pad=(size-mask.Length)/2;
            for(int pass=pad;pass>=0;pass--)
                for(int y=0;y<mask.Length;y++)for(int x=0;x<mask[y].Length;x++){
                    char ink=mask[y][x];
                    if(ink=='.')continue;
                    int k=(size-1-y-pad)*size+x+pad;
                    if(pass==0)pixels[k]=Ink(ink,index);
                    else pixels[k+1]=pixels[k-1]=pixels[k+size]=pixels[k-size]=Ink('p',index);
                }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static Color32 Ink(char pixel, int index)
        {
            switch (pixel)
            {
                case 'p': return new Color32(28, 13, 46, 255);
                case 'd': return new Color32(47, 30, 101, 255);
                case 'v': return index == 1 ? new Color32(122, 106, 234, 255) : new Color32(147, 50, 224, 255);
                case 's': return index == 1 ? new Color32(111, 203, 245, 255) : new Color32(248, 125, 241, 255);
                case 'l': return new Color32(255, 230, 251, 255);
                case 'm': return new Color32(82, 12, 63, 255);
                case 'r': return new Color32(246, 49, 131, 255);
                case 'g': return new Color32(252, 207, 100, 255);
                case 'o': return new Color32(206, 115, 68, 255);
                default: return new Color32(0, 0, 0, 0);
            }
        }
    }
}
