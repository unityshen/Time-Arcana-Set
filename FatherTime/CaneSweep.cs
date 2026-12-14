using UnityEngine;

namespace ChaosFlame {
    internal sealed partial class ClockElderTrial {
        private SpriteRenderer staffTrail;
        private static Sprite caneLight;
        // One small, point-filtered crescent in cane-local coordinates. Its
        // leading edge is exactly at the tip, trailing the sweep in either hand.
        private static Sprite CaneLight(){
            if(caneLight!=null)return caneLight;
            const int size=66;
            var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++){
                float dx=x-32.5f,dy=y-32.5f;
                float u=Mathf.Atan2(dy,dx)*Mathf.Rad2Deg/99f;
                if(u<0 || u>1)continue;
                float r=Mathf.Sqrt(dx*dx+dy*dy);
                float depth=29.5f-r;
                float taper=1-u;
                Color32 c;
                if(depth>=-.5f && depth<.6f+4.1f*taper*taper){
                    c=depth<.5f?new Color32(52,26,83,216):
                      depth<1.7f && u<.61f?new Color32(254,225,173,255):
                      depth<2.7f?new Color32(207,147,237,244):new Color32(121,67,179,202);
                }else if(depth>5.4f && depth<6.8f && u>.06f && u<.51f)
                    c=new Color32(205,156,229,179);
                else if(depth<-1.3f && depth>-2.5f && u>.21f && u<.71f)
                    c=new Color32(247,193,123,194);
                else continue;
                pixels[y*size+x]=c;
            }
            var tex=new Texture2D(size,size,TextureFormat.RGBA32,false){
                filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            tex.SetPixels32(pixels);tex.Apply(false,true);
            return caneLight=Sprite.Create(tex,new Rect(0,0,size,size),Vector2.one*.5f,11.3f,0,SpriteMeshType.FullRect);
        }
        private void TraceStaff(Vector2 grip,Vector2 tip,int side,float t){
            if(staffTrail==null){
                staffTrail=ElderArt.Part(transform,"Trailing second",CaneLight(),grip,1,31);
                staffTrail.transform.localScale=Vector3.one;
            }
            staffTrail.enabled=t>.39f && t<.97f;
            if(!staffTrail.enabled)return;
            staffTrail.transform.position=grip;staffTrail.transform.right=tip-grip;
            staffTrail.flipY=side<0;
            float alpha=Mathf.InverseLerp(.39f,.57f,t)*Mathf.InverseLerp(.97f,.7f,t);
            staffTrail.color=new Color(1,1,1,alpha);
        }

        // A live lunge never walks across the chasm. If the wizard has crossed,
        // take a portal first. The echo retraces the committed line, without
        // tracking a dodge a second time.
        private void PrepareGroundCut(Player p){
            bool echo=groundMove==GroundMove.Reprise;
            if((groundOrigin.x-center.x)*(groundAim.x-center.x)<=0 ||
               Vector2.Distance(groundOrigin,groundAim)>6.1f){
                Portal(groundOrigin,true);groundOrigin=PickBank(p,false);
                shell.Move(groundOrigin);Portal(groundOrigin,false);
            }
            var dir=(groundAim-groundOrigin).normalized;
            if(dir.sqrMagnitude<.01f)dir=facing?Vector2.left:Vector2.right;
            facing=dir.x<0;
            float length=Mathf.Clamp(Vector2.Distance(groundAim,groundOrigin)+1.8f,3.65f,7.1f);
            groundAim=center+Vector2.ClampMagnitude(groundOrigin+dir*length-center,12.85f);
            groundLand=groundOrigin;
            if(!echo){
                var landing=Vector2.ClampMagnitude(groundAim-center,11.6f);
                int side=groundOrigin.x<center.x?-1:1;
                landing.x=side*Mathf.Max(1.95f,side*landing.x);
                groundLand=center+Vector2.ClampMagnitude(landing,11.85f);
            }
            Vector2 axis=groundAim-groundOrigin;
            guide=ElderArt.Part(transform,"Rift path",CouncilEffects.Lane,(groundOrigin+groundAim)*.5f,axis.magnitude,24,true);
            guide.transform.right=axis;
            guide.transform.localScale=new Vector3(axis.magnitude,1.38f/guide.sprite.bounds.size.y,1);
        }
        private void DrawGroundCut(float t){
            bool echo=groundMove==GroundMove.Reprise;
            var at=Vector2.Lerp(groundOrigin,groundLand,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.5f,.78f,t)));
            shell.Move(at);
            motion.Draw(at,facing,t<.48f?ElderPose.Kneel:t<.69f && !echo?ElderPose.Rush:ElderPose.Cut,
                Mathf.InverseLerp(.44f,.95f,t),age,true,false);
            if(guide!=null)guide.color=new Color(.88f,.64f,1,.37f+t);
            if(groundFired || t<.60f)return;
            groundFired=true;
            if(guide!=null)Destroy(guide.gameObject);
            var axis=groundAim-groundOrigin;
            RiftBladeState.SpawnSlashArc((groundOrigin+groundAim)*.5f+Vector2.up*.65f,
                axis.normalized,axis.magnitude+.42f,new Color(1,.8f,1));
            StrikeLine(groundOrigin,groundAim,.69f,echo?18:22);
            if(echo)repeats.Add(new RepeatHit{at=age+.61f,a=groundAim,b=groundOrigin,radius=.69f,damage=17});
            SoundManager.PlayWithDistAndSPR("ImpactChaos",at,.44f);
        }
    }
}
