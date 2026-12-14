using UnityEngine;

namespace ChaosFlame {
    internal sealed partial class ClockElderTrial {
        private enum GroundMove { Step,Staff,Mirrors,Cross,Pyre,Backhand,Return,Wave,Stop,Sever,Reprise }
        // The last cane hit in each string is followed by at least three seconds
        // of other moves before an escape prompt or recovery can start.
        private static readonly GroundMove[][] GroundChains={
            new[]{GroundMove.Cross,GroundMove.Step,GroundMove.Staff,GroundMove.Mirrors,
                GroundMove.Pyre,GroundMove.Return,GroundMove.Wave,GroundMove.Step,GroundMove.Backhand,
                GroundMove.Reprise,GroundMove.Cross,GroundMove.Return,GroundMove.Pyre,GroundMove.Sever,GroundMove.Stop},
            new[]{GroundMove.Mirrors,GroundMove.Wave,GroundMove.Step,GroundMove.Backhand,
                GroundMove.Sever,GroundMove.Return,GroundMove.Pyre,GroundMove.Cross,GroundMove.Step,GroundMove.Staff,
                GroundMove.Mirrors,GroundMove.Reprise,GroundMove.Wave,GroundMove.Step,GroundMove.Sever},
            new[]{GroundMove.Pyre,GroundMove.Step,GroundMove.Sever,GroundMove.Backhand,GroundMove.Return,
                GroundMove.Wave,GroundMove.Cross,GroundMove.Mirrors,GroundMove.Step,GroundMove.Staff,
                GroundMove.Pyre,GroundMove.Sever,GroundMove.Reprise,GroundMove.Step,GroundMove.Wave,GroundMove.Stop},
            new[]{GroundMove.Wave,GroundMove.Step,GroundMove.Staff,GroundMove.Reprise,
                GroundMove.Cross,GroundMove.Sever,GroundMove.Pyre,GroundMove.Step,GroundMove.Backhand,
                GroundMove.Mirrors,GroundMove.Wave,GroundMove.Return,GroundMove.Cross,GroundMove.Step,GroundMove.Sever}
        };
        private bool groundDuel,groundFired;
        private int groundChain,groundIndex;
        private float groundBeat;
        private Vector2 groundAim,groundLand,groundOrigin;
        private GroundMove groundMove;
        private Vector2 PickBank(Player p,bool far){
            var at=(Vector2)p.transform.position-center;
            int side=at.x<0?-1:1;
            if(far)side=-side;
            Vector2 goal=far?new Vector2(side*4.1f,Mathf.Clamp(-at.y*.5f,-5,5)):at;
            Vector2 choice=new Vector2(side*3.2f,0);
            float best=float.MaxValue;
            // Keep the rest pose within reach of melee even beside a stopped hand.
            for(int i=0;i<24;i++){
                var v=goal+Unit(i*Mathf.PI/8)*(i<16?1.73f:2.3f);
                if(v.x*side<1.95f || v.sqrMagnitude>11.6f*11.6f)continue;
                float clearance=5;
                for(int j=0;j<3;j++){
                    var dir=Unit(arrested[j]*Mathf.Deg2Rad);
                    clearance=Mathf.Min(clearance,TimeSkillIds.SegmentDistance(v,dir*1.25f,dir*reach[j]));
                }
                float cost=Mathf.Max(0,1.55f-clearance)*6+Mathf.Abs(v.y-goal.y)*.26f+
                    Mathf.Abs(v.magnitude-6)*.07f+(i<16?0:.36f);
                if(cost<best){best=cost;choice=v;}
            }
            return center+choice;
        }
        private void BeginGroundDuel(Player player){
            groundDuel=true;groundIndex=groundChain=0;
            shell.Move(PickBank(player,true));
            Portal(heart.transform.position,false);
            EnterGroundMove(player);
        }
        private void EnterGroundMove(Player p){
            groundFired=false;groundBeat=0;
            groundOrigin=heart.transform.position;groundAim=p.transform.position;
            groundMove=GroundChains[groundChain][groundIndex];
            facing=groundAim.x<groundOrigin.x;
            if(groundMove==GroundMove.Stop){StartApproach(p);return;}
            if(groundMove==GroundMove.Step || groundMove==GroundMove.Return){
                groundLand=PickBank(p,groundMove==GroundMove.Return);
                Portal(groundOrigin,true);Portal(groundLand,false);
            }else if(groundMove==GroundMove.Sever || groundMove==GroundMove.Reprise){
                PrepareGroundCut(p);
            }else if(groundMove==GroundMove.Cross){
                CrossGaze(p,.73f,23);
            }else if(groundMove==GroundMove.Pyre){
                Mark(p,groundAim,Vector2.zero,1.49f,.86f,24);
                float dx=groundAim.x>center.x?-3.05f:3.05f;
                var near=groundAim+Vector2.right*dx;
                if(Mathf.Abs(near.x-center.x)<1.8f)near=groundAim+Vector2.up*3.04f;
                Mark(p,near,Vector2.zero,1.21f,1.06f,19);
            }else if(groundMove==GroundMove.Wave){
                for(int j=-1;j<=1;j++)
                    Mark(p,groundAim+Vector2.up*(2.86f*j),Vector2.right,.4f,.66f+.12f*Mathf.Abs(j),21);
            }else if(groundMove==GroundMove.Staff || groundMove==GroundMove.Backhand){
                Vector2 dir=(groundAim-groundOrigin).normalized;
                if(dir.sqrMagnitude<.1f)dir=facing?Vector2.left:Vector2.right;
                groundAim=groundOrigin+dir*2.72f;
                var lane=ElderArt.Part(transform,"Cane sweep",CouncilEffects.Lane,(groundOrigin+groundAim)*.5f,2.72f,25,true);
                lane.transform.right=dir;
                lane.transform.localScale=new Vector3(2.72f,1.62f/lane.sprite.bounds.size.y,1);
                guide=lane;
            }
        }
        private void DrawStaff(float t){
            bool backhand=groundMove==GroundMove.Backhand;
            var dir=(groundAim-groundOrigin).normalized;
            float turn=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.37f,.88f,t));
            float angle=(backhand?-1:1)*(facing?-1:1)*Mathf.Lerp(94,-87,turn);
            var grip=groundOrigin+new Vector2(facing?-.26f:.26f,1.06f);
            var tip=grip+(Vector2)(Quaternion.Euler(0,0,angle)*(dir*2.53f));
            ShowCane(tip,grip,2.45f);
            TraceStaff(grip,tip,(backhand?-1:1)*(facing?-1:1),t);
            if(guide!=null)guide.color=new Color(.92f,.7f,1,.28f+.73f*t);
            motion.Draw(groundOrigin,facing,t<.43f?ElderPose.Kneel:ElderPose.Cut,turn,age,false,false);
            if(t>=.625f && !groundFired){
                groundFired=true;
                if(guide!=null)Destroy(guide.gameObject);
                foreach(var player in GameController.activePlayers){
                    if(player==null || player.IsDead || player.health==null || player.health.invulnerable ||
                       player.hurtBoxCollider==null || !player.hurtBoxCollider.enabled || PlayerCoreFreeze.IsFrozen(player) ||
                       TimeSkillIds.SegmentDistance(player.transform.position,groundOrigin,groundAim)>=.81f)continue;
                    if(Damage(player,backhand?27:24))Daze(player,false);
                }
                SoundManager.PlayWithDistAndSPR("ImpactChaos",groundOrigin,.52f);
            }
        }
        private void TickGroundDuel(Player player,float dt){
            if(!guarded){
                hurtBeat=Mathf.Max(0,hurtBeat-dt);
                bool over=WindowOver(dt);
                float t=punishDuration-punishLeft;
                var pose=!sealStunned?ElderPose.Rest:hurtBeat>0?ElderPose.Recoil:ElderPose.Dizzy;
                motion.Draw(heart.transform.position,facing,pose,hurtBeat>0?1-hurtBeat/.14f:Mathf.Repeat(t,1),age,false,false);
                if(!sealStunned)motion.ShowBreak(heart.transform.position,t);
                if(!over)return;
                LockCore();groundChain=(groundChain+1)%GroundChains.Length;groundIndex=0;
                EnterGroundMove(player);return;
            }
            if(groundMove==GroundMove.Stop){
                if(sentences.Count>0){
                    motion.Draw(heart.transform.position,facing,ElderPose.Cut,Mathf.Repeat(groundBeat*4,1),age,true,false);
                    groundBeat+=dt;return;
                }
                OpenCore();motion.ShowBreak(heart.transform.position,0);return;
            }
            // Accelerate attacks and their warnings together. Control, player
            // input, sentence hits and openings remain on the normal game clock.
            float attackDt=dt*(heart.health.CurrentHealthValue<=FinalHealth/4?1.27f:1.20f);
            groundBeat+=attackDt;
            bool shift=groundMove==GroundMove.Step || groundMove==GroundMove.Return;
            bool melee=groundMove==GroundMove.Staff || groundMove==GroundMove.Backhand;
            bool slash=groundMove==GroundMove.Sever || groundMove==GroundMove.Reprise;
            float duration=shift?.38f:melee?(groundMove==GroundMove.Staff?.70f:.64f):
                slash?(groundMove==GroundMove.Reprise?.78f:.73f):
                groundMove==GroundMove.Mirrors?.86f:groundMove==GroundMove.Pyre?.94f:.84f;
            float t0=Mathf.Clamp01(groundBeat/duration);
            if(shift){
                if(t0>=.5f && !groundFired){
                    groundFired=true;shell.Move(groundLand);facing=player.transform.position.x<groundLand.x;
                }
                if(t0>.21f && t0<.65f)motion.Hide();
                else motion.Draw(heart.transform.position,facing,ElderPose.Rush,t0,age,true,false);
            }else if(melee)DrawStaff(t0);
            else if(slash)DrawGroundCut(t0);
            else{
                float spin=groundMove==GroundMove.Mirrors?t0:-1;
                motion.Draw(groundOrigin,facing,t0<.56f?ElderPose.Raise:ElderPose.Cast,t0,age,true,false,spin);
                if(groundMove==GroundMove.Mirrors && !groundFired && t0>=.38f){
                    groundFired=true;MirrorAttack(player.transform.position);
                }
            }
            ImpactImprints(attackDt);
            if(t0<1)return;
            rod.enabled=false;
            if(staffTrail!=null)staffTrail.enabled=false;
            if(++groundIndex<GroundChains[groundChain].Length){
                EnterGroundMove(player);return;
            }
            ClearForecasts();EndArts();
            if(Vector2.Distance(heart.transform.position,player.transform.position)>3.35f ||
                (heart.transform.position.x-center.x)*(player.transform.position.x-center.x)<0){
                Portal(heart.transform.position,true);shell.Move(PickBank(player,false));Portal(heart.transform.position,false);
            }
            OpenCore();
            motion.ShowBreak(heart.transform.position,0);
        }
    }
}
