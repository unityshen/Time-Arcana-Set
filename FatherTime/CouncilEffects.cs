using System;
using UnityEngine;

namespace ChaosFlame
{
    // Keep the tell on the floor. Only the impact art belongs in front of the fighters.
    internal sealed class CouncilEffects:MonoBehaviour
    {
        private static Sprite lane;
        private static readonly string[] Groups={"GraspingEarth","IceLance","FireProjectiles","Lightning","WindSlash","ChaosCircle"};
        private static readonly string[] Names={"RockThrowLarge","IceLance","VacuumFlame","LightningCoreLarge","WindSlashLarge","ChaosNeedle"};
        private static readonly string[] Sounds={"ImpactReflect","IceExplode","MageFireballRelease","ChaosLightningCrackle","WindHowl","ImpactChaos"};
        private static readonly Sprite[][] Strips=new Sprite[6][];
        internal static string Sound(int element)=>Sounds[element];
        internal static Sprite Lane {
            get{
                if(lane!=null)return lane;
                const int w=192,h=16;
                var tex=new Texture2D(w,h,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
                Color32[] pixels=new Color32[w*h];
                for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                    int d=Math.Min(y,h-1-y);
                    int end=Math.Min(x,w-1-x);
                    if(end<7-d)continue;
                    int a=d==0 || end==7-d?238:d==1?108:44;
                    if(d==7 && x%12<6)a=130;
                    if((x+d)%32==0 && d>2)a=187;
                    pixels[y*w+x]=new Color32(255,255,255,(byte)a);
                }
                tex.SetPixels32(pixels);tex.Apply(false,true);
                return lane=Sprite.Create(tex,new Rect(0,0,w,h),Vector2.one*.5f,w,0,SpriteMeshType.FullRect);
            }
        }
        private static Sprite[] Frames(int k){
            if(Strips[k]!=null && Strips[k].Length>0 && Strips[k][0]!=null)return Strips[k];
            var group=ChaosBundle.GetWithSubAssets<Sprite>(Groups[k]);
            var frames=group==null?null:Array.FindAll(group,s=>s!=null && s.name.StartsWith(Names[k],StringComparison.Ordinal) &&
                (s.name.Length==Names[k].Length || char.IsDigit(s.name[Names[k].Length])));
            if(frames==null || frames.Length==0)frames=new[]{ClockElderArt.Mark};
            Array.Sort(frames,(a,b)=>string.CompareOrdinal(a.name,b.name));
            return Strips[k]=frames;
        }
        internal static void Hit(Transform root,int k,Vector2 at,Vector2 dir,float size,int index){
            var strip=Frames(k);
            var r=ElderArt.Part(root,"Council impact",strip[0],at,1,27);
            var fx=r.gameObject.AddComponent<CouncilEffects>();
            fx.art=r;fx.frames=strip;fx.element=k;fx.center=at;
            fx.size=size;fx.offset=index;
            float angle=dir.sqrMagnitude<.01f?0:Mathf.Atan2(dir.y,dir.x)*Mathf.Rad2Deg-90;
            if(k==4)angle+=90;
            fx.transform.rotation=Quaternion.Euler(0,0,angle);
            fx.Animate(0);
        }
        private SpriteRenderer art;
        private Sprite[] frames;
        private Vector2 center;
        private int element,offset;
        private float age,size;
        private void Update(){
            if(ChaosTimeStop.Active)return;
            age+=Time.deltaTime;
            if(age>=.34f){Destroy(gameObject);return;}
            Animate(age/.34f);
        }
        private void Animate(float t){
            int n=frames.Length;
            art.sprite=frames[(Mathf.FloorToInt(t*n)+offset)%n];
            var bounds=art.sprite.bounds;
            float scale=size*(.66f+.42f*Mathf.Sin(t*Mathf.PI))/Mathf.Max(.1f,bounds.size.x,bounds.size.y);
            transform.localScale=Vector3.one*scale;
            float lift=element==0 || element==2?.48f*Mathf.Sin(t*Mathf.PI):0;
            transform.position=(Vector3)(center+Vector2.up*lift)-transform.rotation*(bounds.center*scale);
            art.color=new Color(1,1,1,Mathf.Clamp01((1-t)*2.6f));
        }
    }
}
