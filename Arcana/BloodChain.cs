using UnityEngine;

namespace ChaosFlame
{
    internal sealed class BloodChain : MonoBehaviour
    {
        private Player owner;
        private Entity target;
        private float nextWire;
        private float nextSpark;
        private SpriteRenderer droplet;
        private float born;

        internal static BloodChain Create(Player owner, Entity target)
        {
            var root = new GameObject("Chaos Bloodlust Chain");
            var chain = root.AddComponent<BloodChain>();
            chain.owner = owner;
            chain.target = target;
            chain.born=Time.time;
            chain.droplet=root.AddComponent<SpriteRenderer>();
            chain.droplet.sprite=FlameArt.BloodMote;
            chain.droplet.sortingLayerName="Overlay";
            chain.droplet.sortingOrder=8;
            return chain;
        }

        private void LateUpdate()
        {
            if (owner == null || target == null){Destroy(gameObject);return;}

            Vector2 from = ChaosReturnOrb.Center(owner);
            Vector2 to = ChaosReturnOrb.Center(target);
            float u=Mathf.Repeat((Time.time-born)*2,1);
            transform.position=Vector2.Lerp(to,from,u);
            droplet.enabled=u>.05f && u<.95f;
            if(Time.time<nextWire)return;
            nextWire = Time.time + 0.09f;
            EmitWire(from, to, Time.time >= nextSpark);
            if (Time.time >= nextSpark)
                nextSpark = Time.time + 0.15f;
        }

        internal static void EmitWire(Vector2 from, Vector2 to, bool lightning)
        {
            PoolManager.GetPoolItem<SectionedTrailEmitter>("ChaosWireTrail")
                ?.Emit(from, to, startLifetime: 0.11f, useEndEmitter: false);
            if (lightning)
            {
                PoolManager.GetPoolItem<SectionedTrailEmitter>("ChaosLightningTrail")
                    ?.Emit(from, to, emitEveryOther: true, startLifetime: 0.10f, useEndEmitter: false);
            }
        }
    }
}
