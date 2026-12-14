using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace ChaosFlame {
    internal sealed partial class ClockElderTrial {
        private bool splitStage,riftLive;
        private float fractureAge;
        private SpriteRenderer chasm,rod,faultGuide;
        private readonly float[] arrested={31,154,241};
        private readonly float[] oldAngles=new float[3];
        private sealed class Bank {
            internal int sign;
            internal bool falling;
            internal float pending,grace;
            internal Vector2 returnTo;
        }
        private readonly Dictionary<Player,Bank> banks=new Dictionary<Player,Bank>();
        private static bool InFall(Player p){
            return p!=null && p.fsm!=null && (p.fsm.currentState is Player.PlayerFallState || p.fsm.currentStateName=="TeleToLoc");
        }
        private static bool InAir(Player p){
            return (p.airborneStat!=null && p.airborneStat.CurrentValue) ||
                (p.fall!=null && p.fall.disableFallTransition);
        }
        private bool ProtectedLanding(Player p){
            return InFall(p) || (banks.TryGetValue(p,out var bank) && (bank.falling || bank.grace>0));
        }
        // A scripted hole keeps the normal Fall state, damage, spin and teleport.
        // The arena's tile grid still has a solid tile at the centre. Restore the
        // wizard to the lip they left, not to that newly missing tile.
        [HarmonyPatch(typeof(Player),"RequestTeleportMoveToLocation")]
        private static class BrokenDialReturn {
            private static void Prefix(Player __instance,ref Vector2 __0){
                var d=duel;
                if(d==null || !d.riftLive || !d.banks.TryGetValue(__instance,out var b) ||
                    !b.falling || !InFall(__instance))return;
                __0=b.returnTo;
                b.falling=false;b.grace=.65f;
            }
        }
        private void CheckBanks(float dt){
            foreach(var p in GameController.activePlayers){
                if(p==null || p.IsDead || p.fall==null || p.fsm==null)continue;
                if(!banks.TryGetValue(p,out var b))banks[p]=b=new Bank();
                Vector2 local=(Vector2)p.transform.position-center;
                if(InFall(p)){b.grace=.55f;continue;}
                if(b.falling){
                    b.pending-=dt;
                    if(b.pending>0)continue;
                    b.falling=false;
                }
                b.grace=Mathf.Max(0,b.grace-dt);
                if(InAir(p))continue;
                if(!DialFracture.OverVoid(local)){
                    b.sign=local.x<0?-1:1;continue;
                }
                if(!riftLive)continue;
                if(b.sign==0)b.sign=local.x<0?-1:1;
                b.returnTo=center+new Vector2(2.42f*b.sign,Mathf.Clamp(local.y,-11.35f,11.35f));
                b.falling=true;b.pending=.35f;
                p.fall.preFallPos=b.returnTo;
                p.fall.TransitionToFall();
            }
        }
        private void StartFracture(Player p){
            splitStage=true;riftLive=false;fractureAge=0;
            LockCore();ClearForecasts();EndArts();motion.Hide();
            foreach(var r in traces)if(r!=null)Destroy(r.gameObject);
            for(int i=0;i<3;i++){
                pendulum[i].enabled=true;
                oldAngles[i]=angles[i];
            }
            beyondSky.pose=2;beyondSky.windup=beyondSky.recoil=0;
            chasm=ElderArt.Part(transform,"Broken dial",DialFracture.Slice(0),center+Vector2.up*DialFracture.Radius,6.25f,11,true);
            chasm.transform.localScale=Vector3.one;chasm.enabled=false;
            rod=ElderArt.Part(transform,"Timekeeper cane",DialFracture.Cane(),center,1,32);
            rod.enabled=false;
            faultGuide=ElderArt.Part(transform,"Fault line",CouncilEffects.Lane,center,1,14,true);
            faultGuide.transform.right=Vector2.up;
            faultGuide.transform.localScale=new Vector3(DialFracture.Radius*2,2.05f/faultGuide.sprite.bounds.size.y,1);
            SoundManager.PlayAudio("CrestSpinUp");
            gauge.Label(ClockElderChoice.Text("时间老人 · 停摆","Father Time · The Last Toll"));
        }
        private void ShowCane(Vector2 tip,Vector2 grip,float thickness){
            rod.enabled=true;rod.transform.position=tip;
            Vector2 d=grip-tip;
            rod.transform.right=d.normalized;
            rod.transform.localScale=new Vector3(d.magnitude,thickness,1);
        }
        private void BreakDial(float t,Player player){
            float draw=Mathf.SmoothStep(0,1,t/.78f);
            float cut=Mathf.Clamp01((t-.85f)/.54f);
            float pull=Mathf.SmoothStep(0,1,(t-1.39f)/.44f);
            var sky=beyondSky;
            sky.windup=draw*(1-cut);
            sky.recoil=Mathf.Sin(cut*Mathf.PI);
            var grip=sky.Source(3);
            for(int i=0;i<3;i++){
                angles[i]=Mathf.LerpAngle(oldAngles[i],arrested[i],draw);
                var r=pendulum[i];
                r.transform.rotation=Quaternion.Euler(0,0,angles[i]);
                r.color=new Color(1,.8f,1,.55f+.38f*cut);
            }
            faultGuide.color=new Color(.87f,.54f,1,Mathf.Clamp01(draw*1.35f)*(1-cut));
            giantGlass.transform.position=center+Vector2.up*(1.1f+draw*1.6f);
            giantGlass.transform.rotation=Quaternion.Euler(0,0,180+540*draw);
            giantGlass.color=new Color(1,1,1,1-draw);
            Vector2 head=center+Vector2.up*(DialFracture.Radius*(1-2*cut));
            var tip=Vector2.Lerp(grip,head,draw*(1-pull));
            if(t>.04f && pull<1)ShowCane(tip,grip,15);
            else rod.enabled=false;
            if(cut>0){
                if(!chasm.enabled){
                    chasm.enabled=true;sky.flare=1;
                    SoundManager.PlayWithDistAndSPR("ImpactChaos",center,.88f);
                }
                chasm.sprite=DialFracture.Slice(cut);
            }
            if(cut>=1 && !riftLive && t>=1.66f){
                riftLive=true;sky.flare=1;giantGlass.enabled=false;
                faultGuide.enabled=false;
                SoundManager.PlayWithDistAndSPR("ChaosLightningCrackle",center,.68f);
            }
            if(t>1.42f)sky.Withdraw(Mathf.SmoothStep(0,1,(t-1.42f)/.77f));
            for(int i=0;i<grains.Length;i++){
                float u=Mathf.Repeat(cut*3.2f+i*.194f,1);
                var g=grains[i];g.enabled=cut>0 && cut<1;
                if(!g.enabled)continue;
                g.transform.position=head+new Vector2((i%2==0?-1:1)*u*(2+i%4*.45f),u*(i%5+1.7f));
                g.transform.localScale=new Vector3(.19f,.095f,1)*(1-u*.61f);
                g.transform.rotation=Quaternion.Euler(0,0,u*330);
                g.color=i%3==0?new Color(.94f,.78f,.53f):new Color(.78f,.62f,1);
            }
            if(t>=2.23f){
                sky.Withdraw(1);sky.pose=-1;sky.windup=sky.recoil=0;
                rod.enabled=false;sweepSpeed=0;
                BeginGroundDuel(player);
            }
        }
        private void TouchStoppedHands(){
            foreach(var p in GameController.activePlayers){
                if(p==null || p.IsDead || ProtectedLanding(p) || InAir(p))continue;
                Vector2 here=(Vector2)p.transform.position-center;
                if(BrokenSecond.Hits(here,arrested[0],0)){Damage(p,28);continue;}
                for(int i=1;i<3;i++){
                    Vector2 axis=Unit(arrested[i]*Mathf.Deg2Rad);
                    if(TimeSkillIds.SegmentDistance(here,axis*1.25f,axis*(reach[i]-.22f))<.28f+i*.065f){
                        Damage(p,28);break;
                    }
                }
            }
        }
        private void TickFracture(Player p,float dt){
            fractureAge+=dt;
            CheckBanks(dt);
            if(!groundDuel){BreakDial(fractureAge,p);return;}
            TouchStoppedHands();
            if(ProtectedLanding(p)){
                foreach(var other in GameController.activePlayers)
                    if(other!=null && !other.IsDead && !ProtectedLanding(other)){p=other;break;}
            }
            if(ProtectedLanding(p))return;
            TickEffects(dt);TickGroundDuel(p,dt);
        }
        private void CloseFracture(){
            StopApproach();EndSentences();
            if(chasm!=null)Destroy(chasm.gameObject);
            if(rod!=null)Destroy(rod.gameObject);
            if(staffTrail!=null)Destroy(staffTrail.gameObject);
            if(faultGuide!=null)Destroy(faultGuide.gameObject);
            banks.Clear();riftLive=splitStage=groundDuel=false;
        }
    }
}
