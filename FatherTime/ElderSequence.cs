using System.Collections.Generic;
using UnityEngine;

namespace ChaosFlame
{
    internal sealed partial class ClockElderTrial
    {
        // The beat clock advances with the keeper. Telegraph, impact and recovery share it.
        private enum Move { Step, Rift, Sweep, Sand, Compass, Return, Sun, Horizon, Rest, Fold, Volley, Ward, Mirrors, Reversal, Scythe, Lunge, Cross, Bellfall, GateCut, RewindCut, Pendulum }
        private static readonly Move[] First={
            Move.Fold,Move.Step,Move.Rift,Move.Return,Move.Rest,
            Move.Ward,Move.Volley,Move.Step,Move.Sweep,Move.Rest,
            Move.Mirrors,Move.Step,Move.Rift,Move.Sand,Move.Return,Move.Rest,
            Move.Fold,Move.Sand,Move.Step,Move.Volley,Move.Rest};
        // Each page ends with exactly one punish window. The first is always the elder's.
        private static readonly Move[][] Pages={
            new[]{Move.Step,Move.Rift,Move.Lunge,Move.Sweep,Move.Return,Move.Compass,Move.Lunge,Move.Rest},
            new[]{Move.Step,Move.Scythe,Move.Lunge,Move.Pendulum,Move.Lunge,Move.Scythe,Move.Rest},
            new[]{Move.Ward,Move.GateCut,Move.Step,Move.Mirrors,Move.Return,Move.RewindCut,Move.Lunge,Move.Sweep,Move.Rest},
            new[]{Move.Reversal,Move.Step,Move.Cross,Move.Lunge,Move.Rift,Move.Return,Move.Scythe,Move.Rest},
            new[]{Move.Sand,Move.Step,Move.Lunge,Move.Bellfall,Move.Step,Move.Sweep,Move.Return,Move.Lunge,Move.Rest},
            new[]{Move.Mirrors,Move.Step,Move.Scythe,Move.GateCut,Move.Lunge,Move.Rift,Move.Step,Move.Sweep,Move.Rest},
            new[]{Move.Compass,Move.Bellfall,Move.Step,Move.Cross,Move.Lunge,Move.Scythe,Move.Pendulum,Move.Rest},
            new[]{Move.GateCut,Move.Sand,Move.Step,Move.RewindCut,Move.Return,Move.Bellfall,Move.Lunge,Move.Scythe,Move.Rest},
            new[]{Move.Reversal,Move.Step,Move.Pendulum,Move.GateCut,Move.Lunge,Move.Scythe,Move.Rift,Move.Rest}
        };
        private Move move;
        private int sequence;
        private float comboTime;
        private bool fired,eclipse,guarded,facing;
        private float beat,wind,recovery;
        private Vector2 start,aim,landing,anchor;
        private SpriteRenderer guide;

