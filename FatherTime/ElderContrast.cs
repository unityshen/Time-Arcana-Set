using UnityEngine;

namespace ChaosFlame
{
    // Warm silhouettes belong only to the two hostile echoes. Never edit the player's palette asset.
    internal static class ElderContrast
    {
        private static Sprite rim,small,crest;
        private static Sprite Make(int n,bool badge){
            var tex=new Texture2D(n,n,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            var colors=new Color32[n*n];
            Color32 ink=new Color32(43,16,45,255),rust=new Color32(168,85,108,230),light=new Color32(246,198,142,241);
            for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                float u=Mathf.Abs(x-n*.5f+.5f),v=y-n*.5f+.5f;
                if(badge){
                    float f=y-2-u;
                    if(f>=-2 && f<5 && y<12)colors[y*n+x]=f<0||f>=4?ink:f<2?light:rust;
                    if(u+Mathf.Abs(y-10)<2.5f)colors[y*n+x]=light;
                }else if(n==24){
                    // Leave the projectile face and hue alone. Broken amber catches travel
                    // around its outer edge, in contrast to allied lavender effects.
                    float d=Mathf.Sqrt(u*u+v*v);
                    if(d<9 || d>11.6f || (u<6.5f && Mathf.Abs(v)>4))continue;
                    colors[y*n+x]=d<9.6f || d>11 ? new Color32(47,27,56,205)
                        : Mathf.Abs(v)<3?new Color32(247,201,139,237):new Color32(176,113,130,220);
                }else{
                    float d=n*.5f-Mathf.Sqrt(u*u+v*v);
                    if(d<0 || d>3.6f)continue;
                    colors[y*n+x]=d<.95f || d>3?ink:d<2.1f?rust:light;
                }
            }
            tex.SetPixels32(colors);tex.Apply(false,true);
            return Sprite.Create(tex,new Rect(0,0,n,n),Vector2.one*.5f,n);
        }
        internal static bool Hostile(Entity owner)=>TimeClone.For(owner)?.ElderMirror==true;
        internal static SpriteRenderer Mark(Transform parent){
            if(crest==null)crest=Make(16,true);
            return ElderArt.Part(parent,"Echo crest",crest,parent.position,.75f,31);
        }
        internal static SpriteRenderer Ring(Transform parent,float width,bool projectile=false){
            if(projectile && small==null)small=Make(24,false);
            if(!projectile && rim==null)rim=Make(112,false);
            return ElderArt.Part(parent,"Hostile edge",projectile?small:rim,parent.position,width,projectile?4:24,!projectile);
        }
    }
    internal sealed class EchoShotEdge:MonoBehaviour
    {
        private Projectile shot;
        private SpriteRenderer edge;
        private Entity source;
        internal void Bind(Projectile p){
            shot=p;source=p.parentEntity;
            if(edge==null)edge=ElderContrast.Ring(transform,.88f,true);
            edge.enabled=true;enabled=true;
            edge.transform.localPosition=Vector3.zero;
            edge.transform.localRotation=Quaternion.identity;
        }
        private void LateUpdate(){
            if(shot==null || source==null || shot.parentEntity!=source || !shot.enabled){enabled=false;return;}
            if(edge!=null && !ChaosTimeStop.Active)edge.transform.Rotate(0,0,Time.deltaTime*112);
        }
        private void OnDisable(){if(edge!=null)edge.enabled=false;}
    }
}
