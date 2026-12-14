using UnityEngine;

namespace ChaosFlame {
    internal sealed partial class ClockElderTrial {
        private static readonly float[] Tempo={1.04f,1f,1.13f,.95f,1.18f,1.08f,1.14f,1.02f,1.11f};
        private int page,cursor,edge,reflected;
        private float restTick;
        private bool interrupted;
        private readonly SpriteRenderer[] cue=new SpriteRenderer[4];
        private readonly Vector2[] origins=new Vector2[4],ends=new Vector2[4];
        private void ClearCue(){
            for(int i=0;i<cue.Length;i++){
                if(cue[i]!=null)Destroy(cue[i].gameObject);
                cue[i]=null;
            }
        }
        private void DriftAtRest(float dt){
            // Slow arc around the centre keeps the opening reachable by melee attacks.
            Vector2 radial=start-center;
            if(radial.sqrMagnitude<.01f)radial=Vector2.down;
            float elapsed=Mathf.Min(beat+dt,wind);
            float radius=Mathf.MoveTowards((start-center).magnitude,5.4f,.43f*elapsed);
            float angle=(page%2==0?1:-1)*elapsed*42f/Mathf.Max(4,radial.magnitude);
            Vector2 next=center+Rotate(radial.normalized,angle)*radius;
            if(Mathf.Abs(aim.x-next.x)>.25f)facing=aim.x<next.x;
            shell.Move(next);
        }
        private void HealAtRest(float dt){
            restTick+=Mathf.Min(dt,Mathf.Max(0,wind-beat));
            while(restTick>=.49999f){
                restTick-=.5f;
                int hp=heart.health.CurrentHealthValue;
                int gain=Mathf.Min(5,FinalHealth-hp);
                if(gain<=0)continue;
                heart.health.CurrentHealthValue=hp+gain;
                Number(heart,"+"+gain,new Color(.43f,1,.72f),1.82f);
            }
        }
        private void Warn(int i,Vector2 from,Vector2 to){
            origins[i]=from;ends[i]=to;
            if((to-from).sqrMagnitude<.01f)to=from+(center-from).normalized*2f;
            ends[i]=to;
            var delta=to-from;
            var sr=cue[i]=ElderArt.Part(transform,"Cut preview",ClockElderArt.Hand,from,delta.magnitude,20,true);
            sr.transform.right=delta.normalized;
            sr.transform.localScale=new Vector3(delta.magnitude,3.7f,1);
            sr.color=new Color(.85f,.55f,1,.49f);
        }
        private readonly Vector2[] trail=new Vector2[5];
        private float trailTime;
        private int trailCount;
        private void RecordTrail(Player target,float dt){
            if(target==null || target.GetComponent<SingularityCapture>()!=null)return;
            trailTime-=dt;
            if(trailTime>0)return;
            trailTime=.28f;
            for(int i=trail.Length-1;i>0;i--)trail[i]=trail[i-1];
            trail[0]=target.transform.position;trailCount=Mathf.Min(trailCount+1,trail.Length);
        }
        private void PreparePage(Vector2 dir){
            edge=0;
            switch(move){
                case Move.RewindCut:
                    // Newest footprint first, then two older positions at alternating angles.
                    wind=.88f;recovery=.76f;
                    for(int i=0;i<3;i++){
                        Vector2 pt=i==0 || trailCount<=2*i?aim:trail[2*i];
                        Vector2 axis=Rotate(dir,60*i)*3.25f;
                        Warn(i,ClampArena(pt-axis),ClampArena(pt+axis));
                    }
                    break;
                case Move.Pendulum:
                    wind=.59f;recovery=.71f;
                    Vector2 reach=Rotate(dir,90)*3.75f;
                    for(int i=0;i<2;i++){
                        Vector2 pt=aim+dir*(i==0?.71f:-.71f);
                        Warn(i,ClampArena(pt-reach),ClampArena(pt+reach));
                        reach=-reach;
                    }
                    break;
                case Move.Lunge:
                    wind=.24f;recovery=.29f;
                    landing=ClampArena(start+dir*Mathf.Min(7.5f,Vector2.Distance(start,aim)+1.18f));
                    Warn(0,start,landing);break;
                case Move.Scythe:
                    wind=.25f;recovery=.55f;GuideDisk(start,2.56f);break;
                case Move.Cross:
                    wind=.68f;recovery=.43f;
                    for(int i=0;i<2;i++){
                        var span=Rotate(dir,i==0?-44:46)*4.7f;
                        Warn(i,ClampArena(aim-span),ClampArena(aim+span));
                    }break;
                case Move.Bellfall:
                    wind=1.06f;recovery=.68f;
                    for(int i=0;i<4;i++){
                        var across=Rotate(dir,90)*((i-1.5f)*1.53f);
                        Warn(i,ClampArena(aim+across-dir*4.5f),ClampArena(aim+across+dir*4.5f));
                    }break;
                case Move.GateCut:
                    wind=.82f;recovery=.35f;OpenFold(dir);
                    Warn(0,outPoint,ClampArena(outPoint+exitDir*8));break;
                case Move.Reversal:
                    reflected=0;wind=1.12f;recovery=.29f;
                    guide=ElderArt.Part(transform,"Reversal guard",ClockElderArt.Ring,start,3.16f,20,true);
                    cue[0]=ElderArt.Part(transform,"Reversal mark",ClockElderArt.Ring,aim,3.12f,19,true);
                    SoundManager.PlayWithDistAndSPR("CrestSpinUp",start,.4f);break;
            }
        }
        private void Edge(int index,int damage){
            var a=origins[index];var b=ends[index];var delta=b-a;
            if(cue[index]!=null)Destroy(cue[index].gameObject);
            cue[index]=null;
            RiftBladeState.SpawnSlashArc((a+b)*.5f+Vector2.up*.52f,delta.normalized,delta.magnitude+.63f,new Color(.91f,.75f,1));
            StrikeLine(a,b,.49f,damage);
            SoundManager.PlayWithDistAndSPR("ImpactChaos",a,.44f);
        }
        private void ScytheCut(){
            var dir=Rotate((aim-start).sqrMagnitude<.01f?Vector2.right:(aim-start).normalized,edge==0?-32:edge==1?48:-6);
            RiftBladeState.SpawnSlashArc(start+Vector2.up*.59f+dir*.47f,edge==1?-dir:dir,5.35f,Color.white);
            StrikeLine(start,start,2.56f,19);edge++;
            SoundManager.PlayWithDistAndSPR("ImpactChaos",start,.44f);
        }
        private void PageMotion(float t){
            if(!fired){
                for(int i=0;i<cue.Length;i++)if(cue[i]!=null)
                    cue[i].color=new Color(1,.83f,.93f,.54f+t*.44f);
                if(move==Move.Reversal && guide!=null){
                    guide.color=new Color(1,.62f,.28f,.7f+Mathf.Sin(t*12)*.2f);
                    guide.transform.Rotate(0,0,-Time.deltaTime*180);
                }
                return;
            }
            if(move==Move.Scythe){
                while(edge<3 && beat-wind>=edge*.15f)ScytheCut();
            }else if(move==Move.RewindCut || move==Move.Pendulum){
                bool pendulum=move==Move.Pendulum;
                while(edge<(pendulum?2:3) && beat-wind>=edge*(pendulum?.52f:.27f)){
                    Edge(edge++,pendulum?22:17);
                }
            }else if(move==Move.Cross || move==Move.Bellfall){
                int n=move==Move.Cross?2:4;
                while(edge<n && beat-wind>=edge*.16f)Edge(edge++,17);
            }
        }
        private void FirePage(){
            switch(move){
                case Move.Reversal:
                    ClearCue();
                    if(reflected>0){
                        RiftBladeState.SpawnSlashArc(aim+Vector2.up*.64f,(aim-start).normalized,3.9f,new Color(1,.65f,.41f));
                        StrikeLine(aim,aim,1.56f,reflected);
                    }
                    break;
                case Move.Scythe:ScytheCut();break;
                case Move.GateCut:
                    Portal(start,true);Portal(outPoint,false);shell.Move(outPoint);
                    gatesLeft=.24f;Edge(0,23);break;
                case Move.Pendulum:Edge(edge++,22);break;
                case Move.RewindCut:case Move.Cross:case Move.Bellfall:Edge(edge++,17);break;
                case Move.Lunge:Edge(0,21);break;
            }
        }
    }
}
