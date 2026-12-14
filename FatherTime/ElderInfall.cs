using UnityEngine;
using System.Collections.Generic;

namespace ChaosFlame {
    internal sealed partial class ClockElderTrial {
        private sealed class FallingWorld {
            internal int id;
            internal float angle,age,outer,diameter;
            internal Vector2 previous;
            internal SpriteRenderer body;
        }
        private readonly List<FallingWorld> falling=new List<FallingWorld>(7);
        private float nextFall;
        private int fallIndex;
        private const float Descent=4.6f, FallInterval=1.12f/1.5f;
        private void StartFall(){
            int index=fallIndex++,id=index%7;
            // Visit all eight octants before rotating the approach for the next set.
            float angle=22.5f+135f*(index%8)+17f*(index/8);
            Vector2 dir=Rotate(Vector2.right,angle);
            var cam=Camera.main;
            float outer=15;
            if(cam!=null && cam.orthographic){
                var half=cam.orthographicSize;
                Vector2 offset=(Vector2)cam.transform.position-center;
                float x=(half*cam.aspect+Mathf.Sign(dir.x)*offset.x)/Mathf.Max(.01f,Mathf.Abs(dir.x));
                float y=(half+Mathf.Sign(dir.y)*offset.y)/Mathf.Max(.01f,Mathf.Abs(dir.y));
                outer=Mathf.Max(outer,Mathf.Min(x,y)+1.7f);
            }
            var pos=center+dir*outer;
            float size=1.27f+.13f*((index*3)%4);
            var body=ElderArt.Part(sky.transform,"Falling "+(WorldKind)id,PlanetAtlas.Frame((WorldKind)id,0),pos,size*48/26,13);
            falling.Add(new FallingWorld{id=id,angle=angle,outer=outer,diameter=size,previous=pos,body=body});
        }
        private void TickInfall(float dt){
            if(skyAge>=nextFall){nextFall+=FallInterval;if(nextFall<skyAge)nextFall=skyAge+FallInterval;StartFall();}
            for(int i=falling.Count-1;i>=0;i--){
                var world=falling[i];
                world.age+=dt;
                float t=Mathf.Clamp01(world.age/Descent);
                // Inward spirals accelerate angularly. The visible part takes the same time on wide displays.
                float r=t<.28f?Mathf.Lerp(world.outer,11.9f,t/.28f):Mathf.Lerp(11.9f,.42f,(t-.28f)/.72f);
                float size=world.diameter*Mathf.SmoothStep(.15f,1,Mathf.InverseLerp(.45f,2.6f,r));
                Vector2 at=center+Rotate(Vector2.right,world.angle-24*t-151*t*t*t)*r;
                var body=world.body;
                body.transform.position=at;body.transform.localScale=Vector3.one*(size*48/26);
                body.sprite=PlanetAtlas.Frame((WorldKind)world.id,world.age/2.35f);
                bool hit=r>1.35f && ImpactWorld(world.id,world.previous,at,size*.5f+.25f);
                world.previous=at;
                if(!hit && t<1)continue;
                if(hit){Flash(at,3,1.47f,.21f);SoundManager.PlayWithDistAndSPR("ImpactChaos",at,.38f);}
                Destroy(body.gameObject);falling.RemoveAt(i);
            }
        }
    }
}
