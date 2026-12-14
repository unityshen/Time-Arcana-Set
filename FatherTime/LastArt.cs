using UnityEngine;
using System.Collections.Generic;

namespace ChaosFlame
{
    // Sample only the native sprite rig. No council AI, loot tables, colliders or animation events.
    internal sealed class CouncilPortrait
    {
        private static readonly string[] Bosses={"EarthBoss","IceBoss","FireBoss","LightningBoss","AirBoss","FinalBoss"};
        private static readonly string[] Strikes={"PunchDown","Cast","ForehandDown","BatSwing","Forehand","ForehandDown"};
        private static readonly string[] Ultimates={"Clap","DoubleCast","SpinKick","DrumHit","Spin","GroundSlam"};
        internal readonly Transform root;
        private readonly Dictionary<string,AnimationClip> clips=new Dictionary<string,AnimationClip>();
        private readonly List<SpriteRenderer> images=new List<SpriteRenderer>();
        private readonly int index;
        private readonly Transform rig;
        private SpriteRenderer fallback;
        internal CouncilPortrait(Transform parent,int i,bool twin=false){
            index=i;
            root=new GameObject(twin?"Bound LightningGirl":"Bound "+Bosses[i]).transform;
            root.SetParent(parent,false);
            var prefab=twin?LightningGirl.Prefab:ChaosBundle.Get(Bosses[i]);
            var anim=prefab==null?null:prefab.GetComponentInChildren<Animator>(true);
            if(anim!=null && anim.runtimeAnimatorController!=null){
                rig=Copy(anim.transform,root);
                foreach(var clip in anim.runtimeAnimatorController.animationClips)clips[clip.name]=clip;
            }
            if(images.Count==0)fallback=ElderArt.Part(root,"Echo",ClockElderArt.Glass,Vector2.zero,1.4f,9);
        }
        private Transform Copy(Transform src,Transform parent){
            var dst=new GameObject(src.name).transform;
            dst.SetParent(parent,false);
            dst.localPosition=parent==root?Vector3.zero:src.localPosition;
            dst.localScale=src.localScale;dst.localRotation=src.localRotation;
            var image=src.GetComponent<SpriteRenderer>();
            if(image!=null && !src.name.Contains("Shadow")){
                var d=dst.gameObject.AddComponent<SpriteRenderer>();
                d.sprite=image.sprite;d.enabled=image.enabled;d.sortingLayerName="Overlay";d.sortingOrder=7+images.Count;
                images.Add(d);
            }
            for(int i=0;i<src.childCount;i++){
                Transform c=src.GetChild(i);
                if(c.GetComponentInChildren<SpriteRenderer>(true)!=null)Copy(c,dst);
            }
            return dst;
        }
        internal void Draw(Vector2 pos,int pose,float t,Color color,bool flip){
            root.position=pos;
            if(fallback!=null){fallback.transform.localPosition=Vector3.up;return;}
            var key=pose==2?Ultimates[index]:pose==1?Strikes[index]:"Idle";
            if(!clips.TryGetValue(key,out var clip))clips.TryGetValue("Idle",out clip);
            if(clip!=null)clip.SampleAnimation(rig.gameObject,Mathf.Repeat(t,1)*clip.length);
            root.localScale=new Vector3(flip?-1:1,1,1);
            foreach(var r in images)r.color=color;
        }
    }
    // One atlas per element, integer-pixel facets and six distinct animated silhouettes.
    internal static class LastArt
    {
        internal static readonly Color[] Tone={new Color(.97f,.73f,.38f),new Color(.50f,.87f,1),
            new Color(1,.45f,.22f),new Color(1,.89f,.35f),new Color(.44f,1,.81f),new Color(.86f,.52f,1)};
        private static readonly Sprite[,] cache=new Sprite[6,8];
        internal static Sprite Prison(int element,int frame){
            frame&=7;
            if(cache[element,frame]!=null)return cache[element,frame];
            if(element==3)return cache[element,frame]=TwinVault.Draw(frame);
            const int w=56,h=64;
            var tex=new Texture2D(w,h,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[w*h];
            float tick=frame*Mathf.PI*.25f;
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                float dx=x-27.5f,u=Mathf.Abs(dx),v=y-29f;
                float f=0;
                bool shine=false;
                switch(element){
                    case 0:
                        float slab=20-(y/9%2)*2-Mathf.Max(0,y-42)*.82f;
                        if(u<slab && y<54){
                            f=u>slab-4 || y<9 || y>44?.91f:.21f;
                            if(y%9<1 || (x+(y/9%2)*6)%13==0)f=.58f;
                            shine=(y%9==8 && u>13) || (y+frame*2)%36==0 && u>15;
                        }
                        break;
                    case 1:
                        float edge=Mathf.Min(21,Mathf.Min(13+y*.65f,(63-y)*.77f));
                        if(u<edge){f=u>edge-3 || y<9?.92f:(dx+y*.38f)%15<2?.46f:.22f;
                            shine=u>edge-1.6f || (x+y+frame*5)%49<2;}
                        break;
                    case 2:
                        float flame=u+2.3f*Mathf.Sin(y*.26f-tick+Mathf.Sign(dx));
                        float top=30+14*Mathf.Sin(x*.68f+tick)+12*Mathf.Cos(x*.23f-tick);
                        if(flame<22 && (y<top || y<7) && (flame>11+y*.13f || y<12)){
                            f=flame>17?.98f:.83f;shine=y<7 || flame<14;
                        }else if(y<39 && u<16)f=.16f;
                        break;
                    case 4:
                        float wind=Mathf.Abs(Mathf.Repeat(y+dx*.36f+3*Mathf.Sin(tick+dx*.2f),12)-6);
                        if(u<13+y*.19f && y<53 && wind<2.8f){f=wind<1?.95f:.52f;shine=u>13 && wind<1;}
                        break;
                    default:
                        float d=u+Mathf.Abs(v)*.71f;
                        if(d<24){f=d>20 || y<8?.95f:.21f;shine=d>22 || (x+y*2+frame*3)%41==0;}
                        if(u<21 && Mathf.Abs(v-dx*Mathf.Sin(tick)*.56f)<1.5f)f=.86f;
                        break;
                }
                if(f<=0)continue;
                Color c=Color.Lerp(Tone[element]*.49f,Tone[element],Mathf.Floor((x+y)*.1f)%3*.27f);
                if(shine)c=Color.Lerp(Tone[element],Color.white,.62f);
                c.a=f;pixels[y*w+x]=c;
            }
            tex.SetPixels32(pixels);tex.Apply(false,true);
            return cache[element,frame]=Sprite.Create(tex,new Rect(0,0,w,h),new Vector2(.5f,.06f),w,0,SpriteMeshType.FullRect);
        }
        internal static Sprite Pixel(){
            if(pixel==null)pixel=Sprite.Create(Texture2D.whiteTexture,new Rect(0,0,1,1),Vector2.one*.5f,1);
            return pixel;
        }
        private static Sprite pixel;
    }

    internal sealed class SealChip:MonoBehaviour
    {
        private Vector2 velocity;
        private float life;
        internal void Launch(Vector2 v,int i){velocity=v+Vector2.up*3;life=.34f+i%3*.085f;}
        private void Update(){
            if(ChaosTimeStop.Active)return;
            float dt=Time.deltaTime;
            life-=dt;
            if(life<=0){Destroy(gameObject);return;}
            velocity.y-=17*dt;
            transform.position+=(Vector3)velocity*dt;
            transform.Rotate(0,0,420*dt);
            transform.localScale=new Vector3(.13f,.26f,1)*Mathf.Clamp01(life*7);
        }
    }
}
