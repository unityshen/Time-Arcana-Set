using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace ChaosFlame
{
    internal sealed partial class ClockElderTrial : MonoBehaviour
    {
        private Vector2 center;
        private LoopNpc elder;
        private Animator animationDriver;
        private SpriteRenderer dial;
        private ElderGauge gauge;
        private bool returned,quickened;
        private ElderMotion motion;
        private ClockElderActor shell;
        private GameObject nativeAura;
        private SpriteRenderer fury;
        private TimeClone survivor;
        private bool lone;
        private Transform nativeGlass;
        private float exposed,echoDue;
        private Entity echoSource;
        private const float Flinch=.22f;
        private int lastHp;
        private float stagger;
        private static Enemy keeper;
        internal static bool IsKeeper(Entity e)=>!ReferenceEquals(e,null) && ReferenceEquals(e,keeper);
        internal static bool Protected(MonoBehaviour e)=>ReferenceEquals(e,keeper) && keeper!=null &&
            keeper.health!=null && (keeper.health.invulnerable || keeper.health.ignoreHurtVarStat.CurrentValue);
        private int FinalHealth=>lastDuel?1920:returned?1200:800;
        private const float Opening=2.6f,RecoilTime=.22f;
        private int sealRound;
        internal static bool Rewinding {get;private set;}
        private readonly List<Entity> actors=new List<Entity>();
        private readonly List<SpriteRenderer> hands=new List<SpriteRenderer>();
        private readonly Dictionary<Player,float> nextHit=new Dictionary<Player,float>();

        private int phase;
        private bool sealedGlass,active;
        private float age,turn;
        private Enemy heart;

        internal static bool Begin(LoopNpc npc)
        {
            var room=FindObjectOfType<FinalBossRoomEventHandler>();
            var sura=FindObjectOfType<FinalBoss>();
            var arena=GameObject.Find("FinalBossArena");
            if(room==null || sura==null || arena==null || room.GetComponent<ClockElderTrial>()!=null ||
                GameController.activePlayers==null || GameController.activePlayers.Length==0)return false;
            var trial=room.gameObject.AddComponent<ClockElderTrial>();
            duel=trial;
            trial.beyond=TimeMedal.Earned && System.Array.Exists(GameController.activePlayers,p=>TimeMedal.Has(p));
            trial.eraserCategory=sura.skillCategory;trial.elder=npc;
            trial.animationDriver=npc.GetComponentInChildren<Animator>();
            ElderRun.Enter(ClockElderVisit.Practice);
            trial.center=(Vector3)AccessTools.Field(typeof(BossRoomEventHandler),"bossSpawnPosition").GetValue(room);
            room.StopAllCoroutines();room.enabled=false;
            foreach(var col in room.GetComponents<Collider2D>())col.enabled=false;
            trial.nativeAura=AccessTools.Field(typeof(FinalBoss),"superAuraObj")?.GetValue(sura) as GameObject;
            trial.nativeGlass=AccessTools.Field(typeof(LoopNpc),"hourglassTrans")?.GetValue(npc) as Transform;
            
            trial.PreloadMusic();
            sura.gameObject.SetActive(false);
            trial.arenaRoot=arena;
            trial.torchRoot=GameObject.Find("FinalBossStage/Lights")??GameObject.Find("Lights");
            npc.enabled=false;
            foreach(var hitbox in npc.GetComponentsInChildren<Collider2D>())hitbox.enabled=false;
            npc.transform.position=trial.center;
            trial.motion=new ElderMotion(trial.transform,trial.center,npc.sprite);
            npc.gameObject.SetActive(false);
            trial.motion.Draw(trial.center,false,ElderPose.Rest,0,0,false,false);
            trial.gauge=room.gameObject.AddComponent<ElderGauge>();
            int i=0;
            foreach(var p in GameController.activePlayers){
                if(p==null||p.IsDead)continue;
                Vector2 point=trial.center+new Vector2((i++-(GameController.activePlayers.Length-1)*.5f)*1.6f,-3.4f);
                if(!p.TeleportToArea(point,false,false,false)){p.transform.position=point;p.rigidbody2D.position=point;}
            }
            var floor=ClockElderArt.Place(trial.transform,"Thirteenth hour",ClockElderArt.Dial,trial.center,26.4f,true,12);
            floor.enabled=false;
            trial.dial=floor;
            trial.StartCoroutine(trial.Greeting());
            return true;
        }

        private float trialIntro;
        private IEnumerator Greeting()
        {
            yield return StartCoroutine(RaiseArena());
            while(!ClockElderChoice.AdvanceGreeting()){
                trialIntro+=Time.deltaTime;
                motion.Draw(center,false,trialIntro<.72f?ElderPose.Bow:ElderPose.Rest,trialIntro<.72f?Mathf.Sin(trialIntro*4.36f):Mathf.Repeat(trialIntro*.75f,1),0,false,false);
                yield return null;
            }
            #if ELDER_TEST
            if(ClockElderVisit.SkipToHorizon){
                ClockElderVisit.SkipToHorizon=false;
                yield return StartCoroutine(StartDuelAtHorizon());
                yield break;
            }
            if(SkipToLast){
                SkipToLast=false;returned=true;StartCoroutine(StartDuelMusic());
                ElderRun.Restore();ElderRun.RestoreCards();
                BeginTransition(EnterLastTrial());yield break;
            }
            #endif
            StartPhase(1);
            StartCoroutine(StartDuelMusic());
        }

        private Enemy Actor(string prefab,Vector2 pos,int hp,Sprite skin,bool fixedActor)
        {
            var e=Enemy.Spawn(prefab,pos,null,false,true,false,false,true);
            e.gameObject.SetActive(true);
            var shell=e.gameObject.AddComponent<ClockElderActor>();
            shell.Configure(e,hp,skin,fixedActor);
            actors.Add(e);return e;
        }

        private void Animate(string state){
            if(animationDriver==null || !animationDriver.isActiveAndEnabled || animationDriver.runtimeAnimatorController==null || animationDriver.layerCount==0)return;
            int hash=Animator.StringToHash(state);
            if(animationDriver.HasState(0,hash))animationDriver.Play(hash,0,0);
        }
        private void ClearAttacks(){
            foreach(var h in hands)if(h!=null)Destroy(h.gameObject);
            if(hub!=null)Destroy(hub.gameObject);
            hands.Clear();ClearSequence();motion?.Hide();
            if(fury!=null)Destroy(fury.gameObject);
            if(nativeAura!=null && lone)nativeAura.SetActive(false);
        }
        private void StartPhase(int next){
            ClearAttacks();actors.Clear();nextHit.Clear();phase=next;age=turn=exposed=0;active=true;
            elder.gameObject.SetActive(false);
            dial.color=new Color(.85f,.75f,.92f,next==1?.52f:.095f);
            echoSource=null;
            if(next==2){
                echoDue=2.65f;
                SpawnEcho(-1);SpawnEcho(1);TrackEchoes();
            }else{
                heart=Actor("Knight",center,next==1?600:FinalHealth,null,true);
                rhythm=new KeeperRhythm();steps=0;keeper=heart;lastHp=heart.health.CurrentHealthValue;stagger=0;
                shell=heart.GetComponent<ClockElderActor>();
                if(next==1){sealRound=0;BindSeals();}
                else{
                    quickened=returned;
                }
                if(lastDuel)BeginGiant();
                else ResetPattern();
            }
            gauge.Show(actors,next,returned);
            if(lastDuel)gauge.Label(ClockElderChoice.Text("时间老人 · 最后一刻","Father Time · The Last Second"));
        }
        private void BindSeals(){
            
            if(actors.Count>1)actors.RemoveRange(1,actors.Count-1);
            sealRound++;droppedGlass=0;heart.health.invulnerable=sealedGlass=true;
            for(int i=0;i<4;i++){
                var pos=center+new Vector2((i%2==0?-1:1)*4.35f,(i<2?-1:1)*2.92f);
                Actor("Knight",pos,31,KeeperRig.Glass,true);
                Flash(pos,3,2.2f,.5f);
            }
            hub=ClockElderArt.Place(transform,"Brass pivot",ClockElderArt.Hub,center,1.36f,true,19);
            for(int i=0;i<2;i++){
                var hand=ClockElderArt.Place(transform,"Clock hand",i==0?ClockElderArt.Hour:ClockElderArt.Hand,center,Lengths[i],true,15+i);
                var size=hand.transform.localScale;size.y=i==0?6.2f:7.35f;hand.transform.localScale=size;

                hands.Add(hand);
            }
        }
        private SpriteRenderer hub;
        private static readonly float[] Lengths={7.7f,11.6f};
        private static float HandTempo(int hp)=>hp<180?1.50f:hp<300?1.35f:hp<450?1.25f:1f;
        private static readonly float[] Rates={-23,-37};
        private static readonly int[] HandDamage={30,22,14};

        private static Player EchoSource(int side){
            var players=GameController.activePlayers;
            return side<0?System.Array.Find(players,p=>p!=null && !p.IsDead):
                          System.Array.FindLast(players,p=>p!=null && !p.IsDead);
        }
        private void SpawnEcho(int side)
        {
            var source=EchoSource(side);
            var position=center+Vector2.right*(side*2.8f);
            var options=new TimeCloneOptions{DamageScale=1.03f,NoOverdrive=true,ElderMirror=true,
                CustomTint=side<0?new Color(1,.80f,.72f):new Color(1,.67f,.92f)};
            int hp=source==null?333:Mathf.Max(3,Mathf.RoundToInt(Mathf.CeilToInt(source.health.healthStat.ModifiedValue*1.02f)*2f/3f));
            TimeClone echo=null;
            try{
                if(source!=null)echo=TimeClone.SpawnConfigured(source,position,true,hp,options);
            }catch(System.Exception ex){
                ChaosFlamePlugin.Log.LogWarning("Mirror kit unavailable: "+ex.GetBaseException().Message);
            }
            if(echo!=null){actors.Add(echo.Actor);return;}
            ChaosFlamePlugin.Log.LogWarning("Clock elder: using a duelist for a loadout that could not be mirrored.");
            Actor("Contestant",position,hp,null,false);
        }

        private static bool Alive(Entity e)=>e!=null && e.health!=null && e.health.CurrentHealthValue>0 && e.gameObject.activeInHierarchy;
        private float Pace=>phase==1?1.35f:phase==2?1.2f:returned?1.57f:quickened?1.31f:1.07f;
        private void TickTwins(float dt){
            Entity last=null;int count=0;
            foreach(var e in actors)if(Alive(e)){count++;last=e;}
            if(age<.4f)return;
            if(count==0){BeginTransition(LastSeconds());return;}
            if(CheckRecovery())return;
            echoSource=last;
            if(age>=echoDue){
                var target=System.Array.Find(GameController.activePlayers,p=>p!=null && !p.IsDead);
                if(target!=null)MirrorAttack(target.transform.position);
                echoDue=age+(count==1?4.45f:5.7f);
            }
            TickArts();
            if(count!=1)return;
            if(!lone){
                lone=true;survivor=TimeClone.For(last);
                survivor?.Enrage();
                if(nativeAura!=null){
                    nativeAura.transform.SetParent(transform,true);
                    nativeAura.SetActive(true);
                }
                fury=ElderArt.Part(transform,"Chaos mantle",ElderArt.Fx(0,0),last.transform.position,3.5f,7);
                SoundManager.PlayAudio("CrestSpinUp");ChaosBurst.Spawn(last.transform.position,12);
            }
            if(nativeAura!=null)nativeAura.transform.position=last.transform.position;
            fury.transform.position=last.transform.position+Vector3.up*.91f;
            fury.sprite=ElderArt.Fx(0,Mathf.Repeat(age*1.6f,1));
            fury.color=new Color(1,.87f,1,.62f);
        }
        private void Update(){
            if(dazedPlayers.Count!=0)TickDazes();
            if(active && struggle!=null){TickApproach(Mathf.Min(.1f,Time.deltaTime));return;}
            if(!active || ChaosTimeStop.Active || Time.deltaTime<=0)return;
            var party=GameController.activePlayers;
            if(party==null)return;
            var player=System.Array.Find(party,p=>p!=null && !p.IsDead);
            if(player==null){
                active=false;EndDuelMusic();ClearProjection();ClearGiant();
                ClearAttacks();gauge.Clear();
                ElderRun.Restore();ElderRun.RestoreCards();return;
            }
            if(phase==4){TickLastTrial(player,Mathf.Min(.1f,Time.deltaTime));return;}
            float dt=Mathf.Min(Time.deltaTime,.1f)*Pace;
            if(phase==2){age+=dt;TickTwins(dt);return;}
            if(phase==1 && sealedGlass)CheckGlass();
            if(!Alive(heart)){
                keeper=null;BeginTransition(lastDuel?OpenMuseum():LastSeconds());
                return;
            }
            if(lastDuel){TickGiant(player,Mathf.Min(.1f,Time.deltaTime));return;}
            if(phase==3 && !eclipse && heart.health.CurrentHealthValue<=FinalHealth/2){
                eclipse=quickened=true;
                EndSky();pendingHorizon=true;
            }
            if(!guarded && stagger<=0 && lastHp>heart.health.CurrentHealthValue)stagger=Flinch;
            lastHp=heart.health.CurrentHealthValue;
            stagger=Mathf.Max(0,stagger-dt);
            age+=dt;
            bool capped=!guarded && allowance<=0;
            if(capped && phase==3)interrupted=true;
            bool dazed=!capped && rhythm.Advance(heart,Time.deltaTime,phase==1?1.15f:1.35f);
            if(dazed && phase==3){
                interrupted=true;
                motion.Draw(heart.transform.position,facing,stagger>0?ElderPose.Recoil:ElderPose.Dizzy,
                    stagger>0?1-stagger/Flinch:Mathf.Repeat(age*1.4f,1),age,false,true);
                TickEffects(dt);return;
            }
            if(phase==1){
                if(sealedGlass && !Alive(actors[1]) && !Alive(actors[2]) && !Alive(actors[3]) && !Alive(actors[4])){
                    ClearAttacks();sealedGlass=heart.health.invulnerable=false;exposed=Opening;
                    Guard(false);Flash(heart.transform.position,5,3.5f,.45f);
                    SoundManager.PlayWithDistAndSPR("ImpactChaos",center,.8f);
                }
                if(!sealedGlass){
                    exposed-=Time.deltaTime;TickEffects(dt);
                    motion.Draw(heart.transform.position,false,stagger>0 || exposed>Opening-RecoilTime?ElderPose.Recoil:ElderPose.Dizzy,
                        stagger>0?1-stagger/Flinch:exposed>Opening-RecoilTime?(Opening-exposed)/RecoilTime:Mathf.Repeat(age*1.4f,1),age,false,false);
                    if(capped || (exposed<=0 && !dazed)){shell.Move(center);BindSeals();ResetPattern();turn=0;}
                    return;
                }
                turn+=dt*HandTempo(heart.health.CurrentHealthValue);
                for(int i=0;i<hands.Count;i++){
                    var h=hands[i];if(!h.enabled)continue;h.transform.rotation=Quaternion.Euler(0,0,turn*Rates[i]+120*i);
                    if(turn<1.1f)continue;
                    StrikeLine(center,center+(Vector2)h.transform.right*Lengths[i],i==0?.34f:.27f,i==0?100:50,true);
                }
            }else if(pendingHorizon && move!=Move.Rest && marked==null && thrust==null){
                pendingHorizon=false;
                CastNow(Move.Horizon,player);
            }
            TickPattern(player,dt);
            TickEffects(dt);
        }
        private void LateUpdate(){
            challenger?.Tint();
            PinCaught();
            if(Rewinding && !returningHome && nativeGlass!=null && nativeGlass.gameObject.activeInHierarchy)
                nativeGlass.position=center+Vector2.up*2.5f;
        }

        private void BeginTransition(IEnumerator sequence){
            active=false;
            if(phase==3 && returned && (!beyond || lastDuel))EndDuelMusic();
            ClearAttacks();gauge.Clear();Rewinding=true;
            GameController.PauseAllPlayers(true);
            StartCoroutine(sequence);
        }

        private IEnumerator Rewind(bool second){
            if(heart!=null)Destroy(heart.gameObject);
            elder.gameObject.SetActive(true);elder.transform.position=center;
            if(animationDriver!=null)animationDriver.speed=1;
            Animate("Hourglass");SoundManager.PlayAudio("CrestSpinUp");
            yield return new WaitForSeconds(.65f);
            Animate("HourglassSpin");
            var rewindFace=ClockElderArt.Place(transform,"Reversal",ClockElderArt.Dial,center,15,true,24);
            var ghostHand=ClockElderArt.Place(transform,"Reverse seconds",ClockElderArt.Hand,center,7,true,25);
            ghostHand.transform.localScale=new Vector3(7,6,1);
            float elapsed=0;
            while(elapsed<1.35f){
                elapsed+=Time.deltaTime;
                float t=Mathf.Clamp01(elapsed/1.35f);
                float ease=Mathf.SmoothStep(0,1,t);
                float pulse=Mathf.Sin(t*Mathf.PI);
                dial.transform.rotation=Quaternion.Euler(0,0,360*ease);
                dial.color=new Color(.86f,.67f,1,.36f+.54f*pulse);
                rewindFace.transform.localScale=Vector3.one*Mathf.Lerp(18,1.5f,ease);
                rewindFace.transform.rotation=Quaternion.Euler(0,0,180*ease);
                ghostHand.transform.localScale=new Vector3(8.5f-8*ease,6*(1-ease),1);
                ghostHand.transform.rotation=Quaternion.Euler(0,0,90+720*ease);
                rewindFace.color=ghostHand.color=new Color(.9f,.73f,1,pulse);

                yield return null;
            }
            Destroy(rewindFace.gameObject);Destroy(ghostHand.gameObject);
            int i=0;
            foreach(var p in GameController.activePlayers)if(p!=null && !p.IsDead){
                var pos=center+new Vector2(i++*1.3f,-2.65f);
                p.rigidbody2D.position=pos;p.transform.position=pos;
                ChaosBurst.Spawn(pos,10);
            }
            if(second){returned=true;ElderRun.Restore();}
            else ElderRun.Rewind();
            Animate("Rest");GameController.PauseAllPlayers(false);
            Rewinding=false;StartPhase(3);
        }

        private void OnDestroy(){
            Rewinding=false;
            if(ReferenceEquals(duel,this)){duel=null;keeper=null;}
            StopApproach();EndSentences();ClearProjection();ReleasePlayers();EndCounter();EndSky();ClearRecovery();
            if(!LoadingScreen.loading)EndDuelMusic();
            if(gauge!=null)gauge.Clear();
        }
        private AttackInfo sentenceHit;
        private Player sentenceTarget;
        internal static bool IsSentenceHit(Player player,AttackInfo hit){
            return duel!=null && duel.active && hit!=null && ReferenceEquals(duel.sentenceTarget,player)
                && ReferenceEquals(duel.sentenceHit,hit);
        }
        private bool Damage(Player p,int value,bool pulse=false,bool burn=false,bool sentence=false)
        {
            var source=phase==2?echoSource:heart;
            if((splitStage && ProtectedLanding(p)) || source==null || p.health==null || value<=0 || p.IsDead || p.GetComponent<SingularityCapture>()!=null || (!pulse && nextHit.TryGetValue(p,out float t) && Time.time<t))return false;
            if(!pulse)nextHit[p]=Time.time+(phase==3?.44f:.48f);
            var hit=new AttackInfo{entity=source,gameObject=source.gameObject,skillCategory=source.skillCategory,skillID="ClockElderHazard",damage=phase==1?Mathf.RoundToInt(value*1.5f):phase==3 && !pulse?Mathf.RoundToInt(value*1.10f):value,
                burnChance=burn?1:0,burnLevel=1,isDamageOverride=true,elementType=ElementType.Chaos,attackerPosition=center,targetPosition=p.transform.position,canHitStun=false};
            // Health.TakeDamage's return value does not report a landed player hit.
            // Compare both pools after relics, evasion and immunity have resolved.
            int before=p.health.CurrentHealthValue,shield=p.health.CurrentShieldValue;
            if(!sentence)p.health.TakeDamage(hit,source,critPreCalculated:true);
            else{
                // Authorize only this attack on this captive. Re-entrant relics,
                // other attacks and friendly black holes do not inherit it.
                sentenceHit=hit;sentenceTarget=p;
                try{p.health.TakeDamage(hit,source,critPreCalculated:true);}
                finally{sentenceTarget=null;sentenceHit=null;}
            }
            return p!=null && p.health!=null &&
                (p.health.CurrentHealthValue<before || p.health.CurrentShieldValue<shield);
        }
    }

    internal sealed class ClockElderActor : MonoBehaviour
    {
        private Enemy enemy;
        private int maximum;
        private bool anchored;
        private Vector2 anchor;
        private SandSeal seal;
        internal void Configure(Enemy e,int hp,Sprite sprite,bool fixedActor){
            enemy=e;maximum=hp;anchored=fixedActor;anchor=e.transform.position;
            if(sprite!=null)seal=SandSeal.Create(transform,anchor,hp);
            SetHealth();
        }
        private void Start(){SetHealth();if(anchored){
            enemy.enabled=false;
            enemy.rigidbody2D.velocity=Vector2.zero;
            enemy.rigidbody2D.constraints=RigidbodyConstraints2D.FreezeAll;
        }}
        internal void Move(Vector2 pos){
            anchor=pos;enemy.rigidbody2D.position=pos;enemy.transform.position=pos;
        }
        private void SetHealth(){enemy.health.healthStat.SetInitialBaseValue(maximum);enemy.health.CurrentHealthValue=maximum;}
        private void LateUpdate(){
            if(seal!=null)seal.SetLife(enemy.health.CurrentHealthValue);
            if(enemy.health.CurrentHealthValue<=0){if(anchored)Destroy(gameObject);return;}
            if(anchored){
                enemy.spriteRenderer.enabled=false;
                enemy.transform.position=anchor;
            }
        }
        private void OnDestroy(){if(seal!=null)seal.Break();}
    }
}
