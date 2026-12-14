using UnityEngine;

namespace ChaosFlame
{
    internal sealed class ArmorMotion : MonoBehaviour
    {
        private const RigidbodyConstraints2D PositionConstraints =
            RigidbodyConstraints2D.FreezePositionX | RigidbodyConstraints2D.FreezePositionY;
        private readonly NumVarStatMod root = new NumVarStatMod(ChaosFlamePlugin.ArmorId + "Root", 0f, -1000, VarStatModType.Override);
        private readonly NumVarStatMod sprint = new NumVarStatMod(ChaosFlamePlugin.ArmorId + "Sprint", 0.35f, 10, VarStatModType.LateMultiplicative);
        private Player owner;
        private Vector2 position;
        private RigidbodyConstraints2D addedConstraints;
        private float sprintExpires;
        private float releaseAt;
        private bool enhancedSprint;
        internal bool Rooted { get; private set; }

        internal static ArmorMotion For(Player player)
        {
            var motion = player.GetComponent<ArmorMotion>();
            return motion != null ? motion : player.gameObject.AddComponent<ArmorMotion>();
        }

        internal void Hold(Player player, float rootEnd, bool enhanced)
        {
            if (!Rooted || rootEnd >= releaseAt)
            {
                releaseAt = rootEnd;
                enhancedSprint = enhanced;
            }
            if (Rooted)
                return;
            owner = player;
            ClearSprint();
            Rooted = true;
            position = player.transform.position;
            var body = player.rigidbody2D;
            addedConstraints = PositionConstraints & ~body.constraints;
            body.constraints |= PositionConstraints;
            body.velocity = Vector2.zero;
            player.movement.moveSpeedStat.AddMod(root);
        }

        internal void Release(bool grantSprint)
        {
            if (!Rooted)
                return;
            Rooted = false;
            if (owner == null)
                return;
            var body = owner.rigidbody2D;
            if (body != null)
            {
                body.constraints &= ~addedConstraints;
                body.velocity = Vector2.zero;
            }
            if (owner.movement != null)
            {
                owner.movement.moveSpeedStat.RemoveMod(root);
                if (grantSprint)
                {
                    sprint.modValue = enhancedSprint ? 0.50f : 0.35f;
                    sprintExpires = releaseAt + (enhancedSprint ? 0.5f : 0.4f);
                    if (Time.time < sprintExpires)
                        owner.movement.moveSpeedStat.AddMod(sprint);
                }
            }
        }

        internal void Stop()
        {
            Release(false);
            ClearSprint();
            owner = null;
        }

        private void ClearSprint()
        {
            if (sprintExpires > 0f && owner != null && owner.movement != null)
                owner.movement.moveSpeedStat.RemoveMod(sprint);
            sprintExpires = 0f;
        }

        private void LateUpdate()
        {
            if (owner == null)
                return;
            if (owner.health == null || owner.health.CurrentHealthValue <= 0)
            {
                Stop();
                return;
            }
            if (Rooted)
            {
                // Rigidbody constraints handle ordinary movement and knockback. Some arcana update the transform directly.
                var body = owner.rigidbody2D;
                body.velocity = Vector2.zero;
                Vector3 current = owner.transform.position;
                if ((Vector2)current != position)
                {
                    body.position = position;
                    owner.transform.position = new Vector3(position.x, position.y, current.z);
                }
            }
            else if (sprintExpires > 0f && Time.time >= sprintExpires)
            {
                ClearSprint();
                owner = null;
            }
        }

        private void OnDisable() => Stop();
    }
}
