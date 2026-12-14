using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ChaosFlame
{
    internal static class ArcanaPixels
    {
        private static readonly Dictionary<string,string> ids = new Dictionary<string,string>
        {
            {"long_hilt","R4_LongHilt"},{"star_veil","R5_StarVeil"},{"parallax","R6_Parallax"},
            {"rift_spool","R1_RiftSpool"},{"stellar_cinder","R2_StellarCinder"},{"passage_knot","R3_PassageKnot"},
            {"foresight","T1_Foresight"},{"d4c","T2_D4C"},{"rift_blade","S1_RiftBlade"},
            {"borrow_pos","S2_BorrowPos"},{"mirror_domain","S3_MirrorDomain"},
            {"genesis_sun","S4a_Genesis_Supernova"},{"genesis_blackhole","S4b_Genesis_BlackHole"},
            {"fold_gate_icon","S5_FoldGate"},{"four_d","S6_FourD"}
        };
        private static readonly Dictionary<string,Sprite[]> clips = new Dictionary<string,Sprite[]>();

        internal static Sprite Icon(string key)
        {
            string name;
            return ids.TryGetValue(key,out name) ? Frames(name+"_16x16",1)[0] : null;
        }

        private static Sprite ray;
        internal static void PlasmaTrace(Vector2 from,Vector2 to)
        {
            Vector2 delta=to-from;
            var sr=TimeSkillIds.Art("Plasma wake",(from+to)*.5f,TrialFrames.First("Cut",8),new Color(.70f,.62f,.74f,.68f),delta.magnitude);
            sr.transform.rotation=Quaternion.Euler(0,0,Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg);
            sr.sortingLayerName="Overlay";TrialFrames.Play(sr,"Cut",8,.09f,false,true);
        }
        internal static void CannonFlash(Vector2 origin, Vector2 end)
        {
            if (ray == null)
            {
                var tex = new Texture2D(1,1,TextureFormat.RGBA32,false);
                tex.SetPixel(0,0,Color.white); tex.Apply(); tex.filterMode=FilterMode.Point;
                ray=Sprite.Create(tex,new Rect(0,0,1,1),new Vector2(.5f,.5f),1);
            }
            Vector2 line=end-origin;
            for(int i=0;i<2;i++)
            {
                var color=i==0 ? new Color(.49f,.22f,.86f,.84f) : new Color(.86f,.98f,1f);
                var sr=TimeSkillIds.Art("Fold Gate discharge", (origin+end)*.5f,ray,color,1);
                sr.transform.localScale=new Vector3(line.magnitude, i==0 ? .32f : .10f,1);
                sr.transform.rotation=Quaternion.Euler(0,0,Mathf.Atan2(line.y,line.x)*Mathf.Rad2Deg);
                sr.sortingLayerName="Overlay";sr.sortingOrder=14+i;
                sr.gameObject.AddComponent<TransientSpriteFade>().Init(sr,color,i==0 ? .16f : .09f);
            }
        }

        internal static System.Collections.IEnumerator WarmGenesis()
        {
            foreach(var name in new[]{"Sun","Horizon","SolarReach","GravityReach","Firewave"}){
                yield return null;
                int count=name=="Sun" || name=="Horizon"?240:name=="Firewave"?12:24;
                Frames("Trial_"+name,count);
            }
            for(int kind=0;kind<=(int)WorldKind.Moon;kind++){
                yield return null;
                PlanetAtlas.Frame((WorldKind)kind,0);
            }
        }
        internal static Sprite[] Frames(string name,int count)
        {
            Sprite[] result;
            if (clips.TryGetValue(name,out result)) return result;
            using (var input=typeof(ArcanaPixels).Assembly.GetManifestResourceStream("ChaosFlame.Art."+name+".png"))
            using (var bytes=new MemoryStream())
            {
                if(input==null) throw new InvalidDataException(name);
                var buffer=new byte[8192];
                int read;
                while((read=input.Read(buffer,0,buffer.Length))>0) bytes.Write(buffer,0,read);
                var tex=new Texture2D(2,2,TextureFormat.RGBA32,false);
                if(!tex.LoadImage(bytes.ToArray(),true)) throw new InvalidDataException(name);
                tex.name=name; tex.filterMode=FilterMode.Point; tex.wrapMode=TextureWrapMode.Clamp;
                bool atlas = name.StartsWith("Trial_");
                int width=atlas ? 96 : tex.width/count;
                result=new Sprite[count];
                for(int i=0;i<count;i++)
                    result[i]=Sprite.Create(tex,new Rect(atlas ? (i%12)*width : i*width,atlas ? tex.height-(i/12+1)*width : 0,width,atlas ? width : tex.height),new Vector2(.5f,.5f),width,0,SpriteMeshType.FullRect);
                clips.Add(name,result);
                return result;
            }
        }
    }

    internal sealed class TrialFrames : MonoBehaviour
    {
        private SpriteRenderer target;
        private Sprite[] frames;
        private float age, duration;
        private bool loop, remove;
        internal static Sprite First(string name,int n) => ArcanaPixels.Frames("Trial_"+name,n)[0];
        internal static void Play(SpriteRenderer sr,string name,int n,float seconds,bool loop=false,bool remove=false)
        {
            var fx=sr.gameObject.AddComponent<TrialFrames>();
            fx.frames=ArcanaPixels.Frames("Trial_"+name,n); fx.target=sr;
            fx.duration=seconds;fx.loop=loop;fx.remove=remove;sr.sprite=fx.frames[0];
        }
        private void LateUpdate()
        {
            if(ChaosTimeStop.Active)return;
            age+=Time.deltaTime;
            float phase=age/duration;
            if(!loop && phase>=1 && remove){Destroy(gameObject);return;}
            int frame=Mathf.FloorToInt((loop ? Mathf.Repeat(phase,1) : Mathf.Clamp01(phase))*frames.Length);
            target.sprite=frames[Mathf.Min(frame,frames.Length-1)];
        }
    }
}
