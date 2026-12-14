using UnityEngine;

namespace ChaosFlame {
    // Read the assigned device directly because the frozen player skips Player.Update.
    // A held key counts once. Changing direction also works on a controller.
    internal sealed class ClockEscape {
        private const int Goal=6;
        private static readonly string[] Actions={"Skill0","Skill1","Skill2","Skill3","Skill4","Skill5"};
        private readonly Player owner;
        private readonly Transform meter;
        private readonly SpriteRenderer bar;
        private readonly SpriteRenderer[] arrows=new SpriteRenderer[2];
        private static Sprite arrow;
        private static Sprite Arrow(){
            if(arrow!=null)return arrow;
            const int w=11,h=11;
            var px=new Color32[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                int v=Mathf.Abs(y-5);
                if((x>=5-v && x<9-v && v<=4) || (v<2 && x>0 && x<8))
                    px[y*w+x]=new Color32(255,255,255,255);
            }
            var tex=new Texture2D(w,h,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            tex.SetPixels32(px);tex.Apply(false,true);
            return arrow=Sprite.Create(tex,new Rect(0,0,w,h),Vector2.one*.5f,w,0,SpriteMeshType.FullRect);
        }
        private readonly SpriteRenderer[] lights=new SpriteRenderer[Goal];
        private int lastDir,count;
        private float debounce;
        private bool closed;
        private static int Direction(Player p){
            var v=p.inputDevice==null?Vector2.zero:p.inputDevice.GetMoveVector();
            if(v.sqrMagnitude<.16f)return -1;
            return (Mathf.RoundToInt(Mathf.Atan2(v.y,v.x)*4/Mathf.PI)+8)%8;
        }
        internal ClockEscape(Player p,Transform parent,Vector2 center,bool hole){
            owner=p;lastDir=Direction(p);
            meter=new GameObject("Break time").transform;meter.SetParent(parent,false);
            Vector2 pt=center+Vector2.up*(hole?3.45f:3.28f);
            var back=ElderArt.Part(meter,"Clock rim",LastArt.Pixel(),pt,1,115);
            back.color=new Color(.095f,.045f,.14f,.93f);
            back.transform.localScale=new Vector3(2.34f,.58f,1);
            bar=ElderArt.Part(meter,"Deadline",LastArt.Pixel(),pt+Vector2.down*.18f,1,117);
            for(int i=0;i<Goal;i++){
                var light=lights[i]=ElderArt.Part(meter,"Tick",LastArt.Pixel(),pt+new Vector2((i-2.5f)*.36f,.055f),.19f,118);
                light.transform.rotation=Quaternion.Euler(0,0,45);
            }
            for(int i=0;i<2;i++){
                arrows[i]=ElderArt.Part(meter,"Shake",Arrow(),pt+Vector2.right*(i==0?-1.46f:1.46f),.65f,118);
                arrows[i].flipX=i==0;
            }
            if(p.overheadPrompt!=null)p.overheadPrompt.PlayShakeAnalog(2f);
            Draw(0);
        }
        internal bool Advance(float dt,float elapsed){
            if(closed || owner==null || owner.IsDead || dt<=0)return false;
            int dir=Direction(owner);
            bool press=dir>=0 && dir!=lastDir;
            lastDir=dir;debounce-=dt;
            if(owner.inputDevice!=null && !press)
                foreach(var id in Actions)if(owner.inputDevice.GetButtonDown(id)){press=true;break;}
            if(press && debounce<=0){
                debounce=.075f;count++;
                SoundManager.PlayWithDistAndSPR("Frozen",owner.transform.position,.28f);
            }
            Draw(Mathf.Clamp01(elapsed));
            return count>=Goal;
        }
        private void Draw(float t){
            float half=1.075f*(1-t);
            bar.transform.localScale=new Vector3(half*2,.065f,1);
            bar.transform.position=lights[0].transform.position+new Vector3(half-.175f,-.235f,0);
            for(int i=0;i<2;i++)arrows[i].color=((int)(t*14)+i)%2==0?new Color(1,.86f,.52f):new Color(.7f,.52f,1,.72f);
            bar.color=t<.72f?new Color(.89f,.68f,1):new Color(1,.46f,.36f);
            for(int i=0;i<Goal;i++)lights[i].color=i<count?new Color(1,.91f,.61f):new Color(.38f,.28f,.54f);
        }
        internal void Close(){
            if(closed)return;
            closed=true;
            if(owner!=null && owner.overheadPrompt!=null)owner.overheadPrompt.HidePrompt("ShakeAnalog");
            if(meter!=null)Object.Destroy(meter.gameObject);
        }
    }
    internal sealed partial class ClockElderTrial {
        private ClockEscape struggle;
        private Player victim;
        private ChronoStopEffect approachWave;
        private Vector2 walkStart,walkEnd;
        private float approachAge;
        private const float EscapeTime=2.15f;
        private void StartApproach(Player p){
            ClearForecasts();EndArts();
            victim=p;approachAge=0;
            Vector2 at=p.transform.position;
            var goal=PickBank(p,false);
            var direction=(goal-at).normalized;
            walkEnd=at+direction*1.27f;
            if(Mathf.Abs(walkEnd.x-center.x)<1.56f)walkEnd=goal;
            walkStart=goal+direction*3.66f;
            if((walkStart-center).magnitude>11.7f || Mathf.Abs(walkStart.x-center.x)<1.9f ||
               (walkStart.x-center.x)*(goal.x-center.x)<0){
                walkStart=goal+Vector2.up*(goal.y>center.y?-3.9f:3.9f);
            }
            walkStart=center+Vector2.ClampMagnitude(walkStart-center,11.6f);
            Portal(heart.transform.position,true);shell.Move(walkStart);Portal(walkStart,false);
            facing=at.x<walkStart.x;
            StopScene(p);
            var fx=new GameObject("Stolen second");fx.transform.SetParent(transform,false);
            approachWave=fx.AddComponent<ChronoStopEffect>();approachWave.StartEffect(p,null,true);
            struggle=new ClockEscape(p,transform,at,false);
        }
        private void TickApproach(float dt){
            if(victim==null || victim.IsDead || !Alive(heart) || !ChaosTimeStop.Active){
                StopApproach();
                if(active && Alive(heart))OpenCore();
                return;
            }
            if(dt<=0)return;
            approachAge+=dt;
            float t=approachAge/EscapeTime;
            float progress=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.07f,.91f,t));
            var at=Vector2.Lerp(walkStart,walkEnd,progress);
            shell.Move(at);
            motion.Draw(at,facing,t<.87f?ElderPose.Stride:ElderPose.Raise,t<.87f?Mathf.Repeat(approachAge*2.12f,1):Mathf.InverseLerp(.87f,1,t),age+approachAge,true,false);
            bool escaped=struggle.Advance(dt,t);
            if(!escaped && t<1)return;
            var target=victim;
            StopApproach();
            if(escaped){
                ChaosBurst.Spawn(target.transform.position,9);
                nextHit[target]=Time.time+.38f;
                OpenCore();motion.ShowBreak(at,0);
            }else{
                StartSentence(target);
                groundFired=true;groundBeat=0;
            }
        }
        private void StopApproach(){
            if(struggle==null)return;
            struggle.Close();struggle=null;victim=null;
            if(approachWave!=null)approachWave.FinishEffect();
            approachWave=null;EndCounter();
        }
        private sealed class Sentence {
            internal Player player;
            internal float due;
            internal int cut;
            internal bool landed;
            internal int token;
        }
        private readonly System.Collections.Generic.List<Sentence> sentences=new System.Collections.Generic.List<Sentence>();
        internal void StartSentence(Player p){
            if(!active || p==null || p.IsDead || !Alive(heart))return;
            foreach(var other in sentences)if(other.player==p)return;
            if(marked==p)marked=null;
            var job=new Sentence{player=p,token=~p.GetInstanceID(),due=.055f};
            PlayerCoreFreeze.Hold(p,job.token);
            sentences.Add(job);
        }
        private void EndSentences(){
            ClearDazes();
            foreach(var job in sentences)if(job.player!=null)PlayerCoreFreeze.Release(job.player,job.token);
            sentences.Clear();
        }
        private void TickSentences(float dt){
            for(int i=sentences.Count-1;i>=0;i--){
                var job=sentences[i];var p=job.player;
                job.due-=dt;
                while(p!=null && !p.IsDead && p.health.CurrentHealthValue>0 && job.cut<10 && job.due<=0){
                    job.landed|=CutImpact(p,job.cut++,10,true);
                    job.due+=.086f;
                }
                if(p!=null && !p.IsDead && p.health.CurrentHealthValue>0 && job.cut<10)continue;
                if(p!=null){
                    // Transfer the lock without an actionable frame between the last cut and the rest.
                    if(job.landed && groundDuel && groundMove==GroundMove.Stop && guarded)
                        Daze(p,true);
                    PlayerCoreFreeze.Release(p,job.token);
                    nextHit[p]=Time.time+.5f;
                }
                sentences.RemoveAt(i);
            }
        }
    }
}
