using UnityEngine;

namespace ChaosFlame
{
    // Only runtime references to the installed LooperNPC set. Nothing from the game atlas is packaged.
    internal sealed class KeeperRig
    {
        private static Sprite idle,rest0,rest1,rest2,standing,glass,upper,front,back;
        private readonly Transform pivot;
        private readonly SpriteRenderer torso,bootA,bootB;
        private static void Load(){
            if(upper!=null && idle!=null && standing!=null && glass!=null)return;
            foreach(var sp in Resources.FindObjectsOfTypeAll<Sprite>()){
                switch(sp.name){
                    case "LooperNPC":idle=sp;break;
                    case "LooperNPCRest0":rest0=sp;break;
                    case "LooperNPCRest1":rest1=sp;break;
                    case "LooperNPCRest2":rest2=sp;break;
                    case "LooperNPCRestNoHourglass":standing=sp;break;
                    case "LooperNPCHourglass":glass=sp;break;
                }
            }
            if(standing==null || idle==null)return;
            upper=Band(0,9,12,31);
            front=Band(0,0,6,9);
            back=Band(6,0,6,9);
        }
        // Rectangles address the original texture. Each joint is positioned in native pixels.
        private static Sprite Band(int x,int y,int w,int h){
            var r=standing.rect;
            return Sprite.Create(standing.texture,new Rect(r.x+x,r.y+y,w,h),Vector2.zero,standing.pixelsPerUnit,0,SpriteMeshType.FullRect);
        }
        internal static Sprite Stand=>standing;
        internal static Sprite Glass=>glass;
        internal static Sprite Idle=>idle;
        internal KeeperRig(Transform parent,SpriteRenderer reference,int order){
            Load();
            if(idle==null)idle=reference.sprite;
            if(standing==null)standing=idle;
            pivot=new GameObject("Keeper feet").transform;pivot.SetParent(parent,false);
            torso=Part(reference,order);bootA=Part(reference,order-1);bootB=Part(reference,order-1);
        }
        private SpriteRenderer Part(SpriteRenderer source,int order){
            var r=new GameObject("Native pose").AddComponent<SpriteRenderer>();
            r.transform.SetParent(pivot,false);
            // Unlit sprite sampling preserves the atlas colours even outside the hall spotlights.
            if(r.sharedMaterial==null)r.sharedMaterial=source.sharedMaterial;
            r.sortingLayerName="Overlay";r.sortingOrder=order;
            return r;
        }
        internal void Hide(){torso.enabled=bootA.enabled=bootB.enabled=false;}
        internal void Draw(Vector2 pos,bool left,ElderPose pose,float t){
            pivot.position=pos;pivot.localScale=new Vector3(left?1:-1,1,1);
            torso.enabled=true;bootA.enabled=bootB.enabled=false;
            torso.transform.localPosition=Vector3.zero;
            torso.sprite=idle;
            if(standing==null || upper==null || pose==ElderPose.Rest)return;
            if((pose==ElderPose.Raise || pose==ElderPose.Bow) && rest0!=null && rest1!=null && rest2!=null){
                torso.sprite=t<.33f?rest0:t<.66f?rest1:rest2;return;
            }
            int step=0,liftA=0,liftB=0,lean=0,sink=0;
            if(pose==ElderPose.Stride){
                float a=t*2*Mathf.PI;
                float stride=Mathf.Clamp01(Mathf.Min(t,1-t)*7f);
                step=Mathf.RoundToInt(Mathf.Sin(a));
                liftA=Mathf.Max(0,Mathf.RoundToInt(Mathf.Cos(a)*2*stride));
                liftB=Mathf.Max(0,Mathf.RoundToInt(-Mathf.Cos(a)*2*stride));
                sink=step==0 && stride>.5f?1:0;
            }
            // Single-pixel recoil with the soles planted, then settle through the knees.
            float pulse=Mathf.Sin(Mathf.PI*Mathf.Clamp01(t));
            switch(pose){
                case ElderPose.Recoil: lean=t<.44f?1:0;sink=t<.68f?1:0;break;
                case ElderPose.Kneel: case ElderPose.Rise:
                    sink=Mathf.RoundToInt(4*Mathf.SmoothStep(0,1,pose==ElderPose.Rise?1-t:t));
                    lean=sink>=2?-1:0;break;
                case ElderPose.Dizzy: sink=1+Mathf.RoundToInt(pulse);break;
                case ElderPose.Invoke: sink=Mathf.RoundToInt(2*pulse);break;
                case ElderPose.Rush: lean=t<.82f?-1:0;liftB=Mathf.RoundToInt(2*pulse);step=lean;sink=1;break;
                case ElderPose.Cut: case ElderPose.Cast:
                    lean=t<.55f?-1:0;step=lean;sink=Mathf.RoundToInt(pulse);break;
            }
            torso.sprite=upper;bootA.enabled=bootB.enabled=true;
            bootA.sprite=front;bootB.sprite=back;
            Vector2 origin=-standing.pivot;
            Place(torso,origin.x+lean,origin.y+9-sink);
            Place(bootA,origin.x+step,origin.y+liftA);
            Place(bootB,origin.x+6-step,origin.y+liftB);
        }
        private static void Place(SpriteRenderer r,float x,float y){
            r.transform.localPosition=new Vector3(x,y,0)/standing.pixelsPerUnit;
        }
    }
}
