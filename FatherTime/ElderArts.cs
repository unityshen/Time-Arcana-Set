using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ChaosFlame
{
    internal sealed partial class ClockElderTrial
    {
        private static Sprite[] flames;
        private Material firePalette;
        private void LoadFire(SpriteRenderer torch){
            if(torch.sprite==null)return;
            firePalette=torch.sharedMaterial;
            if(flames!=null && flames.Length>0 && flames[0]!=null)return;
            var frames=new List<Sprite>();
            foreach(var s in Resources.FindObjectsOfTypeAll<Sprite>()){
                int index;
                if(!s.name.StartsWith("Torch") || !int.TryParse(s.name.Substring(5),out index) || s.texture!=torch.sprite.texture)continue;
                var rect=s.rect;
                if(rect.height<24)continue;
                rect.y+=rect.height-12;rect.height=12;
                var cropped=Sprite.Create(s.texture,rect,new Vector2(.5f,0),s.pixelsPerUnit,0,SpriteMeshType.FullRect);
                cropped.name=s.name;frames.Add(cropped);
            }
            frames.Sort((a,b)=>string.CompareOrdinal(a.name,b.name));
            flames=frames.ToArray();
        }
        private bool NativeFlame=>firePalette!=null && flames!=null && flames.Length>0;
        private sealed class EmberBed{
            internal Vector2 center;
            internal float radius,age,pulse,life;
            internal Transform root;
            internal bool violet;
            internal SpriteRenderer[] plumes;
        }
        private readonly List<EmberBed> beds=new List<EmberBed>();
        private void BurnCircle(Vector2 point,float radius,float life=4.15f){
            var bed=new EmberBed{center=point,radius=radius,pulse=.23f,life=life,violet=lastDuel || phase==4,plumes=new SpriteRenderer[lastDuel || phase==4?10:17]};
            bed.root=ElderArt.Part(transform,"Chaos fire",ClockElderArt.Ring,point,radius*2.08f,20,true).transform;
            for(int i=0;i<bed.plumes.Length;i++){
                float a=i*2.4f;
                var basePt=point+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*(radius*.84f*Mathf.Sqrt(i/(bed.plumes.Length-1f)));
                if(bed.violet){
                    var spark=bed.plumes[i]=ElderArt.Part(bed.root,"Violet ember",WitnessTell.Ember(i),
                        basePt+Vector2.down*.13f,.72f+.13f*(i%3),22,true);
                    spark.flipX=(i&1)!=0;
                    continue;
                }
                var plume=bed.plumes[i]=ElderArt.Part(bed.root,"Flame",NativeFlame?flames[0]:ElderArt.Fx(0,0),
                    basePt+Vector2.up*(NativeFlame?-.12f:.38f),NativeFlame?.8f+i%3*.13f:1.45f,22,true);
                if(NativeFlame)plume.sharedMaterial=firePalette;
            }
            beds.Add(bed);
            if(bed.violet){
                bed.root.GetComponent<SpriteRenderer>().color=new Color(.72f,.48f,1,.77f);
                return;
            }
            SoundManager.PlayWithDistAndSPR("MageFireballRelease",point,.6f);
        }
        private void TickFire(float dt){
            for(int k=beds.Count-1;k>=0;k--){
                var bed=beds[k];bed.age+=dt;
                for(int i=0;i<bed.plumes.Length;i++){
                    var r=bed.plumes[i];r.sprite=bed.violet?WitnessTell.Ember((int)(bed.age*16)+i*5):NativeFlame?flames[((int)(bed.age*13)+i*3)%flames.Length]:ElderArt.Fx(0,Mathf.Repeat(bed.age*1.48f+i*.31f,1));
                    float opacity=Mathf.Clamp01((bed.life-bed.age)*3.6f)*.97f;
                    r.color=bed.violet?new Color(1,1,1,opacity):new Color(1.65f,1.10f,1.75f,opacity);
                }
                if(bed.age>=bed.pulse && bed.age<bed.life-.15f){
                    bed.pulse+=.55f;
                    foreach(var p in GameController.activePlayers)if(p!=null && !p.IsDead &&
                        Vector2.Distance(p.transform.position,bed.center)<bed.radius)Damage(p,7,false,true);
                }
                if(bed.age>=bed.life){Destroy(bed.root.gameObject);beds.RemoveAt(k);}
            }
        }
        private Vector2 thrustDir,origin;
        private float travel;
        private SpriteRenderer thrust;
        private Player marked;
        private int cuts;
        private float cutDue;
        private void PrepareThrust(Vector2 dir){
            thrustDir=dir;
            guide=ElderArt.Part(transform,"Minute windup",ClockElderArt.Hand,start,3.15f,24,true);
            guide.transform.right=dir;guide.transform.localScale=new Vector3(3.15f,5.4f,1);
        }
        private void LaunchThrust(){
            origin=start;travel=0;
            thrust=ElderArt.Part(transform,"Minute thrust",ClockElderArt.Hand,start,3.35f,12);
            thrust.transform.right=thrustDir;thrust.transform.localScale=new Vector3(3.35f,5.8f,1);
        }
        private void TickThrust(float dt){
            if(thrust!=null){
                Vector2 prev=origin+thrustDir*travel;
                travel+=dt*24;
                Vector2 tip=origin+thrustDir*travel;
                thrust.transform.position=tip-thrustDir*3.35f;
                foreach(var p in GameController.activePlayers){
                    if(p==null || p.IsDead || p.health.invulnerable || p.hurtBoxCollider==null ||
                       !p.hurtBoxCollider.enabled || PlayerCoreFreeze.IsFrozen(p) ||
                       TimeSkillIds.SegmentDistance(p.transform.position,prev,tip)>.42f)continue;
                    marked=p;cuts=0;cutDue=0;break;
                }
                if(marked!=null || travel>=19){Destroy(thrust.gameObject);thrust=null;}
            }
            if(marked==null)return;
            if(marked.IsDead){marked=null;return;}
            cutDue-=dt;
            while(cutDue<=0 && cuts<10){
                CutImpact(marked,cuts++,5);cutDue+=.086f;
            }
            if(cuts==10)marked=null;
        }
        private bool CutImpact(Player target,int index,int power,bool sentence=false){
            var point=(Vector2)target.transform.position+Vector2.up*.82f;
            var dir=(Vector2)(Quaternion.Euler(0,0,29+index*113)*Vector2.right);
            RiftBladeState.SpawnSlashArc(point,dir,6.4f+index%3*.6f,Color.white);
            if(index%3==0)SoundManager.PlayWithDistAndSPR("ImpactChaos",point,.36f);
            return Damage(target,power,true,false,sentence);
        }
        private Transform mirrors;
        private readonly Vector2[] nodes=new Vector2[3];
        private readonly SpriteRenderer[] shades=new SpriteRenderer[3];
        private float mirrorAge;
        private int mirrorStrike;
        private void MirrorAttack(Vector2 point){
            if(mirrors!=null)Destroy(mirrors.gameObject);
            mirrors=new GameObject("Elder mirror domain").transform;mirrors.SetParent(transform,true);
            mirrorAge=0;mirrorStrike=0;
            const float radius=3.25f;
            for(int i=0;i<3;i++){
                float a=1.571f+i*2.0944f;
                var p=nodes[i]=ClampArena(point)+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*(radius*TimeSpaceConfig.MirrorCenterOffsetFactor*.57735f);
                var seal=ElderArt.Part(mirrors,"Echo seal",TrialFrames.First("Seal",12),p,radius*2,15,true);
                seal.color=new Color(.92f,.62f,1,.78f);TrialFrames.Play(seal,"Seal",12,2.4f,true);
                shades[i]=ElderArt.Part(mirrors,"Yesterday",KeeperRig.Stand,p,.75f,6);
                shades[i].flipX=p.x<point.x;
            }
            SoundManager.PlayWithDistAndSPR("ChaosBeamStart",point,.45f);
        }
        private void TickArts(){
            float seconds=Mathf.Min(.1f,Time.deltaTime);
            TickFire(seconds);TickThrust(seconds);TickSentences(seconds);
            if(mirrors==null)return;
            mirrorAge+=seconds;
            for(int i=0;i<3;i++){
                float time=.70f+.39f*i-mirrorAge;
                shades[i].color=new Color(1,.64f,1,time<0?.23f:time<.34f?1:.57f);
            }
            if(mirrorStrike<3 && mirrorAge>=.70f+.39f*mirrorStrike){
                var a=nodes[mirrorStrike];var b=nodes[(mirrorStrike+1)%3];
                RiftBladeState.SpawnSlashArc((a+b)/2+Vector2.up*.35f,(b-a).normalized,6.5f,new Color(1,.71f,.9f));
                StrikeLine(a,b,.78f,phase==2?12:16);
                SoundManager.PlayWithDistAndSPR("ImpactChaos",a,.4f);
                mirrorStrike++;
            }
            if(mirrorAge>1.93f){Destroy(mirrors.gameObject);mirrors=null;}
        }
        private void EndArts(){
            EndSentences();
            foreach(var b in beds)if(b.root!=null)Destroy(b.root.gameObject);
            beds.Clear();
            if(mirrors!=null)Destroy(mirrors.gameObject);
            if(thrust!=null)Destroy(thrust.gameObject);
            mirrors=null;thrust=null;marked=null;
        }

        private ChaosTimeStop interlude;
        private readonly List<Player> caught=new List<Player>();
        private readonly List<Vector2> pinned=new List<Vector2>();
        private void PinCaught(){
            for(int i=0;i<caught.Count;i++){
                var p=caught[i];
                if(p==null || p.IsDead)continue;
                p.rigidbody2D.position=pinned[i];p.transform.position=pinned[i];
                if(p.anim!=null)p.anim.speed=0;
            }
        }
        private void EndCounter(){
            foreach(var p in caught)if(p!=null)PlayerCoreFreeze.Release(p,GetInstanceID());
            caught.Clear();pinned.Clear();
            if(interlude!=null)interlude.ReleaseInterlude();interlude=null;
        }
        private void StopScene(Player focus){
            interlude=ChaosTimeStop.BeginInterlude(focus);
            foreach(var p in GameController.activePlayers)if(p!=null && !p.IsDead){
                PlayerCoreFreeze.Hold(p,GetInstanceID());caught.Add(p);pinned.Add(p.transform.position);
            }
            SoundManager.PlayAudio("CrestSpinUp");
        }
        private IEnumerator LastSeconds(){
            var victim=System.Array.Find(GameController.activePlayers,p=>p!=null && !p.IsDead);
            if(victim==null){EndCounter();Rewinding=false;GameController.PauseAllPlayers(false);yield break;}
            Vector2 point=victim.transform.position;
            Vector2 near=point+Vector2.right*(point.x>center.x?-1.32f:1.32f);
            var at=phase==2?center:motion.Feet;
            bool left=point.x<near.x;
            SpriteRenderer face=null,needle=null;
            try{
                StopScene(victim);
                face=ElderArt.Part(transform,"Rewind dial",ClockElderArt.Dial,point,6.3f,22,true);
                needle=ElderArt.Part(transform,"Last minute",ClockElderArt.Hand,point,2.9f,23,true);
                needle.transform.localScale=new Vector3(2.9f,3.9f,1);
                for(float t=0;t<.72f;t+=Time.deltaTime){
                    float u=t/.72f;
                    needle.transform.rotation=Quaternion.Euler(0,0,90+540*u);
                    face.color=new Color(.84f,.66f,.96f,.75f*u);
                    motion.Draw(at,point.x<at.x,ElderPose.Invoke,u,t,false,false,u);
                    yield return null;
                }
                Portal(at,true);motion.Hide();
                yield return new WaitForSeconds(.22f);
                Portal(near,false);
                for(float t=0;t<.29f;t+=Time.deltaTime){
                    motion.Draw(near,left,ElderPose.Raise,t/.29f,t,false,false);yield return null;
                }
                if(phase<3){
                    foreach(var p in caught){
                        if(p==null || p.IsDead)continue;
                        string id=ElderRun.TakeLast(p);
                        if(id!=null)yield return StartCoroutine(DevourCard(p,id,near,left));
                    }
                    if(phase==2)yield return StartCoroutine(TwinSpoils(victim));
                }else if(!returned){
                    foreach(var p in caught){
                        if(p==null || p.IsDead)continue;
                        foreach(var id in ElderRun.Confiscated(p))
                            yield return StartCoroutine(DevourCard(p,id,near,left,true));
                    }
                    ElderRun.ReturnSpells();
                }else if(returned){
                    yield return StartCoroutine(GemRain(near+Vector2.up*1.55f,victim,200));
                }
                for(float t=0;t<.32f;t+=Time.deltaTime){
                    face.color=needle.color=new Color(.84f,.66f,.96f,1-t/.32f);
                    motion.Draw(near,left,ElderPose.Bow,t/.32f,t,false,false);yield return null;
                }
            }finally{
                EndCounter();if(face!=null)Destroy(face.gameObject);if(needle!=null)Destroy(needle.gameObject);
            }
            if(phase<3 || !returned){
                float talk=0;
                while(!ClockElderChoice.Between(phase)){
                    talk+=Time.deltaTime;
                    motion.Draw(near,left,ElderPose.Rest,Mathf.Repeat(talk*.75f,1),talk,false,false);
                    yield return null;
                }
                GameController.PauseAllPlayers(true);
            }
            if(phase==1)yield return StartCoroutine(SplitHour());
            else if(phase==2){motion.Hide();yield return StartCoroutine(Rewind(false));}
            else if(!returned){motion.Hide();yield return StartCoroutine(Rewind(true));}
            else if(beyond)yield return StartCoroutine(EnterLastTrial());
            else yield return StartCoroutine(Dismiss());
        }

        private IEnumerator DevourCard(Player p,string id,Vector2 near,bool left,bool giveBack=false){
            Vector2 a=(Vector2)p.transform.position+Vector2.up*1.18f;
            Vector2 b=near+new Vector2(left?-.33f:.33f,1.62f);
            var icon=ElderArt.Part(transform,"Seized arcana",IconManager.GetSkillIcon(id)??KeeperRig.Glass,a,.91f,28);
            var scale=icon.transform.localScale;
            SoundManager.PlayWithDistAndSPR("Teleport",a,.5f);
            float duration=giveBack?.46f:.94f;
            for(float t=0;t<duration;t+=Time.deltaTime){
                float u=giveBack?1-Mathf.SmoothStep(0,1,t/duration):Mathf.SmoothStep(0,1,(t-.19f)/.75f);
                icon.transform.position=Vector2.Lerp(a,b,u)+Vector2.up*(.84f*Mathf.Sin(Mathf.PI*u));
                icon.transform.localScale=scale*(1-u*u);
                icon.transform.rotation=Quaternion.Euler(0,0,(left?-1:1)*u*u*144);
                motion.Draw(near,left,ElderPose.Raise,1-u,t,false,false);
                yield return null;
            }
            ChaosBurst.Spawn(giveBack?a:b,7);Destroy(icon.gameObject);
        }
    }
}
