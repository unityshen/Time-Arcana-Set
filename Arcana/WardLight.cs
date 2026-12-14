using UnityEngine;

namespace ChaosFlame {
    // World-space pixel accents. Each short sequence shares its frame atlas across casts.
    internal sealed class WardLight:MonoBehaviour {
        private const int Size=56, Frames=12;
        private static readonly Sprite[,] frames=new Sprite[3,Frames];
        private static readonly Color32 edge=new Color32(40,18,64,255);
        private static readonly Color32 core=new Color32(255,226,252,255);
        private static readonly Color32[] light={new Color32(235,112,240,255),new Color32(133,213,250,255),new Color32(255,70,120,255)};
        private static readonly Color32[] shade={new Color32(130,45,187,255),new Color32(100,78,196,255),new Color32(145,26,81,255)};
        private SpriteRenderer body;
        private Player owner;
        private int style,frame=-1;
        private float age,duration;
        internal static void Cast(Player p,int kind,float seconds){
            if(p==null || p.spriteRenderer==null)return;
            var fx=new GameObject("Chaos ward accent").AddComponent<WardLight>();
            fx.owner=p;fx.style=kind;fx.duration=seconds;
            fx.body=fx.gameObject.AddComponent<SpriteRenderer>();
            fx.body.sortingLayerID=p.spriteRenderer.sortingLayerID;
            fx.body.sortingOrder=p.spriteRenderer.sortingOrder+2;
            fx.Draw();
        }
        private void LateUpdate(){
            if(owner==null || owner.IsDead || !owner.isActiveAndEnabled ||
                owner.GetComponent<SingularityCapture>()!=null || (age+=Time.deltaTime)>=duration){
                Destroy(gameObject);return;
            }
            Draw();
        }
        private void Draw(){
            transform.position=ChaosReturnOrb.Center(owner);
            int next=Mathf.Min(Frames-1,(int)(age/duration*Frames));
            if(next==frame)return;
            frame=next;
            if(frames[style,frame]==null)Bake(style);
            body.sprite=frames[style,frame];
        }
        private static void Bake(int k){
            var atlas=new Texture2D(Size*Frames,Size,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            var px=new Color32[Size*Size*Frames];
            for(int i=0;i<Frames;i++){
                float t=i/(Frames-1f);
                for(int y=-27;y<=27;y++)for(int x=-27;x<=27;x++){
                    float u=Mathf.Abs(x),v=Mathf.Abs(y);
                    int at=(y+28)*Size*Frames+i*Size+x+28;
                    if(k==1){
                        // Two bevelled plates close from the sides and flare on release.
                        float d=u-(12+8*Mathf.Pow(1-Mathf.Min(1,t*4),2)+4*Mathf.Max(0,t*5-4)-Mathf.Max(0,v-7)*.84f);
                        if(v>16 || d< -1 || d>4 || (v>5 && v<8))continue;
                        px[at]=d<0 || d>3?edge:d<1?shade[k]:Mathf.Abs(y-16+32*t)<3?core:light[k];
                    }else{
                        float angle=Mathf.Atan2(y,x);
                        float radius=Mathf.Sqrt(x*x+y*y);
                        float phase=Mathf.Repeat((angle/6.283185f+(k==0?-t:t)*.38f)*(k==0?3:5),1);
                        float r=k==0?8+13*t:23-16*t;
                        float band=radius-r+(k==0?1:-1)*phase*7;
                        if(phase>.78f || Mathf.Abs(band)>3.3f-phase*3)continue;
                        px[at]=Mathf.Abs(band)>2.6f-phase*3?edge:phase<.12f?core:band>0?light[k]:shade[k];
                    }
                }
            }
            atlas.SetPixels32(px);atlas.Apply(false,true);
            for(int i=0;i<Frames;i++)frames[k,i]=Sprite.Create(atlas,new Rect(i*Size,0,Size,Size),Vector2.one*.5f,24);
        }
    }
}
