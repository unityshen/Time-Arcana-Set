using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChaosFlame
{
    public sealed class GenesisState : ChaosStandardState
    {
        internal const string SelfDamageSkillId = TimeIds.Genesis + ".SelfDamage";
        public override bool IsReady() => isSignature && base.IsReady();
        public override bool IsOverdriveReady() => isSignature;
        internal Player Caster => parent;
        public GenesisState(FSM fsm,Player p):base(TimeIds.Genesis,fsm,p)
        {
            isProjectileSkill=true;hasSignatureVariant=true;signatureUnlocked=true;
        }

        internal static SkillStats CreateStats() => new SkillStats {
            ID=new[]{TimeIds.Genesis}, elementType=new[]{TimeBook.ElementName}, targetNames=new[]{Globals.enemyHBStr},
            cooldown=new[]{18f,18f},duration=new[]{10f},damage=new[]{12,15}
        };
        protected override void Cast()
        {
            if(!isSignature)return;
            var tracker=GenesisTracker.For(parent);
            if(tracker==null)return;
            Vector2 dir=inputVector.sqrMagnitude>.01f?inputVector.normalized:Entity.GetFacingDirectionVector(parent.facingDirection);
            Vector2 from=parent.transform.position;
            Vector2 center=Globals.GetLinecastVector(from,from+dir*3.8f,ChaosCollisions.layerUpperWall)-dir*.18f;
            GenesisSupernovaField.Spawn(parent,center,tracker.BlackHoleArmed,IsEmpowered,isUltimate);
            tracker.Toggle();
        }
    }

    internal sealed class GenesisSupernovaField : MonoBehaviour
    {
        private Player owner;
        private bool black,enhanced,ultimate,exploded,sanctuary;
        private Entity pursuit;
        private StellarOrbits planets;
        private Evaporation evaporation;
        private HorizonShots horizon;
        internal bool Veiled => sanctuary;
        internal bool HoldingCore => black && isActiveAndEnabled && age<10f && owner!=null && !owner.IsDead;
        private readonly List<Entity> scenery=new List<Entity>();
        private float age,pulse,scan;
        private readonly Dictionary<Player,float> selfRemainders=new Dictionary<Player,float>();
        private object room;
        private Scene scene;
        private readonly List<SingularityCapture> captures=new List<SingularityCapture>();
        private int flareHits;
        private readonly List<Entity> actors=new List<Entity>();
        private float Radius => (black ? 9.3f : 8.25f)*(sanctuary?2f:1f);

        internal static void Spawn(Player p,Vector2 center,bool black,bool enhanced,bool ultimate)
        {
            var go=new GameObject(black?"Event horizon":"Stellar evolution");
            go.transform.position=center;
            var field=go.AddComponent<GenesisSupernovaField>();
            field.sanctuary=TimeRelics.Has(p,TimeRelics.Veil);
            field.owner=p;field.black=black;field.enhanced=enhanced;field.ultimate=ultimate;
            field.room=ResolveRoomStub(center);field.scene=SceneManager.GetActiveScene();
            if(black){
                var radiation=new GameObject("Evaporation");
                radiation.transform.SetParent(go.transform,false);
                field.evaporation=radiation.AddComponent<Evaporation>();
                field.horizon=go.AddComponent<HorizonShots>();field.horizon.Init(p);
            }
            field.planets=new StellarOrbits(go.transform,field.Radius,p,enhanced,ultimate,field.sanctuary,black);
            var key=black?"Horizon":"Sun";
            var image=TimeSkillIds.Art(key,center,TrialFrames.First(key,240),Color.white,black?4.6f:5.2f*1.3f);
            image.transform.SetParent(go.transform,true);image.sortingLayerName="Overlay";image.sortingOrder=black?11:3;
            TrialFrames.Play(image,key,240,10f);
            string reach=black?"GravityReach":"SolarReach";
            var boundary=TimeSkillIds.Art(reach,center,TrialFrames.First(reach,24),new Color(1,1,1,.6f),field.Radius*96f/45f);
            boundary.transform.SetParent(go.transform,true);boundary.sortingLayerName="FloorDoodad2";boundary.sortingOrder=18;
            TrialFrames.Play(boundary,reach,24,black?1.6f:3.0f,true);
            SoundManager.PlayWithDistAndSPR("ChaosBeamStart",center,.55f);
        }

        internal static object ResolveRoomStub(Vector2 pos)
        {
            if (Level.tileGrid == null || Level.GridRoomTupleList == null) return null;
            ChaosPlazaElders.WorldToTile(pos, out int r, out int c);
            if (r < 0 || c < 0 || r >= Level.tileGrid.RowCount || c >= Level.tileGrid.ColCount) return null;
            Tile t = Level.tileGrid[r, c];
            if (t == null || t.roomStub == null) return null;
            foreach (var placed in Level.GridRoomTupleList)
            {
                var section = placed.First;
                if (r >= section.rowOffset && r < section.rowOffset + section.RowCount &&
                    c >= section.colOffset && c < section.colOffset + section.ColCount)
                    return placed.Second;
            }
            return null;
        }

        private void Update()
        {
            if(owner==null || owner.IsDead || scene!=SceneManager.GetActiveScene())
            {Destroy(gameObject);return;}
            if(ChaosTimeStop.Active)return;
            float dt=Time.deltaTime; age+=dt; pulse-=dt; scan-=dt;
            Vector2 center=transform.position;
            if(scan<=0 || (!black && age>=9f && !exploded)){
                TrialCombat.CollectNearby(actors,owner,center,Radius+(!black && age>=9f?11f:ultimate?5f:0));
                scan=.15f;scenery.Clear();SceneryHits.Collect(scenery,center,Radius+(!black && age>=9f?11f:0));
                if(ultimate){
                    pursuit=null;
                    float best=float.MaxValue;
                    foreach(var e in actors){
                        if(e.GetComponent<SingularityCapture>()!=null || (OutsideRoom(e.transform.position)))continue;
                        float distance=((Vector2)e.transform.position-center).sqrMagnitude;
                        if(distance<best){best=distance;pursuit=e;}
                    }
                }
            }
            if(ultimate && pursuit!=null && !exploded && age>.5f){
                var next=Vector2.MoveTowards(center,pursuit.transform.position,.52f*dt);
                if(Globals.CheckLine(center,next,ChaosCollisions.layerUpperWall) && !OutsideRoom(next)){
                    transform.position=center=next;
                    foreach(var capture in captures)if(capture!=null)capture.FollowCenter(next);
                }
            }
            bool blast=!black && age>=9f && !exploded;
            if(black){evaporation.Advance(age,dt);horizon.Advance(age,dt);}
            planets.Advance(center,age,dt,actors,scenery,blast);
            bool tick=pulse<=0 || blast;
            if(tick)pulse=black?.5f:1f;
            foreach(var e in actors)if(TrialCombat.Target(owner,e)) Affect(e,dt,tick,blast);
            if(!TimeClone.IsClone(owner)){
                Affect(owner,dt,tick,blast);
                var party=GameController.activePlayers;
                if(party!=null)foreach(var ally in party)
                    if(ally!=null && ally!=owner && !ally.IsDead && !TimeClone.IsClone(ally))Affect(ally,dt,tick,blast);
            }
            if(tick && (black || !exploded)){
                foreach(var prop in scenery){
                    if(!SceneryHits.Valid(prop))continue;
                    Vector2 where=prop.hurtBoxCollider.bounds.center;
                    float dist=Vector2.Distance(where,center);
                    if(dist>Radius || !Globals.CheckLine(center,where,ChaosCollisions.layerUpperWall))continue;
                    SceneryHits.Hit(owner,prop,center,TimeIds.Genesis,enhanced?2:1,Damage(1-dist/Radius,blast));
                }
            }
            if(blast){
                exploded=true;CameraController.ShakeCamera(.28f);
                SoundManager.PlayWithDistAndSPR("ImpactChaos",center,.9f);
                var wave=TimeSkillIds.Art("Burn front",center,TrialFrames.First("Firewave",12),Color.white,Radius*2);
                wave.sortingLayerName="FloorDoodad2";wave.sortingOrder=28;
                TrialFrames.Play(wave,"Firewave",12,.48f,false,true);
            }
            if(age>=10){
                if(black){
                    ReleaseCaptives(true);
                    evaporation.Finish();horizon.Scatter();
                    SoundManager.PlayWithDistAndSPR("Teleport",center,.65f);
                }
                Destroy(gameObject);
            }
        }

        private bool OutsideRoom(Vector2 point)
        {
            if(room==null)return false;
            var other=ResolveRoomStub(point);
            return other!=null && !ReferenceEquals(room,other);
        }

        internal static float HorizonPower(float heat)=>3+heat*7;
        private int Damage(float heat,bool blast)
        {
            float power=black ? HorizonPower(heat) : blast ? 12+heat*6 : (age<6?.5f:1f)*(1+heat);
            return Mathf.RoundToInt(power*(sanctuary?.5f:1f)*(enhanced?1.25f:1)*(ultimate?1.35f:1));
        }
        private void OnDisable(){ReleaseCaptives(false);}
        private void ReleaseCaptives(bool expired)
        {
            foreach(var capture in captures)if(capture!=null)capture.Release(expired);
            captures.Clear();
        }

        private void Affect(Entity e,float dt,bool tick,bool blast)
        {
            Vector2 pos=e.transform.position, center=transform.position;
            float d=Vector2.Distance(pos,center);
            if(d>Radius || OutsideRoom(pos) || e.GetComponent<ClockElderActor>()!=null)return;
            if(!Globals.CheckLine(pos,center,ChaosCollisions.layerUpperWall))return;
            if(BossSafetyHelper.IsBossOrMiniBoss(e) && BossSafetyHelper.IsInProtectedPhaseOrState(e))return;
            var captured=e.GetComponent<SingularityCapture>();
            if(captured!=null && captured.Host!=this)return;
            if(captured==null && (!black || age>=.5f)){
                if(black && d<=1.45f && age<9.9f && e.GetComponent<RiftAssault>()==null){
                    captured=SingularityCapture.Begin(this,e,center);
                    if(captured!=null && captured.Host==this)captures.Add(captured);
                }else if(blast)GravityPullUtility.TryPushDisplacement(e,center,Mathf.Lerp(5,1,d/Radius));
                else if(black || age<9f)GravityPullUtility.TryPullStep(e,center,black?Mathf.Lerp(6,3,d/Radius):Mathf.Lerp(.68f,.32f,d/Radius),dt);
            }
            if(captured!=null && e is Player)return;
            if(!tick || (!black && exploded))return;
            float heat=1-d/Radius;
            int hit=Damage(heat,blast);
            bool playerTarget=e is Player && !TimeClone.IsClone(e as Player);
            if(playerTarget){
                if(sanctuary)return;
                var player=(Player)e;
                float fraction;
                selfRemainders.TryGetValue(player,out fraction);
                fraction+=hit/3f;
                hit=Mathf.FloorToInt(fraction);
                selfRemainders[player]=fraction-hit;
                hit=Mathf.Min(hit,player.health.CurrentHealthValue-1);
            }
            if(hit<=0)return;
            int before=e.health.CurrentHealthValue;
            TrialCombat.Hit(owner,e,TimeIds.Genesis,hit,center,enhanced,false);
            if(blast && !playerTarget && e.health.CurrentHealthValue<before && ++flareHits==3 && TimeRelics.Has(owner,TimeRelics.Ember))
                BloodLink.Heal(owner,8);
        }
    }

    internal sealed class GenesisTracker:MonoBehaviour
    {
        private Player owner;
        internal bool BlackHoleArmed {get;private set;}
        internal static GenesisTracker For(Player player)
        {
            if(player==null)return null;
            var t=player.GetComponent<GenesisTracker>() ?? player.gameObject.AddComponent<GenesisTracker>();
            t.owner=player;return t;
        }
        private void Awake(){RunData.runStartEventHandlers+=ResetProgress;RunData.runResetEventHandlers+=ResetProgress;}
        private void OnDestroy(){RunData.runStartEventHandlers-=ResetProgress;RunData.runResetEventHandlers-=ResetProgress;}
        internal void ResetProgress(){BlackHoleArmed=false;SyncHudIcon();}
        internal void Toggle(){BlackHoleArmed=!BlackHoleArmed;SyncHudIcon();}
        private static readonly FieldInfo Entries = AccessTools.Field(typeof(CooldownUI), "cooldownEntries");
        private static readonly FieldInfo State = AccessTools.Field(typeof(CooldownEntry), "skillState");
        private static readonly FieldInfo Icon = AccessTools.Field(typeof(CooldownEntry), "skillIcon");
        internal void SyncHudIcon()
        {
            if (owner == null || owner.hud == null) return;
            var skill = owner.GetSkill(TimeIds.Genesis);
            if (skill == null || skill.skillSlot < 0) return;

            Sprite targetSprite = TimeArt.Sprite(BlackHoleArmed ? "genesis_blackhole" : "genesis_sun");
            if (targetSprite == null) return;

            if (owner.lowerHUD == null || owner.lowerHUD.cooldownUI == null) return;
            var slots = Entries.GetValue(owner.lowerHUD.cooldownUI) as CooldownEntry[];
            if (slots == null || skill.skillSlot >= slots.Length || slots[skill.skillSlot] == null) return;
            var slot = slots[skill.skillSlot];
            if (State.GetValue(slot) != skill) return;
            var icon = Icon.GetValue(slot) as UnityEngine.UI.Image;
            if (icon != null) icon.sprite = targetSprite;

        }
    }
    internal sealed class PlayerCoreFreeze : MonoBehaviour
    {
        private Player player;
        private readonly HashSet<int> tokens = new HashSet<int>();
        private bool frozen;
        private float savedAnimSpeed = 1f;
        private RigidbodyConstraints2D savedConstraints;
        private readonly NumVarStatMod zeroSpeed = new NumVarStatMod(TimeIds.Genesis + ".CoreFreeze", 0f, -1500, VarStatModType.Override);

        internal static bool IsFrozen(Player p)
        {
            if (p == null) return false;
            var comp = p.GetComponent<PlayerCoreFreeze>();
            return comp != null && comp.frozen;
        }

        internal static void Hold(Player p, int token)
        {
            if (p == null) return;
            var comp = p.GetComponent<PlayerCoreFreeze>() ?? p.gameObject.AddComponent<PlayerCoreFreeze>();
            comp.player = p;
            comp.tokens.Add(token);
            comp.ApplyFreeze();
        }

        internal static void Release(Player p, int token)
        {
            if (p == null) return;
            var comp = p.GetComponent<PlayerCoreFreeze>();
            if (comp == null) return;
            comp.tokens.Remove(token);
            if (comp.tokens.Count == 0)
                comp.ClearFreeze();
        }

        internal static void ForceReleaseAll(Player p)
        {
            if (p == null) return;
            var comp = p.GetComponent<PlayerCoreFreeze>();
            if (comp != null)
            {
                comp.tokens.Clear();
                comp.ClearFreeze();
            }
        }

        private void ApplyFreeze()
        {
            if (frozen || player == null) return;
            frozen = true;
            if (player.movement != null)
            {
                player.movement.EndMovement();
                player.movement.moveSpeedStat.AddMod(zeroSpeed);
            }
            if (player.rigidbody2D != null)
            {
                savedConstraints = player.rigidbody2D.constraints;
                player.rigidbody2D.velocity = Vector2.zero;
                player.rigidbody2D.constraints = RigidbodyConstraints2D.FreezeAll;
            }
            if (player.anim != null)
            {
                savedAnimSpeed = player.anim.speed;
                player.anim.speed = 0f;
            }
        }

        private void ClearFreeze()
        {
            if (!frozen) return;
            frozen = false;
            if (player == null) return;
            if (player.movement != null)
                player.movement.moveSpeedStat.RemoveMod(zeroSpeed);
            if (player.rigidbody2D != null)
            {
                player.rigidbody2D.constraints = savedConstraints;
                player.rigidbody2D.velocity = Vector2.zero;
            }
            if (player.anim != null)
                player.anim.speed = savedAnimSpeed;
        }

        private void OnDisable()
        {
            tokens.Clear();
            ClearFreeze();
        }

        private void OnDestroy()
        {
            tokens.Clear();
            ClearFreeze();
        }
    }
    [HarmonyPatch(typeof(Player), "Update")]
    internal static class FrozenPlayerUpdate
    {
        private static bool Prefix(Player __instance) { return !PlayerCoreFreeze.IsFrozen(__instance); }
    }

    [HarmonyPatch(typeof(Player), "FixedUpdate")]
    internal static class FrozenPlayerPhysics
    {
        private static bool Prefix(Player __instance) { return !PlayerCoreFreeze.IsFrozen(__instance); }
    }

    [HarmonyPatch(typeof(CooldownEntry), "SetSkill")]
    internal static class GenesisSlotArt
    {
        private static void Postfix(Player.SkillState __0, UnityEngine.UI.Image ___skillIcon)
        {
            if (!(__0 is GenesisState) || ___skillIcon == null) return;
            var tracker = GenesisTracker.For(((GenesisState)__0).Caster);
            if (tracker != null && tracker.BlackHoleArmed) ___skillIcon.sprite = TimeArt.Sprite("genesis_blackhole");
        }
    }

}
