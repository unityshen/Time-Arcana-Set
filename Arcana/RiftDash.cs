using UnityEngine;

namespace ChaosFlame
{
    public class RiftDashState : Player.BaseDashState
    {
        // The original Chaos Rift travels 6 units in 0.125 seconds.
        internal const float Range = 9f;
        internal const float TravelTime = 0.075f;
        private readonly float range,travelTime;
        private Vector2 departure;
        private Vector2 destination;
        private float elapsed;

        public RiftDashState(FSM fsm, Player player) : this(ChaosFlamePlugin.DashId,fsm,player,Range,TravelTime) {}
        protected RiftDashState(string id,FSM fsm,Player player,float range,float travelTime):base(id,fsm,player)
        {
            isUnlocked = true;
            showEffects = false;
            playSFX = false;
            this.range=range;this.travelTime=travelTime;dashDuration=travelTime;
            if(id==ChaosFlamePlugin.DashId)empoweredStat.SetInitialBaseValue(true);
        }

        // Chaos Rift has one form.
        public override void SetEmpowered(bool givenStatus, BoolVarStatMod givenMod) { if(skillID!=ChaosFlamePlugin.DashId){base.SetEmpowered(givenStatus,givenMod);SetSkillLevel(IsEmpowered?2:1);} }

        public override bool IsReady()
        {
            var armor = parent.GetComponent<ArmorMotion>();
            return (armor == null || !armor.Rooted) && base.IsReady();
        }

        public override void OnEnter()
        {
            base.OnEnter();
            elapsed = 0f;
            departure = parent.rigidbody2D.position;
            destination = FindDestination(departure, inputVector.normalized,range);
            parent.movement.EndMovement();
            Vector2 origin = parent.attackOriginTrans.position;
            PoolManager.GetPoolItem<AnimEffect>("ChaosPortal").Play(origin, "Depart",
                localEulerAngles: new Vector3(0f, 0f, Random.Range(0f, 360f)));
            SoundManager.PlayAudioWithDistance("Teleport", origin, null, 24f, 0.075f);
            SoundManager.PlayAudioWithDistance("ChaosBeamStart", departure, null, 24f, 0.2f, SoundManager.StandardPitchRange);
            SetVisible(false);
        }

        internal static Vector2 FindDestination(Vector2 start, Vector2 direction,float distance=Range)
        {
            Vector2 end = start + direction * distance;
            int mask = ChaosCollisions.layerAllWallAndObst;
            bool clear = Globals.CheckCircle(end, 0.25f, mask);
            // Preserve the original rift's ability to cross intervening obstacles when
            // the other side is reachable. A clear line also works in rooms without a nav graph.
            if (clear && (Globals.CheckLine(start, end, mask) ||
                (Pathfinder.connectedNodeMap != null && Pathfinder.GetPath(Pathfinder.connectedNodeMap, start, end, mask) != null)))
                return end;
            Vector2 safe = Globals.GetLinecastVector(start, end, mask) - direction * 0.3f;
            if ((safe - start).sqrMagnitude < 1f || !Globals.CheckCircle(safe, 0.25f, mask))
                return start;
            return safe;
        }

        public override void FixedUpdate()
        {
            if (finishedDashing)
                return;
            elapsed += Time.fixedDeltaTime;
            finishedDashing = elapsed >= travelTime;
            // This is a teleport. MovePosition would apply Box2D's maximum translation
            // per physics step and could truncate a nine-unit blink at low frame rates.
            parent.rigidbody2D.position = Vector2.Lerp(departure, destination, elapsed / travelTime);
        }

        public override void ExitTransition()
        {
            if (parent.inputDevice != null && parent.HandleSkills(true, skillID))
                return;
            bool moving = parent.MovementEnabled && parent.inputDevice != null && parent.inputDevice.GetMoveVector() != Vector2.zero;
            fsm.ChangeState(moving ? "Run" : fsm.defaultStateName);
        }

        public override void DashFinished()
        {
            // An interruption can occur while the invisible character is crossing a wall.
            if (!finishedDashing && !Globals.CheckCircle(parent.rigidbody2D.position, 0.25f, ChaosCollisions.layerAllWallAndObst))
                parent.rigidbody2D.position = departure;
            base.DashFinished();
            SetVisible(true);
            if(skillID==ChaosFlamePlugin.DashId) RiftExposure.Apply(parent);
            Vector2 origin = parent.attackOriginTrans.position;
            PoolManager.GetPoolItem<AnimEffect>("ChaosPortal").Play(origin, "Spawn");
            ChaosBurst.Spawn(origin, 3);
            SoundManager.PlayAudioWithDistance("Teleport", origin, null, 24f, 0.075f);
            SoundManager.PlayAudioWithDistance("EnemyDead", origin, null, 24f, 0.35f, Random.Range(1.1f, 1.2f));
        }

        private void SetVisible(bool visible)
        {
            parent.hurtBoxObj.SetActive(visible);
            parent.floorContact.SetActive(visible);
            parent.fall.disableFallTransition = !visible;
            if(TimeClone.IsClone(parent)){parent.spriteRenderer.enabled=visible;parent.shadowSprite.enabled=visible;return;}
            if (visible)
                parent.Show();
            else
                parent.Hide();
        }
    }

    internal sealed class RiftExposure : MonoBehaviour
    {
        internal const float Duration = 0.3f;
        private Health target;
        private float expires;

        internal static void Apply(Player owner)
        {
            var exposure = owner.GetComponent<RiftExposure>() ?? owner.gameObject.AddComponent<RiftExposure>();
            if (exposure.target == null)
            {
                exposure.target = owner.health;
                exposure.target.preShieldEventHandlers += exposure.Amplify;
            }
            exposure.expires = Time.time + Duration;
            exposure.enabled = true;
        }

        private void Amplify(AttackInfo hit, Entity attacker)
        {
            if (Time.time < expires && hit.damage > 0)
                hit.damage = Mathf.CeilToInt(hit.damage * 1.5f);
        }

        private void Update()
        {
            if (Time.time >= expires)
                enabled = false;
        }

        private void OnDisable()
        {
            if (target != null)
                target.preShieldEventHandlers -= Amplify;
            target = null;
        }
    }
}