        private readonly List<Effect> effects=new List<Effect>();
        private readonly List<Stop> stops=new List<Stop>();
        private readonly List<RepeatHit> repeats=new List<RepeatHit>();
        private sealed class Effect{
            internal SpriteRenderer image;
            internal float t,length;
            internal int row;
            internal bool sand;
        }
        private sealed class Stop {internal Player player;internal float end;}
        private sealed class RepeatHit{
            internal float at;
            internal Vector2 a,b;
            internal int damage;
            internal float radius;
            internal bool round,spoke;
            internal SpriteRenderer echo;
        }
        private void Guard(bool state){
            if(phase!=2 && heart!=null && heart.health!=null){
                heart.health.invulnerable=state;
                if(!state && guarded)allowance=phase==1?210:FinalHealth*35/100;
            }
            if(guarded==state && state)return;
            guarded=state;
            if(heart==null || heart.health==null)return;
            if(state)ChaosTimeStop.ReleaseAllAreas(heart);
            rhythm?.Protect(heart,state);
        }
        private void ResetPattern(){
            comboTime=0;sequence=page=cursor=0;eclipse=pendingHorizon=false;anchor=heart.transform.position;
            var player=System.Array.Find(GameController.activePlayers,p=>p!=null && !p.IsDead);
            CastNow(phase==3?Move.Sun:Move.Sand,player);
        }
        private Vector2 ClampArena(Vector2 point)=>center+Vector2.ClampMagnitude(point-center,9.4f);
        private void CastNow(Move next,Player player){
            if(!active || phase==2 || !Alive(heart))return;
            if(guide!=null)Destroy(guide.gameObject);
            ClearCue();move=next;beat=0;fired=false;
            // Keep the punish window within melee reach even while the centre is lethal.
            if(next==Move.Rest && phase==3 && sky!=null && Vector2.Distance(heart.transform.position,center)<3.55f){
                Vector2 side=player==null?Vector2.down:(Vector2)player.transform.position-center;
                if(side.sqrMagnitude<.1f)side=Vector2.down;
                Portal(heart.transform.position,true);shell.Move(center+side.normalized*3.9f);Portal(heart.transform.position,false);
            }
            start=heart.transform.position;landing=start;
            aim=player==null?center:(Vector2)player.transform.position;
            facing=aim.x<start.x;
            Vector2 dir=(aim-start).normalized;
            if(dir.sqrMagnitude<.1f)dir=Vector2.right;
            if(portalStep && heart.hurtBoxCollider!=null)heart.hurtBoxCollider.enabled=true;
            portalStep=false;
            Guard(next!=Move.Rest || (phase==1 && sealedGlass));
            wind=.53f;recovery=.19f;
            switch(move){
                case Move.Pendulum:case Move.RewindCut:case Move.Lunge:case Move.Scythe:case Move.Cross:case Move.Bellfall:case Move.GateCut:case Move.Reversal:
                    PreparePage(dir);break;
                case Move.Fold:
                    wind=.86f;recovery=.32f;OpenFold(dir);break;
                case Move.Volley:
                    wind=.59f;recovery=.26f;
                    guide=ElderArt.Part(transform,"Held chaos",Sphere(),start+dir*.65f,.72f,24);break;
                case Move.Mirrors:wind=.61f;recovery=.28f;break;
                case Move.Ward:wind=.31f;recovery=.19f;break;
                case Move.Sun:case Move.Horizon:
                    wind=1.32f;recovery=.32f;
                    SoundManager.PlayAudio("CrestSpinUp");break;
                case Move.Step:
                    anchor=start;
                    float flank=phase==3?1.55f:3.4f;
                    landing=ClampArena(aim+new Vector2(-dir.y,dir.x)*(sequence%2==0?flank:-flank));
                    portalStep=(++steps%2)==0 || (landing-start).sqrMagnitude>32;
                    if(portalStep)Portal(start,true);
                    wind=portalStep?.55f:.44f;recovery=.12f;break;
                case Move.Rift:
                    landing=ClampArena(aim+dir*1.3f);wind=.55f;recovery=.21f;
                    if(phase==3){wind=.73f;recovery=.62f;PrepareThrust(dir);}
                    else GuideDisk(landing,.72f);
                    break;
                case Move.Return:
                    landing=ClampArena(anchor);
                    if(phase==3 && Vector2.Distance(landing,aim)>3f)landing=ClampArena(aim-dir*1.6f);
                    wind=.48f;recovery=.20f;GuideDisk(landing,.72f);break;
                case Move.Sweep:
                    wind=.46f;recovery=.27f;GuideDisk(start,2.5f);break;
                case Move.Compass:
                    wind=.87f;recovery=.35f;GuideDisk(aim,3.25f);break;
                case Move.Sand:
                    wind=.48f;recovery=.2f;
                    GuideDisk(aim,phase==1?2.05f:1.13f);
                    break;
                case Move.Rest:
                    wind=phase==3?2.5f:.48f;recovery=0;
                    restTick=0;interrupted=false;break;
            }
        }
        private void GuideDisk(Vector2 at,float radius){
            guide=ElderArt.Part(transform,"Cast circle",ClockElderArt.Ring,at,2.08f*radius,21,true);
        }
        private void TickPattern(Player player,float dt){
            if(phase==3){
                RecordTrail(player,dt);
                // A faster bar should fit more attacks into the same real time.
                if(move!=Move.Rest && move!=Move.Sun && move!=Move.Horizon)
                    comboTime+=Mathf.Min(Time.deltaTime,.1f);
                if(move==Move.Rest){
                    dt=Time.deltaTime;
                    if(interrupted)beat=wind;
                    else {DriftAtRest(dt);HealAtRest(dt);}
                }else if(page==1 && (move==Move.Lunge || move==Move.Scythe))dt=Time.deltaTime;
                else dt*=Tempo[page]*1.08f;
            }
            beat+=dt;
            float t=Mathf.Clamp01(beat/wind);
            if(guide!=null){

                guide.color=new Color(1,.78f,1,.36f+.55f*t);
            }
            if(phase==3)PageMotion(t);
            if(!fired && beat>=wind){
                fired=true;
                if(guide!=null)Destroy(guide.gameObject);
                Fire();
            }
            float release=Mathf.Clamp01((beat-wind)/Mathf.Max(.001f,recovery));
            var pose=ElderPose.Raise;
            float spin=phase==3 && !fired && (move==Move.Sun || move==Move.Horizon || move==Move.Bellfall || move==Move.RewindCut)?t:-1;
            if(move==Move.Step){
                pose=ElderPose.Stride;spin=-1;
                if(TravelStep(t))return;
            }else if(move==Move.Rest){
                spin=-1;pose=phase==3?ElderPose.Stride:ElderPose.Rest;
                t=phase==3?Mathf.Repeat(beat*.85f,1):Mathf.Clamp01(beat/.19f);
            }else if(!fired){
                if(move==Move.Compass || move==Move.Lunge || move==Move.Reversal)pose=ElderPose.Kneel;
                if(move==Move.Sun || move==Move.Horizon || move==Move.RewindCut)pose=ElderPose.Invoke;
            }else{
                t=release;pose=ElderPose.Cast;
                if(move==Move.Compass)pose=ElderPose.Rise;
                if(move==Move.Pendulum || move==Move.Sweep || move==Move.Scythe || move==Move.GateCut || move==Move.Cross)pose=ElderPose.Cut;
                if(move==Move.Lunge){
                    pose=ElderPose.Rush;
                    shell.Move(Vector2.Lerp(start,landing,Mathf.Clamp01((beat-wind)/.15f)));
                }
                if((move==Move.Rift && phase!=3) || move==Move.Return){
                    pose=ElderPose.Rush;
                    shell.Move(Vector2.Lerp(start,landing,Mathf.SmoothStep(0,1,t)));
                }
            }
            if(!guarded && stagger>0){pose=ElderPose.Recoil;t=1-stagger/Flinch;}
            motion.Draw(heart.transform.position,facing,pose,t,age,guarded,phase==3,spin);
            if(phase==3 && move==Move.Rest && !interrupted)motion.ShowBreak(heart.transform.position,beat);
            if(beat>=wind+recovery && !(move==Move.Rift && phase==3 && (thrust!=null || marked!=null))){
                if(phase==1)CastNow(First[sequence++%First.Length],player);
                else AdvanceCombo(player);
            }
        }

