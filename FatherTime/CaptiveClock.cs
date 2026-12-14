using UnityEngine;

namespace ChaosFlame {
    // One shared set of plates. Hands lock at a fixed hour, then run down
    // from twelve when the seal cracks. Only the clock at the attacked seal changes.
    internal static class CaptiveClock {
        private static readonly Sprite[] faces=new Sprite[27];
        internal static Sprite Face(bool protectedNow,bool stunned,float left){
            int tick=Mathf.Clamp(Mathf.CeilToInt(left*12),0,12);
            int key=protectedNow?0:1+tick+(stunned?13:0);
            if(faces[key]!=null)return faces[key];
            const int w=80,h=50;
            var tex=new Texture2D(w,h,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            var px=new Color32[w*h];
            var edge=new Color32(47,27,61,255);
            var light=protectedNow?new Color32(163,213,239,255):stunned?new Color32(251,212,144,255):new Color32(250,225,183,255);
            var trim=protectedNow?new Color32(130,117,175,255):stunned?new Color32(220,110,94,255):new Color32(208,151,81,255);
            float r=protectedNow?2.2f:(12-tick)*Mathf.PI/6;
            var minute=new Vector2(Mathf.Sin(r),Mathf.Cos(r))*26;
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                Vector2 p=new Vector2(x-39.5f,(y-24.5f)*1.64f);
                float d=p.magnitude;
                if(d>39.6f)continue;
                float a=Mathf.Repeat(Mathf.Atan2(p.x,p.y)*6/Mathf.PI,12);
                int hour=Mathf.RoundToInt(a);
                float arc=Mathf.Abs(hour-a);
                bool on=protectedNow || hour<tick;
                Color32 c=d>37?edge:d>35?trim:d>33?edge:new Color32(36,24,54,220);
                if(d>29 && d<34 && arc<.07f)c=on?light:edge;
                if(d>31 && d<37 && arc<.21f-Mathf.Abs(d-34)*.049f && hour%3==0)c=on?light:trim;
                if(d>25 && d<27)c=trim;
                if(d>27 && d<29 && !protectedNow && a<tick)c=light;
                if(d<23 && protectedNow && Mathf.Abs(Mathf.Sin(3*a*Mathf.PI/6))*d<1)c=new Color32(73,64,105,255);
                if(TimeSkillIds.SegmentDistance(p,Vector2.zero,new Vector2(-15,10))<1.7f)c=trim;
                if(TimeSkillIds.SegmentDistance(p,Vector2.zero,minute)<1.2f || d<3.1f)c=light;
                if(d<1.25f)c=edge;
                px[y*w+x]=c;
            }
            tex.SetPixels32(px);tex.Apply(false,true);
            return faces[key]=Sprite.Create(tex,new Rect(0,0,w,h),Vector2.one*.5f,w,0,SpriteMeshType.FullRect);
        }
    }

    internal sealed partial class ClockElderTrial {
        private float punishLeft,punishDuration;
        private bool sealStunned;
        private int sealMax;
        private static readonly int[] SealLife={400,420,440,460,480,560};
        private void LockCore(){
            if(groundDuel)ClearDazes();
            Guard(true);
            sealStunned=false;punishLeft=0;
            if(heart.hurtBoxCollider!=null)heart.hurtBoxCollider.enabled=false;
        }
        private void OpenCore(){
            Guard(false);
            if(!lastDuel)allowance=heart.health.CurrentHealthValue;
            lastHp=heart.health.CurrentHealthValue;
            if(heart.hurtBoxCollider!=null)heart.hurtBoxCollider.enabled=true;
            sealStunned=false;
            punishLeft=punishDuration=lastDuel?FinalRestSeconds:2.15f;
            Flash((Vector2)heart.transform.position+Vector2.up,5,3.2f,.33f);
            SoundManager.PlayWithDistAndSPR("CrestSpinUp",center,.46f);
        }
        // Missing the opening and running out of stun are different outcomes.
        // A hit even on the last frame always buys the full stun once.
        private bool WindowOver(float dt){
            int hp=heart.health.CurrentHealthValue;
            punishLeft-=dt;
            if(hp<lastHp){
                hurtBeat=.14f;
                Flash((Vector2)heart.transform.position+Vector2.up,2,1.75f,.18f);
                if(!sealStunned){
                    if(groundDuel)ClearDazes();
                    sealStunned=true;
                    punishLeft=punishDuration=lastDuel?1.7f:2.1f;
                    var stars=PoolManager.GetPoolItem<StunEffect>();
                    if(stars!=null){
                        stars.duration=punishDuration;
                        stars.Play(-1,heart.transform,Vector3.up*(lastDuel?2.56f:2.74f));
                    }
                    SoundManager.PlayWithDistAndSPR("ImpactChaos",center,.49f);
                }
            }
            lastHp=hp;
            return punishLeft<=0 || allowance<=0;
        }
        private void DrawFoot(SpriteRenderer face){
            face.sprite=CaptiveClock.Face(guarded,sealStunned,guarded?1:Mathf.Clamp01(punishLeft/punishDuration));
            face.color=guarded?new Color(.91f,.91f,1,.97f):Color.white;
        }
        private void SendEcho(){
            LockCore();captive=false;
            assistAge=0;assistCount=0;assistFire=((sealStep+echoTurns++)%2)!=0;
            challenger=new CouncilDuel();
            challenger.Spawn(round,center);
            Portal(center,false);
        }
    }
}
