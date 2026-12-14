using UnityEngine;

namespace ChaosFlame
{
    internal sealed class ElderLivery : MonoBehaviour
    {
        private SpriteRenderer body;
        private Npc actor;
        internal void Initialize(Npc npc, bool atlas)
        {
            actor=npc;
            var original=npc.transform.Find("NpcSprite");
            var reference=original==null ? null : original.GetComponent<SpriteRenderer>();
            var go=new GameObject("Pact elder robe");
            go.transform.SetParent(npc.transform,false);
            body=go.AddComponent<SpriteRenderer>();
            body.sprite=ArcanaPixels.Frames(atlas?"ElderAtlas_16x16":"ElderHorde_16x16",1)[0];
            float height=2.05f;
            float scale=height/body.sprite.bounds.size.y;
            go.transform.localScale=Vector3.one*scale;
            go.transform.localPosition=new Vector3(0,height*.5f-.05f,0);
            if(reference!=null){body.sortingLayerID=reference.sortingLayerID;body.sortingOrder=reference.sortingOrder+1;reference.enabled=false;}
            var head=npc.transform.Find("NpcHeadSprite");
            if(head!=null && head.GetComponent<SpriteRenderer>()!=null)head.GetComponent<SpriteRenderer>().enabled=false;
        }
        private void LateUpdate(){if(body!=null && actor!=null)body.flipX=!actor.facingRight;}
    }
}
