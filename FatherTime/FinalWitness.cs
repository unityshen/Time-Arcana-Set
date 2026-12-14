using UnityEngine;

namespace ChaosFlame {
    internal sealed partial class ClockElderTrial {
        private SpriteRenderer giantGlass;
        private int strikeIndex;
        private float witnessBeat,sweepSpeed,sweepAge;
        private readonly float[] angles=new float[3];
        private static readonly float[] reach={BrokenSecond.Length,10.85f,8.12f};
        private static readonly float[] handRate={1,.54f,.27f};
        private readonly Vector2[] footsteps=new Vector2[3];
        private readonly SpriteRenderer[] traces=new SpriteRenderer[3];
        private readonly SpriteRenderer[] pendulum=new SpriteRenderer[3];
        private readonly SpriteRenderer[] grains=new SpriteRenderer[24];
        private static readonly int[,] gestures={{0,1,2,1,0,2},{1,2,0,2,1,0},{2,0,1,0,2,1}};
        private void BeginGiant(){
            motion.Hide();
            giantGlass=ElderArt.Part(transform,"Heart of time",KeeperRig.Glass??ClockElderArt.Glass,center+Vector2.up,1.58f,15);
            for(int i=0;i<pendulum.Length;i++){
                var r=pendulum[i]=ElderArt.Part(transform,i==0?"Second":i==1?"Minute":"Hour",
                    i==0?ClockElderArt.Second:i==2?ClockElderArt.Hour:ClockElderArt.Hand,center,reach[i],18-i,true);
                r.transform.localScale=new Vector3(reach[i],i==0?7.5f:11.4f,1);
            }
            for(int i=0;i<grains.Length;i++)
                grains[i]=ElderArt.Part(transform,"Reversing sand",LastArt.Pixel(),center,.09f,22,true);
            page=0;move=Move.Rest;portalStep=false;
            WindClock();
        }
        private void WindClock(){
            LockCore();strikeIndex=0;witnessBeat=-.48f;sweepAge=0;
            for(int i=0;i<angles.Length;i++)angles[i]=92-page*112+i*120;
            sweepSpeed=0;
            beyondSky.windup=beyondSky.recoil=0;
            beyondSky.pose=-1;
        }
        private void TurnHands(float dt){
            sweepAge+=dt;
            bool rewind=strikeIndex>=3;
            bool turning=strikeIndex==3 && witnessBeat<.55f;
            float factor=Mathf.Clamp01(1-heart.health.CurrentHealthValue/(float)FinalHealth);
            float target=turning?0:(rewind?1.13f:-1)*(87+factor*36);
            sweepSpeed=Mathf.MoveTowards(sweepSpeed,target,dt*395);
            float alpha=Mathf.Clamp01(sweepAge*1.45f);
            bool live=sweepAge>.98f && !turning && Mathf.Abs(sweepSpeed)>12;
            for(int i=0;i<pendulum.Length;i++){
                var r=pendulum[i];r.enabled=true;
                float delta=sweepSpeed*dt*handRate[i];
                angles[i]=Mathf.Repeat(angles[i]+delta,360);
                r.transform.rotation=Quaternion.Euler(0,0,angles[i]);
                var tone=turning?Color.white:rewind?new Color(.86f,.72f,1):
                    i==0?new Color(1,.68f,.86f):i==1?new Color(.79f,.9f,1):new Color(1,.9f,.76f);
                // The minute hand stays in one piece. It loses solidity and
                // returns at the same points in every revolution sequence.
                if(i==1){
                    float pulse=Mathf.Repeat(sweepAge+.2f,3.55f);
                    float veil=Mathf.Clamp01(Mathf.Min((pulse-1.38f)/.18f,(2.61f-pulse)/.23f));
                    tone=Color.Lerp(tone,new Color(.57f,.83f,1),veil);
                    tone.a=alpha*(1-.76f*veil);r.color=tone;
                    if(veil>.35f)continue;
                }else{tone.a=alpha;r.color=tone;}
                if(!live)continue;
                if(i==0){
                    SweepSecond(angles[i],delta);
                    continue;
                }
                // Sweep the intervening arc too, including the tip on slow frames.
                int samples=Mathf.Max(1,Mathf.CeilToInt(Mathf.Abs(delta)*reach[i]*Mathf.Deg2Rad/.44f));
                for(int j=0;j<samples;j++){
                    var dir=Unit((angles[i]-delta*j/samples)*Mathf.Deg2Rad);
                    StrikeLine(center+dir*1.25f,center+dir*(reach[i]-.22f),.28f+.065f*i,28);
                }
            }
        }
        private void SweepSecond(float angle,float delta){
            foreach(var p in GameController.activePlayers){
                if(p==null || p.IsDead)continue;
                if(BrokenSecond.Hits((Vector2)p.transform.position-center,angle,delta))Damage(p,28);
            }
        }
        private void ScatterSand(){
            bool rewind=guarded && strikeIndex>=3;
            float progress=guarded?Mathf.Clamp01(witnessBeat/.87f):1-Mathf.Clamp01(punishLeft/punishDuration);
            float length=guarded?3.8f:1.88f;
            for(int i=0;i<grains.Length;i++){
                float k=Mathf.Repeat((i%8)/8f+progress*.88f,1);
                float a=i/8*2.0944f+age*(rewind?-2.7f:2.7f)+k*2.6f;
                float radius=.5f+(rewind?k:1-k)*length;
                var g=grains[i];
                Vector2 v=Unit(a)*radius;
                g.transform.position=center+new Vector2(v.x,v.y*(guarded?1:.67f));
                g.transform.rotation=Quaternion.Euler(0,0,a*Mathf.Rad2Deg-33);
                float b=Mathf.Sin(k*Mathf.PI);
                g.transform.localScale=new Vector3(.11f+b*.14f,.06f,1);
                var c=rewind?new Color(.75f,.63f,1):new Color(1,.8f,.46f);
                c.a=b*(guarded?.76f:.96f);g.color=c;
            }
        }
        private void GiantTell(Player player){
            Vector2 point=player.transform.position;
            var sky=beyondSky;
            sky.pose=gestures[page,strikeIndex];
            sky.flare=.65f;
            var axis=Unit((strikeIndex+page)*Mathf.PI/4);
            var side=new Vector2(-axis.y,axis.x);
            if(strikeIndex<3){
                // A footprint stays where the wizard was when the spell began.
                int i=strikeIndex;
                footsteps[i]=center+Vector2.ClampMagnitude(point-center,LastBackdrop.FloorRadius-1.25f);
                var trace=traces[i]=ElderArt.Part(transform,"Past step",WitnessTell.Face(0,true),footsteps[i],1.62f,21,true);
                trace.color=new Color(.78f,.65f,1,.68f);
            }else{
                int i=5-strikeIndex;
                if(traces[i]!=null)Destroy(traces[i].gameObject);
                Mark(null,footsteps[i],Vector2.zero,1.24f,.58f,26);
                if(strikeIndex==3){
                    sky.flare=1;
                    SoundManager.PlayWithDistAndSPR("ChaosLightningCrackle",center,.7f);
                }
            }
            if(sky.pose==0){
                // A cross, then two offset cuts that follow a late change of direction.
                Mark(player,point,axis,.47f,.74f,27);
                Mark(player,point,side,.45f,.87f,25);
                for(int n=-1;n<=1;n+=2)
                    Mark(player,point+side*(n*2.65f),axis,.40f,1.02f,23);
            }else if(sky.pose==1){
                Mark(player,point,Vector2.zero,1.68f,.86f,30);
                for(int n=-1;n<=1;n+=2)
                    Mark(player,point+axis*(3.48f*n),Vector2.zero,1.36f,1.04f,23);
            }else{
                for(int n=-2;n<=2;n++)
                    Mark(player,point+side*(n*2.64f),axis,n==0?.51f:.39f,.73f+.14f*Mathf.Abs(n),n==0?29:21);
            }
            SoundManager.PlayWithDistAndSPR("CrestSpinUp",point,.34f);
        }
        private void TickGiant(Player p,float dt){
            age+=dt;
            if(!splitStage && heart.health.CurrentHealthValue<=FinalHealth/2)StartFracture(p);
            if(splitStage){TickFracture(p,dt);return;}
            TickEffects(dt);
            var sky=beyondSky;
            hurtBeat=Mathf.Max(0,hurtBeat-dt);
            if(guarded){
                // Tighten only the giant's cast cadence; hands, fire pulses and
                // vulnerability use actual game seconds.
                float step=dt*1.23f;
                float prior=witnessBeat;witnessBeat+=step;
                if(prior<0 && witnessBeat>=0)GiantTell(p);
                if(witnessBeat>=0){
                    sky.windup=Mathf.Clamp01(witnessBeat/.67f)*(1-Mathf.Clamp01((witnessBeat-.67f)/.15f));
                    sky.recoil=Mathf.Clamp01(1-Mathf.Abs(witnessBeat-.85f)/.21f);
                }
                TurnHands(dt);
                ImpactImprints(step);
                if(witnessBeat>=1.22f && marks.Count==0){
                    witnessBeat=-.035f;
                    if(++strikeIndex>=6){
                        foreach(var pointer in pendulum)pointer.enabled=false;
                        sky.pose=-1;sky.windup=sky.recoil=0;
                        EndArts();OpenCore();
                    }
                }
            }else{
                if(heart.health.CurrentHealthValue<lastHp)sky.flare=1;
                if(WindowOver(dt)){
                    page=(page+1)%3;WindClock();
                }
            }
            ScatterSand();
            float beatPhase=guarded?witnessBeat:punishDuration-punishLeft;
            float flip=guarded && strikeIndex!=3?0:180*Mathf.SmoothStep(0,1,Mathf.Clamp01(beatPhase*1.8f));
            giantGlass.color=guarded?new Color(.74f,.64f,.92f,.87f):Color.white;
            giantGlass.transform.position=center+new Vector2(hurtBeat*Mathf.Sin(age*100),1.12f+.09f*Mathf.Sin(age*5));
            giantGlass.transform.rotation=Quaternion.Euler(0,0,flip);
        }
        private void ClearGiant(){
            CloseFracture();
            if(giantGlass!=null)Destroy(giantGlass.gameObject);
            
            foreach(var r in traces)if(r!=null)Destroy(r.gameObject);
            foreach(var r in grains)if(r!=null)Destroy(r.gameObject);
            foreach(var r in pendulum)if(r!=null)Destroy(r.gameObject);
        }
    }
}