        private void NextPage(){
            page=(page+(returned?Pages.Length-1:1))%Pages.Length;
            cursor=0;
        }

        private void AdvanceCombo(Player player){
            if(move==Move.Rest){
                comboTime=0;
                NextPage();
                // Switch skies before selecting a new opener so no cast is lost.
                if(pendingHorizon){
                    pendingHorizon=false;
                    CastNow(Move.Horizon,player);
                    return;
                }
            }else if(cursor>=Pages[page].Length){
                NextPage();
            }
            // Each page ends on a safe recovery beat. Chain pages until the
            // attack window is complete, never cut an active move short.
            if(Pages[page][cursor]==Move.Rest && comboTime<(returned?11.5f:10f))
                NextPage();

            sequence++;
            var follow=Pages[page][cursor];
            if(move!=Move.Step && (follow==Move.Sweep || follow==Move.Scythe) &&
               Vector2.Distance(heart.transform.position,player.transform.position)>2.9f){
                CastNow(Move.Step,player);
                return;
            }
            cursor++;
            CastNow(follow,player);
        }
        private void Fire(){
            switch(move){
                case Move.Rest:case Move.Step:return;
                case Move.Pendulum:case Move.RewindCut:case Move.Lunge:case Move.Scythe:case Move.Cross:case Move.Bellfall:case Move.GateCut:case Move.Reversal:
                    FirePage();return;
                case Move.Ward:OpenWard();return;
                case Move.Fold:AddBolt(start,entryDir,7.8f,true);return;
                case Move.Volley:
                    Fan(start,(aim-start).sqrMagnitude>.01f?(aim-start).normalized:Vector2.right,false);return;
                case Move.Mirrors:MirrorAttack(aim);break;
                case Move.Sun:case Move.Horizon:OpenSky(move==Move.Horizon);break;
                case Move.Compass:
                    LayClock(aim);
                    break;
                case Move.Sand:
                    if(phase==1){BurnCircle(aim,2.05f);break;}
                    Sand(aim);
                    {
                        var dir=(aim-start).normalized;
                        Sand(ClampArena(aim+new Vector2(dir.y,-dir.x)*2.45f));
                        Sand(ClampArena(aim+new Vector2(-dir.y,dir.x)*2.45f));
                    }
                    break;
                case Move.Sweep:
                    if(phase==1)BurnCircle(start,2.5f);
                    else Slash(start,start,2.5f,21,true);break;
                case Move.Rift:
                    if(phase==3)LaunchThrust();else Slash(start,landing,.5f,16,false);
                    break;
                default:Slash(start,landing,.55f,move==Move.Return?14:22,false);break;
            }
            SoundManager.PlayWithDistAndSPR(move==Move.Return?"Teleport":"ImpactChaos",start,.55f);
        }
        private void Slash(Vector2 from,Vector2 to,float radius,int damage,bool round){
            Cut(from,to,radius,damage,round,false);
            if(phase!=3)return;
            for(int i=0;i<4;i++){
                float factor=TimeSpaceConfig.FourDDamageMultipliers[i];
                repeats.Add(new RepeatHit{at=age+1+i*.52f,a=from,b=to,radius=radius,round=round,
                    damage=Mathf.Max(1,Mathf.RoundToInt(damage*factor))});
            }
        }
        private void Cut(Vector2 from,Vector2 to,float radius,int damage,bool round,bool echo){
            if(round){
                for(int i=0;i<3;i++)Flash(from,1,5.5f,.29f,i*120,echo);
            }else{
                Vector2 dir=to-from;
                var scar=Flash((from+to)*.5f,1,dir.magnitude+.8f,.32f,Mathf.Atan2(dir.y,dir.x)*Mathf.Rad2Deg-90,echo);
                scar.transform.localScale=new Vector3(1.6f,dir.magnitude*1.18f+.3f,1);
                scar.transform.position-=scar.transform.right*.51f;
            }
            StrikeLine(from,to,radius,damage);
        }
        private void StrikeLine(Vector2 from,Vector2 to,float radius,int damage,bool centerSafe=false){
            foreach(var p in GameController.activePlayers){
                if(p==null || p.IsDead)continue;
                Vector2 at=p.transform.position;
                if(centerSafe && (at-from).sqrMagnitude<.36f)continue;
                if((from==to?(at-from).magnitude:TimeSkillIds.SegmentDistance(at,from,to))<radius)Damage(p,damage);
            }
        }
        private SpriteRenderer Flash(Vector2 at,int row,float size,float length,float angle=0,bool echo=false){
            var image=ElderArt.Part(transform,"Time pulse",ElderArt.Fx(row,0),at,size,8);
            image.transform.rotation=Quaternion.Euler(0,0,angle);
            if(echo)image.color=new Color(.74f,.5f,1,.53f);
            effects.Add(new Effect{image=image,row=row,length=length});return image;
        }
        private void Sand(Vector2 point){
            var field=ElderArt.Part(transform,"Sand Inscription",TimeArt.Sprite("sandfield"),point,2.6f,20,true);
            field.color=new Color(.83f,.54f,1,.38f);
            effects.Add(new Effect{image=field,length=3.1f,sand=true});
        }
        private void Suspend(Player p,float seconds){
            if(p==null || p.IsDead || ArcanaTestPanel.Invincible || p.health.invulnerable || PlayerCoreFreeze.IsFrozen(p))return;
            PlayerCoreFreeze.Hold(p,GetInstanceID());
            stops.Add(new Stop{player=p,end=Time.time+seconds});
            Flash(p.transform.position,4,1.8f,.54f);
        }
        private void TickEffects(float dt){
            TickSky(Mathf.Min(Time.deltaTime,.1f));TickClock(dt);TickArts();TickBolts(Mathf.Min(.1f,Time.deltaTime));
            for(int i=stops.Count-1;i>=0;i--){
                if(Time.time<stops[i].end)continue;
                PlayerCoreFreeze.Release(stops[i].player,GetInstanceID());stops.RemoveAt(i);
            }
            for(int i=repeats.Count-1;i>=0;i--){
                var r=repeats[i];
                if(age<r.at-.27f)continue;
                if(!r.spoke){
                    r.spoke=true;
                    r.echo=ElderArt.Part(transform,"Reprise",KeeperRig.Stand,r.a,.75f,4);
                    r.echo.color=new Color(.72f,.48f,1,.45f);r.echo.flipX=r.b.x>=r.a.x;
                }
                if(age<r.at)continue;
                Destroy(r.echo.gameObject);Cut(r.a,r.b,r.radius,r.damage,r.round,true);repeats.RemoveAt(i);
            }
            for(int i=effects.Count-1;i>=0;i--){
                var e=effects[i];e.t+=dt;
                if(e.sand){
                    var at=e.image.transform.position;
                    e.image.transform.rotation=Quaternion.Euler(0,0,40*e.t);
                    e.image.color=new Color(.82f,.45f,1,e.t<.68f?.38f:.93f);
                    if(e.t>=.68f && e.t<e.length)foreach(var p in GameController.activePlayers){
                        if(p==null || p.IsDead || Vector2.Distance(at,p.transform.position)>1.04f)continue;
                        Damage(p,12);Suspend(p,.70f);e.t=e.length;break;
                    }
                }else e.image.sprite=ElderArt.Fx(e.row,e.t/e.length);
                if(e.t>=e.length){Destroy(e.image.gameObject);effects.RemoveAt(i);}
            }
        }
        private void ReleasePlayers(){
            foreach(var s in stops)PlayerCoreFreeze.Release(s.player,GetInstanceID());
            stops.Clear();
        }
        private void ClearSequence(){
            ClearForecasts();
            // The last glass can break between a portal departure and its arrival.
            if(portalStep && heart!=null && heart.hurtBoxCollider!=null)heart.hurtBoxCollider.enabled=true;
            portalStep=false;
            Guard(false);ReleasePlayers();trailCount=0;trailTime=0;
            foreach(var e in effects)if(e.image!=null)Destroy(e.image.gameObject);
            foreach(var r in repeats)if(r.echo!=null)Destroy(r.echo.gameObject);
            effects.Clear();repeats.Clear();
            if(guide!=null)Destroy(guide.gameObject);
            EndSky();EndClock();EndArts();EndFold();ClearCue();
        }
    }
}
