using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ChaosFlame
{
    internal sealed partial class ClockElderTrial
    {
#if ELDER_TEST
        internal static bool SkipToLast;
        // Practice uses the live phase-three attack, including gravity, falling
        // planets, arrest and ejection. Only the starting health is preset.
        private IEnumerator StartDuelAtHorizon(){
            StartCoroutine(StartDuelMusic());
            StartPhase(3);
            // Wait for the spawned actor's Start to initialise its health, then
            // place it at half health before enabling the scripted damage cap.
            active=false;
            yield return null;
            if(heart==null || heart.health==null)yield break;
            heart.health.CurrentHealthValue=lastHp=FinalHealth/2;
            eclipse=quickened=active=true;pendingHorizon=false;
            var player=System.Array.Find(GameController.activePlayers,p=>p!=null && !p.IsDead);
            CastNow(Move.Horizon,player);
        }
        internal static bool TestAdvance(){
            var d=duel;
            if(d==null || !d.active || d.lastDuel || d.phase<1 || d.phase>3 ||
               d.restoringTwins || ChaosTimeStop.Active || Rewinding || LoadingScreen.loading ||
               (GameUI.dialogManager!=null && GameUI.dialogManager.IsActive))return false;
            d.active=false;
            d.ClearRecovery();d.EndCounter();
            d.ClearAttacks();
            foreach(var unit in d.actors){
                if(unit==null)continue;
                var clone=TimeClone.For(unit);
                if(clone!=null)clone.Despawn();
                else if(unit.GetComponent<ClockElderActor>()!=null)Destroy(unit.gameObject);
            }
            keeper=null;d.actors.Clear();d.heart=null;d.echoSource=null;
            d.beyond=d.returned=true;
            ElderRun.Restore();ElderRun.RestoreCards();
            d.BeginTransition(d.EnterLastTrial());
            return true;
        }
        internal static bool TestKill(Health target,Entity source){
            if(!ArcanaTestPanel.OneShot || !(source is Player player) || TimeClone.IsClone(player) ||
               target==null || target.invulnerable || target.CurrentHealthValue<=0 || target.entityScript==null ||
               !System.Array.Exists(GameController.activePlayers??new Player[0],p=>p==player))return false;
            var unit=target.entityScript;
            if(unit is Player)return ElderContrast.Hostile(unit);
            return ChaosReturnOrb.IsEnemy(player,unit);
        }
#endif
        private bool beyond,lastDuel,captive;
        // Keys are also used by the prison art, portraits and dialogue.
        // Move the whole encounter without remapping the asset tables.
        private static readonly int[] SealOrder={0,4,1,2,3,5};
        private int sealStep,round;
        private CouncilDuel challenger;
        private float cycle,hurtBeat;
        private CouncilPortrait figure,sister;
        private LastBackdrop beyondSky;
        private SpriteRenderer prison,sealFoot,twinFoot;
        private readonly List<Imprint> marks=new List<Imprint>();
        private static readonly string[] SealNames={"磐岩囚笼","永冻之棺","劫火樊笼","雷光锁链","无息风眼","混沌棱镜"};
        private static readonly string[] SealEnglish={"Stone Bastion","Glacial Tomb","Pyre","Storm Chains","Still Eye","Chaos Prism"};
        private sealed class Imprint
        {
            internal SpriteRenderer art;
            internal Vector2 a,b,focus,offset,axis;
            internal Player target;
            internal float follow;
            internal float wind,time,radius;
            internal int power;
            internal bool struck,memory;
        }

        private IEnumerator EnterLastTrial(){
            while(!ClockElderChoice.Beyond("Threshold"))yield return null;
            GameController.PauseAllPlayers(true);
            var white=ElderArt.Part(transform,"Beyond the dial",LastArt.Pixel(),center,60,250);
            for(float t=0;t<.53f;t+=Time.deltaTime){white.color=new Color(1,1,1,t/.53f);yield return null;}
            if(heart!=null)Destroy(heart.gameObject);
            keeper=null;heart=null;motion.Hide();actors.Clear();phase=4;
            beyondSky=new GameObject("The witness").AddComponent<LastBackdrop>();
            center=arenaRoot!=null?(Vector2)arenaRoot.transform.position:center+Vector2.up*.5f;
            beyondSky.transform.SetParent(transform,false);beyondSky.Build(center);
            dial.enabled=false; // the witness already carries the dial
            int i=0;
            foreach(var p in GameController.activePlayers)if(p!=null && !p.IsDead){
                var pt=center+new Vector2(i++*1.4f,-3.3f);p.transform.position=pt;p.rigidbody2D.position=pt;
            }
            for(float t=0;t<.65f;t+=Time.deltaTime){white.color=new Color(1,1,1,1-t/.65f);yield return null;}
            Destroy(white.gameObject);
            sealStep=0;StartProjection();
        }
        private void StartProjection(){
            round=SealOrder[sealStep];echoTurns=0;
            actors.Clear();nextHit.Clear();cycle=0;captive=false;
            sealMax=SealLife[round];lastHp=sealMax;hurtBeat=0;
            heart=Actor("Knight",center,sealMax,null,true);
            rhythm=new KeeperRhythm();
            figure=new CouncilPortrait(transform,round);
            sealFoot=ElderArt.Part(transform,"Frozen hour",CaptiveClock.Face(true,false,1),center+Vector2.down*.17f,3.32f,20,true);
            if(round==3){
                sister=new CouncilPortrait(transform,round,true);
                sealFoot.transform.position+=Vector3.left*1.06f;
                sealFoot.transform.localScale=Vector3.one*2.38f;
                twinFoot=ElderArt.Part(transform,"Frozen hour twin",sealFoot.sprite,center+new Vector2(1.06f,-.17f),2.38f,20,true);
            }
            prison=ElderArt.Part(transform,"Sealed council",LastArt.Prison(round,0),center,2.48f,28);
            Enclose();
            SendEcho();
            gauge.Show(actors,4,false);
            gauge.Label(ClockElderChoice.Text(SealNames[round],SealEnglish[round]));
            GameController.PauseAllPlayers(false);
            Rewinding=false;active=true;
        }
        private static Vector2 Unit(float a)=>new Vector2(Mathf.Cos(a),Mathf.Sin(a));
        private void Mark(Player target,Vector2 point,Vector2 axis,float radius,float delay,int damage){
            bool disc=axis==Vector2.zero;
            bool memory=target==null;
            var m=new Imprint{
                target=target,offset=memory?point:point-(Vector2)target.transform.position,
                follow=memory?0:delay-(disc?.45f:.43f),axis=axis,
                radius=radius,wind=delay,power=damage,memory=memory,
                art=ElderArt.Part(transform,"Echo tell",disc?WitnessTell.Face(0,memory):CouncilEffects.Lane,
                    point,radius*2,25,true)
            };
            if(!disc)m.art.transform.right=axis;
            AimTell(m,point);
            marks.Add(m);
        }
        // Clip the telegraph and its damage together. Side lanes shorten at the rim.
        private void AimTell(Imprint m,Vector2 point){
            float bound=LastBackdrop.FloorRadius-m.radius;
            // Off-axis cuts wholly outside the dial should disappear, not stack at the rim.
            if(m.axis!=Vector2.zero && m.offset.sqrMagnitude>.1f){
                Vector2 normalAxis=new Vector2(-m.axis.y,m.axis.x);
                bool inside=Mathf.Abs(Vector2.Dot(point-center,normalAxis))<bound-.1f;
                m.art.enabled=inside;
                if(!inside){m.a=m.b=m.focus=center;return;}
            }
            if(m.axis==Vector2.zero && !m.memory && m.offset.sqrMagnitude>.1f){
                Vector2 radial=point-m.offset-center;
                float turn=Mathf.InverseLerp(8.1f,11.1f,radial.magnitude);
                if(turn>0){
                    Vector2 tangent=new Vector2(-radial.y,radial.x).normalized;
                    if(Vector2.Dot(tangent,m.offset)<0)tangent=-tangent;
                    point=center+radial+Vector2.Lerp(m.offset.normalized,tangent,turn).normalized*m.offset.magnitude;
                }
            }
            m.focus=center+Vector2.ClampMagnitude(point-center,bound-.06f);
            m.a=m.b=m.focus;
            if(m.axis!=Vector2.zero){
                float along=Vector2.Dot(center-m.focus,m.axis);
                var normal=m.focus+m.axis*along-center;
                float span=Mathf.Sqrt(Mathf.Max(0,bound*bound-normal.sqrMagnitude));
                m.a+=m.axis*Mathf.Max(-12,along-span);
                m.b+=m.axis*Mathf.Min(12,along+span);
                m.art.transform.localScale=new Vector3(Vector2.Distance(m.a,m.b),m.radius*2/m.art.sprite.bounds.size.y,1);
            }
            m.art.transform.position=(m.a+m.b)*.5f;
        }
        private void ImpactImprints(float dt){
            bool audio=false,flame=false;
            for(int i=marks.Count-1;i>=0;i--){
                var m=marks[i];
                if(m.time<m.follow && m.target!=null && !m.target.IsDead)
                    AimTell(m,(Vector2)m.target.transform.position+m.offset);
                m.time+=dt;
                if(m.time>m.wind+.18f){
                    Destroy(m.art.gameObject);marks.RemoveAt(i);continue;
                }
                if(!m.art.enabled)continue;
                bool disc=m.axis==Vector2.zero;
                float charge=Mathf.Clamp01(m.time/m.wind);
                float fade=1-Mathf.Clamp01((m.time-m.wind)/.18f);
                if(disc){
                    m.art.sprite=WitnessTell.Face(charge,m.memory);
                    m.art.color=new Color(1,1,1,fade);
                }else{
                    var color=m.time<m.follow?new Color(.74f,.49f,1,.64f):
                        Color.Lerp(new Color(.96f,.67f,1,.94f),Color.white,Mathf.Pow(charge,5));
                    color.a*=fade;
                    m.art.color=color;
                }
                if(m.struck || m.time<m.wind)continue;
                m.struck=true;
                if(m.memory){
                    Flash(m.a+Vector2.up*.36f,5,2.9f,.28f);
                    ChaosBurst.Spawn(m.a,6);
                }else{
                    beyondSky.flare=1;
                    if(splitStage){
                        ArcanaPixels.CannonFlash((Vector2)heart.transform.position+Vector2.up*1.4f,m.focus);
                    }else{
                        int origin=beyondSky.pose==0?0:beyondSky.pose+1;
                        ArcanaPixels.CannonFlash(beyondSky.Source(origin),m.focus);
                        if(origin==0)ArcanaPixels.CannonFlash(beyondSky.Source(1),m.focus);
                    }
                }
                StrikeLine(m.a,m.b,m.radius,m.power);
                audio=true;
                if(disc){
                    BurnCircle(m.a,m.radius,phase==4?1.1f:m.memory?1.18f:1.74f);flame=true;
                }else{
                    ArcanaPixels.CannonFlash(m.a,m.b);
                    Flash(m.focus,2,1.85f,.17f);
                }
            }
            if(audio)SoundManager.PlayWithDistAndSPR(flame?"MageFireballRelease":CouncilEffects.Sound(5),center,.46f);
        }
        private void DrawCaptives(Vector2 at,float frame,Color tint){
            var side=sister==null?Vector2.zero:Vector2.right*1.06f;
            figure.Draw(at-side,0,frame,tint,false);
            if(sister!=null)sister.Draw(at+side,0,frame,tint,true);
        }
        private void TickLastTrial(Player player,float dt){
            cycle+=dt;
            if(!Alive(heart)){
                active=false;EndAssist();GameController.PauseAllPlayers(true);gauge.Clear();
                StartCoroutine(FreeCouncil());return;
            }
            if(!captive && challenger.Tick(dt)){
                var departure=challenger.Spot;
                challenger.Retire();challenger=null;
                Portal(departure,true);
                beyondSky.flare=1;
                EndAssist();captive=true;OpenCore();
            }else if(captive && WindowOver(dt)){
                // Leave the same actor, health bar and life in place for the rematch.
                SendEcho();
            }
            if(!captive)TickAssist(player,dt);
            TickEffects(dt);
            int hp=heart.health.CurrentHealthValue;
            hurtBeat=Mathf.Max(0,hurtBeat-dt);
            DrawCaptives(center+Vector2.right*(hurtBeat*Mathf.Sin(cycle*90)),.2f,
                sealStunned?new Color(1,.78f,.68f):captive?Color.white:new Color(.79f,.81f,.93f));
            DrawFoot(sealFoot);
            if(twinFoot!=null)DrawFoot(twinFoot);
            DrawPrison(hp);
        }
        private IEnumerator FreeCouncil(){
            // This coroutine only starts when the central seal dies, never on an echo retreat.
            LootManager.DropHealth(center+Vector2.down*.8f,2);
            LootManager.DropPlat(center,25);
            if(challenger!=null){challenger.Retire();challenger=null;}
            if(prison!=null){
                for(int i=0;i<12;i++){
                    var chip=ElderArt.Part(transform,"Seal fragment",LastArt.Pixel(),center+Vector2.up*1.3f,.16f,31);
                    chip.color=LastArt.Tone[round];
                    chip.gameObject.AddComponent<SealChip>().Launch(Unit(i*Mathf.PI/6f)*(2.4f+i%4),i);
                }
                Destroy(prison.gameObject);
            }
            if(heart!=null)Destroy(heart.gameObject);
            beyondSky.flare=1;SoundManager.PlayAudio("ImpactChaos");
            ChaosBurst.Spawn(center+Vector2.up,15);
            for(float t=0;t<.54f;t+=Time.deltaTime){
                DrawCaptives(center,t,Color.white);TickEffects(Time.deltaTime);yield return null;
            }
            while(!ClockElderChoice.Beyond("Free"+round))yield return null;
            GameController.PauseAllPlayers(true);
            Portal(center,true);
            for(float t=0;t<.4f;t+=Time.deltaTime){
                DrawCaptives(center+Vector2.up*t,t,new Color(1,1,1,Mathf.Clamp01(1-t/.4f)));yield return null;
            }
            ClearProjection();
            if(++sealStep<SealOrder.Length){StartProjection();yield break;}
            Portal(center,false);
            motion.Hide();beyondSky.flare=1;
            while(!ClockElderChoice.Beyond("DuelLast"))yield return null;
            lastDuel=returned=true;GameController.PauseAllPlayers(false);Rewinding=false;
            StartPhase(3);
        }
        private void ClearForecasts(){
            foreach(var mark in marks)if(mark.art!=null)Destroy(mark.art.gameObject);
            marks.Clear();
        }
        private void ClearProjection(){
            if(challenger!=null){challenger.Retire();challenger=null;}
            if(figure!=null && figure.root!=null)Destroy(figure.root.gameObject);figure=null;
            if(sister!=null && sister.root!=null)Destroy(sister.root.gameObject);sister=null;
            if(twinFoot!=null)Destroy(twinFoot.gameObject);twinFoot=null;
            if(prison!=null)Destroy(prison.gameObject);
            if(sealFoot!=null)Destroy(sealFoot.gameObject);
            ClearForecasts();
        }
        private IEnumerator OpenMuseum(){
            motion.Hide();
            ClearGiant();
            ChaosBurst.Spawn(center+Vector2.up,18);
            beyondSky.flare=1;
            for(float t=0;t<1;t+=Time.deltaTime){beyondSky.fade=Mathf.SmoothStep(0,1,t);yield return null;}
            while(!ClockElderChoice.Beyond("Truth"))yield return null;
            GameController.PauseAllPlayers(true);Portal(center,false);
            var door=FoldGatePair.CreateGateVisual(transform,"Passage to museum",center+Vector2.up,Vector2.right,Color.white);
            var party=GameController.activePlayers;
            var from=System.Array.ConvertAll(party,p=>p==null?center:(Vector2)p.transform.position);
            for(float t=0;t<1.4f;t+=Time.deltaTime){
                for(int i=0;i<party.Length;i++){
                    var p=party[i];if(p==null || p.IsDead)continue;
                    var pt=Vector2.Lerp(from[i],center,Mathf.SmoothStep(0,1,t/1.35f));p.transform.position=pt;p.rigidbody2D.position=pt;
                }
                yield return null;
            }
            Destroy(door.gameObject);
            Rewinding=false;GameController.PauseAllPlayers(false);
            // Capture the actual combat outfit and six spell slots before the run resets.
            LastMuseum.Arrive();
            ElderRun.Victory();RunData.EndRun();GameController.LoadLevel("Epilogue");
        }
    }
}
