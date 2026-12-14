using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace ChaosFlame
{
    internal static class TimeSkillIds
    {
        internal const string Zero = "PersonalTimeZeroStep", Borrow = "PersonalTimeBorrow",
            Sand = "PersonalTimeSand", Replay = "PersonalTimeReplay";

        internal static SkillStats Stats(string id)
        {
            float[] cd = id == Zero ? new[] { 3f, 2.5f } : id == Borrow ? new[] { 9f, 7f } :
                id == Sand ? new[] { 9f, 9f } : new[] { 3f };
            return new SkillStats { ID = new[] { id }, elementType = new[] { "Chaos" },
                targetNames = new[] { Globals.enemyHBStr }, cooldown = cd,
                duration = id == Borrow ? new[] { 3f, 4f } : id == Sand ? new[] { 2f, 3f } : id==Zero?new[] { 5f, 8f }:new[] {0f},
                damage = id == Zero ? new[] { 32, 48 } : id == Sand ? new[] { 22, 33 } : new[] { 0 } };
        }

        internal static bool Hurt(Player owner, Entity target, string id, int level, float multiplier, Vector2 origin)
        {
            if (!ChaosReturnOrb.IsEnemy(owner, target) || target.health.invulnerable) return false;
            var hit = AttackInfo.GetInfoFromData(owner, owner.GetSkill(id).skillData, level, false);
            hit = new AttackInfo(hit);
            hit.entity = owner;
            hit.gameObject = owner.gameObject;
            hit.attackerPosition = origin;
            hit.targetPosition = ChaosReturnOrb.Center(target);
            hit.damage = Mathf.Max(1, Mathf.RoundToInt(hit.damage * multiplier));
            var health=target.health;int before=health.CurrentHealthValue;
            health.TakeDamage(hit, owner);return health==null || health.CurrentHealthValue<before;
        }

        internal static float SegmentDistance(Vector2 point, Vector2 a, Vector2 b)
        {
            Vector2 line = b - a;
            float t = line.sqrMagnitude < 0.0001f ? 0f : Mathf.Clamp01(Vector2.Dot(point - a, line) / line.sqrMagnitude);
            return Vector2.Distance(point, a + t * line);
        }

        internal static SpriteRenderer Art(string name, Vector2 position, Sprite sprite, Color tint, float size)
        {
            var render = new GameObject(name).AddComponent<SpriteRenderer>();
            render.transform.position = position;
            render.sprite = sprite;
            render.color = tint;
            render.sortingOrder = 3;
            if (sprite != null && sprite.bounds.size.x > 0f)
                render.transform.localScale = Vector3.one * (size / sprite.bounds.size.x);
            return render;
        }
    }

    internal static class TimeSkillStats
    {
        internal static SkillStats Create(string id) => TimeSkillIds.Stats(id);
    }

    internal sealed class TimeSkillGrowth : MonoBehaviour
    {
        internal int HalfOrbRemainder, Returns, Caught, Trapped, Repeats, Ticks, ArcanaKills;
        internal float DashLock, Debt;
        internal TimeRecord Latest, Previous;
        internal Player.SkillState RecordedState, BuffReplay;
        internal bool IgnoreCast;
        internal int EnteredCharges;
        internal Player.SkillState ReplayChargedSkill;
        private Player owner;
        internal float AnchorBonus => Mathf.Min(1.5f, Returns * 0.15f);
        internal float RadiusBonus => Mathf.Min(.8f, Trapped * (.06f/3.5f));
        internal float ReplayBonus => Mathf.Min(0.6f, Repeats * 0.03f);

        internal static TimeSkillGrowth For(Player player)
        {
            var data = player.GetComponent<TimeSkillGrowth>();
            return data != null ? data : player.gameObject.AddComponent<TimeSkillGrowth>();
        }

        private void Awake()
        {
            owner = GetComponent<Player>();
            owner.skillEnterEventHandlers += Enter;
            owner.skillExecEventHandlers += Execute;
            owner.skillExitEventHandlers += Exit;
            RunData.runResetEventHandlers += ResetRun;
            RunData.runStartEventHandlers += ResetRun;
            UnityEngine.SceneManagement.SceneManager.activeSceneChanged += SceneChanged;
        }

        private void OnDestroy()
        {
            if (owner != null)
            {
                owner.skillEnterEventHandlers -= Enter;
                owner.skillExecEventHandlers -= Execute;
                owner.skillExitEventHandlers -= Exit;
            }
            RunData.runResetEventHandlers -= ResetRun;
            RunData.runStartEventHandlers -= ResetRun;
            UnityEngine.SceneManagement.SceneManager.activeSceneChanged -= SceneChanged;
        }

        private void SceneChanged(UnityEngine.SceneManagement.Scene a, UnityEngine.SceneManagement.Scene b)
        {
            Latest = Previous = null;
            RecordedState = BuffReplay = ReplayChargedSkill = null;
            IgnoreCast=false;
            DashLock = Debt = 0;
        }

        private void ResetRun()
        {
            HalfOrbRemainder = Returns = Caught = Trapped = Repeats = Ticks = ArcanaKills = 0;
            Latest = Previous = null;
            DashLock = Debt = 0f;
        }

        private void Update()
        {
            if (Debt > 0f && !ChaosTimeStop.Active)
            {
                DashLock = Time.time + Debt;
                Debt = 0f;
            }
        }

        private void Enter(Player.SkillState skill) {
            RecordedState=null;
            EnteredCharges=skill?.cooldownRef?.chargeCount ?? 0;
        }
        private void Exit(Player.SkillState skill) { if (BuffReplay == skill) BuffReplay = null; }
        private void Execute(Player.SkillState skill)
        {
            if (ArcanaExecutionGuard.ShouldSkipReplayRecording(owner, skill)) return;
            var clone=TimeClone.For(owner);
            if (skill == BuffReplay || skill == RecordedState || skill.isBasic || skill.isDash ||
                skill.skillID == TimeSkillIds.Replay || ArcanaExecutionGuard.IsNonRecursiveForbiddenSkill(skill.skillID) ||
                (clone!=null && (clone.IsReplay || clone.IsMirror || clone.IsFourD || clone.IsD4C))) return;
            var mark=owner.GetComponent<TimeReplayOrigin>();
            if(mark!=null && mark.Original!=null && mark.Original.Id==skill.skillID)mark.Until=0f;
            RecordedState = skill;
            Previous = Latest;
            Latest = new TimeRecord(skill, owner);
        }
    }

    [HarmonyPatch(typeof(Player), nameof(Player.Start))]
    internal static class TimeSkillObserve
    {
        private static void Postfix(Player __instance) { TimeSkillGrowth.For(__instance); }
    }

    [HarmonyPatch(typeof(Player.SkillState), nameof(Player.SkillState.Transition))]
    internal static class TimeDashDebt
    {
        private static bool Prefix(Player.SkillState __instance)
        {
            if (!__instance.isDash) return true;
            var data = __instance.parent.GetComponent<TimeSkillGrowth>();
            return data == null || Time.time >= data.DashLock;
        }
    }

    public sealed class ZeroStepState : RiftDashState
    {
        internal const int NormalCharges = 3;
        internal const int EmpoweredCharges = 6;

        public ZeroStepState(FSM fsm, Player player) : base(TimeSkillIds.Zero, fsm, player, 6f, .125f)
        {
            startCooldownOnEnter = false;
            InitChargeSkillSettings(NormalCharges, 0f, skillData, this);
        }

        public override void SetEmpowered(bool givenStatus, BoolVarStatMod givenMod)
        {
            int prevMax = cooldownRef != null && cooldownRef.isChargeSkill ? cooldownRef.MaxChargeCount : NormalCharges;
            base.SetEmpowered(givenStatus, givenMod);
            if (cooldownRef != null && cooldownRef.isChargeSkill)
            {
                int targetMax = IsEmpowered ? EmpoweredCharges : NormalCharges;
                cooldownRef.MaxChargeCount = targetMax;
                if (targetMax > prevMax)
                    cooldownRef.chargeCount = Mathf.Min(targetMax, cooldownRef.chargeCount + (targetMax - prevMax));
                else
                    cooldownRef.chargeCount = Mathf.Min(targetMax, cooldownRef.chargeCount);
            }
        }

        public override bool IsReady()
        {
            return base.IsReady();
        }

        public override void OnEnter()
        {
            Vector2 start = parent.rigidbody2D.position;
            base.OnEnter();
            disableStartCooldown = true;
            var anchor = parent.GetComponent<ZeroStepAnchor>() ?? parent.gameObject.AddComponent<ZeroStepAnchor>();
            if (!anchor.Available)
                anchor.Place(parent, this, start);
        }
    }

    [HarmonyPatch(typeof(Health),nameof(Health.TakeDamage))]
    internal static class ZeroStepReturnGuard
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Health __instance)=>!(__instance.entityScript is Player p && p.GetComponent<ZeroStepAnchor>()?.Guarded==true);
    }
    internal sealed class ZeroStepAnchor : MonoBehaviour
    {
        private Player owner;
        private ZeroStepState skill;
        private float guardUntil;
        private readonly BoolVarStatMod guard=new BoolVarStatMod(TimeIds.Anchor+".Return",true);
        internal bool Guarded=>guardUntil>Time.time;
        internal void GrantGuard(Player p)
        {
            owner=p;guardUntil=Time.time+.5f;
            p.health.ignoreHurtVarStat.AddMod(guard);
            p.health.ignoreKnockbackVarStat.AddMod(guard);
        }
        private void EndGuard()
        {
            if(guardUntil==0)return;
            guardUntil=0;
            if(owner==null || owner.health==null)return;
            owner.health.ignoreHurtVarStat.RemoveMod(guard);
            owner.health.ignoreKnockbackVarStat.RemoveMod(guard);
        }
        internal bool CanSwap => ghost!=null && owner!=null && !owner.IsDead && Time.time<until;
        internal Vector2 SwapFoot => origin;
        internal void MoveFoot(Vector2 next){if(ghost!=null)ghost.transform.position+=(Vector3)(next-origin);origin=next;}
        private SpriteRenderer ghost;
        private Material ghostMaterial;
        private static readonly Dictionary<Texture2D,Texture2D> inverses = new Dictionary<Texture2D,Texture2D>();
        private static Texture2D Inverted(Texture2D source)
        {
            if(source==null)return null;
            Texture2D copy;
            if(inverses.TryGetValue(source,out copy))return copy;
            var pixels=source.GetPixels32();
            for(int i=0;i<pixels.Length;i++){var c=pixels[i];pixels[i]=new Color32((byte)(255-c.r),(byte)(255-c.g),(byte)(255-c.b),c.a);}
            copy=new Texture2D(source.width,source.height,TextureFormat.RGBA32,false);
            copy.filterMode=FilterMode.Point;copy.wrapMode=source.wrapMode;copy.SetPixels32(pixels);copy.Apply(false,true);
            inverses.Add(source,copy);return copy;
        }
        private Vector2 origin;
        private float until, hold;
        private bool awaitRelease;
        internal bool Available => ghost != null && Time.time < until;
        internal void Place(Player p, ZeroStepState s, Vector2 start)
        {
            if(Available)return;
            Vector3 spriteOffset = p.spriteRenderer != null ? p.spriteRenderer.transform.position - (Vector3)p.rigidbody2D.position : Vector3.zero;
            PlaceAt(p, s, start, (Vector3)start + spriteOffset,
                p.spriteRenderer != null ? p.spriteRenderer.transform.rotation : Quaternion.identity,
                p.spriteRenderer != null ? p.spriteRenderer.transform.lossyScale : Vector3.one,
                p.spriteRenderer != null ? p.spriteRenderer.sprite : null,
                p.spriteRenderer != null && p.spriteRenderer.flipX,
                isPhantom: false, requireButtonRelease: false);
        }
        private void PlaceAt(Player p, ZeroStepState s, Vector2 targetOrigin, Vector3 spritePos,
            Quaternion spriteRot, Vector3 spriteScale, Sprite sprite, bool flipX,
            bool isPhantom, bool requireButtonRelease)
        {
            Clear();
            if(p == null || p.spriteRenderer == null) return;
            owner = p; skill = s; origin = targetOrigin;
            until = Time.time + (skill.IsEmpowered ? 8f : 5f) + TimeSkillGrowth.For(p).AnchorBonus;
            ghost = new GameObject(isPhantom ? "Zero Step phantom" : "Zero Step afterimage").AddComponent<SpriteRenderer>();
            ghost.transform.position = spritePos;
            ghost.transform.rotation = spriteRot;
            ghost.transform.localScale = spriteScale;
            ghostMaterial=new Material(p.spriteRenderer.sharedMaterial);
            if(ghostMaterial.HasProperty("_Palette"))
            {
                var palette=ghostMaterial.GetTexture("_Palette") as Texture2D;
                try{var inverted=Inverted(palette);if(inverted!=null)ghostMaterial.SetTexture("_Palette",inverted);}
                catch(UnityException){ghostMaterial.SetFloat("_PaletteIndex",p.outfitColorIndex==23?16:23);}
            }
            ghost.sharedMaterial=ghostMaterial;
            ghost.sprite = sprite;
            ghost.flipX = flipX;
            ghost.sortingLayerID = p.spriteRenderer.sortingLayerID;
            ghost.sortingOrder = p.spriteRenderer.sortingOrder - 1;
            ghost.color = isPhantom ? new Color(.72f,.86f,1f,.66f) : new Color(.88f,.75f,1f,.68f);
            hold = 0f;
            awaitRelease = requireButtonRelease;
        }
        private void Update()
        {
            if(guardUntil!=0 && !Guarded)EndGuard();
            if (ghost == null) return;
            if (!Available || owner == null || owner.IsDead || owner.GetDashSkill() != skill) { Clear(); return; }
            bool down = owner.inputDevice != null && owner.inputDevice.GetButton("Skill" + skill.skillSlot);
            if (!down) { hold = 0f; awaitRelease = false; return; }
            if (awaitRelease) return;
            if (skill.cooldownRef != null && skill.cooldownRef.isChargeSkill && skill.cooldownRef.chargeCount <= 0) return;
            hold += Time.deltaTime;
            if (hold < .45f) return;
            if (!owner.MovementEnabled || Time.time < TimeSkillGrowth.For(owner).DashLock) return;
            Vector2 targetOrigin = origin;
            if (!Globals.CheckCircle(targetOrigin, .23f, ChaosCollisions.layerAllWallAndObst)) { Clear(); return; }

            Vector2 from = owner.rigidbody2D.position;
            Vector3 spriteOffset = owner.spriteRenderer != null ? owner.spriteRenderer.transform.position - (Vector3)from : Vector3.zero;
            Vector3 departSpritePos = (Vector3)from + spriteOffset;
            Quaternion departRot = owner.spriteRenderer != null ? owner.spriteRenderer.transform.rotation : Quaternion.identity;
            Vector3 departScale = owner.spriteRenderer != null ? owner.spriteRenderer.transform.lossyScale : Vector3.one;
            Sprite departSprite = owner.spriteRenderer != null ? owner.spriteRenderer.sprite : null;
            bool departFlipX = owner.spriteRenderer != null && owner.spriteRenderer.flipX;

            skill.StartCooldownTimer(-1f, expendCharge: true);

            bool crossed = false;
            foreach (Attack attack in Object.FindObjectsOfType<Attack>())
            {
                if (attack.atkInfo == null || attack.atkInfo.targetNames == null ||
                    !attack.atkInfo.targetNames.Contains(Globals.allyHBStr) || !attack.gameObject.activeInHierarchy ||
                    attack.collider == null || !attack.collider.enabled) continue;
                Bounds box = attack.collider.bounds;
                if (TimeSkillIds.SegmentDistance(box.center, from, targetOrigin) <= .25f + Mathf.Max(box.extents.x, box.extents.y))
                { crossed = true; break; }
            }
            if (crossed) TimeSkillGrowth.For(owner).Returns++;
            if (TimeRelics.Has(owner, TimeRelics.Pendulum))
            {
                SceneryHits.Strike(owner,from,targetOrigin,.85f,skill.skillID,skill.IsEmpowered?2:1,skill.IsEmpowered?48:32);
                foreach (var obj in GameController.enemies.ToArray())
                {
                    Entity enemy = obj == null ? null : Entity.GetEntityFromObject(obj);
                    if (ChaosReturnOrb.IsEnemy(owner, enemy) && TimeSkillIds.SegmentDistance(ChaosReturnOrb.Center(enemy), from, targetOrigin) < .85f)
                        TimeSkillIds.Hurt(owner, enemy, skill.skillID, skill.IsEmpowered ? 2 : 1, 1f, targetOrigin);
                }
            }
            BloodChain.EmitWire(from, targetOrigin, true);
            owner.movement.EndMovement();
            owner.rigidbody2D.position = targetOrigin;
            GrantGuard(owner);
            ChaosBurst.Spawn(from + Vector2.up * 0.45f, 3);
            SoundManager.PlayWithDistAndSPR("Teleport", targetOrigin, .6f);

            if (Globals.CheckCircle(from, .23f, ChaosCollisions.layerAllWallAndObst))
                PlaceAt(owner, skill, from, departSpritePos, departRot, departScale, departSprite, departFlipX, isPhantom: true, requireButtonRelease: true);
            else
                Clear();
        }
        private void OnDisable() { EndGuard(); Clear(); }
        private void Clear() { if (ghost != null) Destroy(ghost.gameObject); if(ghostMaterial!=null)Destroy(ghostMaterial);ghostMaterial=null; ghost = null; awaitRelease = false; }
    }
}
