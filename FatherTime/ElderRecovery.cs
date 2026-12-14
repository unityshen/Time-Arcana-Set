using System.Collections;
using UnityEngine;

namespace ChaosFlame {
    internal sealed partial class ClockElderTrial {
        private int droppedGlass,healed;
        private readonly Vector2[] echoFeet=new Vector2[2];
        private readonly int[] maximum=new int[2];


        internal static void Number(Entity target,string label,Color tint,float height){
            if(target==null || OverheadNumberPool.damageNumberList==null)return;
            Vector3 pos=target.transform.position+Vector3.up*height;
            OverheadNumberPool.DisplayOverheadNumber(label,pos,tint,OverheadNumber.defaultBorderColor,
                pos,target.transform,1.1f,false);
        }
        private Transform drainAnchor;
        internal void CoreNumber(Vector2 center,int lost){
            if(OverheadNumberPool.damageNumberList==null)return;
            // Passing the hidden player's Transform overrides the position in the native pool.
            Vector2 anchor=center+new Vector2(3.85f,.18f);
            if(drainAnchor==null){
                drainAnchor=new GameObject("Horizon numbers").transform;
                drainAnchor.SetParent(transform,false);
            }
            drainAnchor.position=anchor;
            OverheadNumberPool.DisplayOverheadNumber(lost.ToString(),center,new Color(1,.65f,.80f),
                OverheadNumber.defaultBorderColor,anchor,drainAnchor,1.32f,false);
        }
        private void CheckGlass(){
            for(int i=0;i<4;i++){
                if((droppedGlass&(1<<i))!=0 || Alive(actors[i+1]))continue;
                droppedGlass|=1<<i;
                var at=center+new Vector2(i%2==0?-4.35f:4.35f,i<2?-2.92f:2.92f);
                if(sealRound==1)LootManager.DropHealth(at,1);
                else LootManager.DropPlat(at,5);
            }
        }
        private void TrackEchoes(){
            healed=0;
            if(actors[0] is Player wizard)CacheRest(wizard);
            for(int i=0;i<2;i++){
                echoFeet[i]=actors[i].transform.position;
                maximum[i]=Mathf.RoundToInt(actors[i].health.healthStat.ModifiedValue);
            }
        }
        private bool CheckRecovery(){
            int group=0;bool trigger=false;
            for(int i=0;i<2;i++){
                var e=actors[i];if(!Alive(e))continue;
                echoFeet[i]=e.transform.position;group|=1<<i;
                if(healed>=2)continue;
                if(e.GetComponent<SingularityCapture>()!=null)return false;
                if(e.health.CurrentHealthValue<=Mathf.Max(1,maximum[i]/(healed==0?2:5)))trigger=true;
            }
            if(!trigger || restoringTwins)return false;
            healed++;StartCoroutine(Respite(group));return true;
        }
        private readonly SpriteRenderer[] resting=new SpriteRenderer[2];
        private readonly bool[] visible=new bool[2];
        private void ClearRecovery(){
            for(int i=0;i<2;i++){
                if(resting[i]==null)continue;
                if(actors.Count>i && actors[i]!=null && actors[i].spriteRenderer!=null)actors[i].spriteRenderer.enabled=visible[i];
                Destroy(resting[i].gameObject);resting[i]=null;
            }
        }
        private IEnumerator Respite(int group){
            var focus=System.Array.Find(GameController.activePlayers,p=>p!=null && !p.IsDead);
            if(focus==null)yield break;
            restoringTwins=true;
            var cam=Camera.main;
            Vector2 middle=cam!=null?(Vector2)cam.transform.position:(Vector2)focus.transform.position;
            middle=center+Vector2.ClampMagnitude(middle-center,5.5f);
            var seats=new[]{middle+new Vector2(-3.36f,.27f),middle+new Vector2(3.36f,.27f)};
            ChronoStopEffect waves=null;
            var faces=new SpriteRenderer[2];var minute=new SpriteRenderer[2];
            var hour=new SpriteRenderer[2];var hubs=new SpriteRenderer[2];
            try{
                StopScene(focus);

                for(int i=0;i<2;i++)if((group&(1<<i))!=0){
                    var e=actors[i];
                    Portal(e.transform.position,true);
                    e.rigidbody2D.position=seats[i];e.transform.position=seats[i];Portal(seats[i],false);
                    faces[i]=ClockElderArt.Place(transform,"Echo clock",ClockElderArt.Dial,seats[i],4.3f,true,33);
                    minute[i]=ClockElderArt.Place(transform,"Echo minute",ClockElderArt.Hand,seats[i],1.99f,true,35);
                    hour[i]=ClockElderArt.Place(transform,"Echo hour",ClockElderArt.Hour,seats[i],1.39f,true,34);
                    hubs[i]=ClockElderArt.Place(transform,"Echo pivot",ClockElderArt.Hub,seats[i],.34f,true,36);
                    var sr=resting[i]=new GameObject("Echo power up").AddComponent<SpriteRenderer>();
                    sr.transform.SetParent(transform,false);
                    sr.sortingLayerName="Overlay";sr.sortingOrder=16;
                    sr.color=new Color(1.38f,.50f,.46f);
                    var halo=ElderContrast.Ring(sr.transform,2.15f);
                    halo.transform.position=(Vector3)seats[i];
                    halo.transform.localScale=new Vector3(2.15f,1.04f,1);
                    sr.flipX=e.spriteRenderer.flipX;
                    visible[i]=e.spriteRenderer.enabled;e.spriteRenderer.enabled=false;
                }
                Player first=(group&1)!=0?actors[0] as Player:null;
                Player second=(group&2)!=0?actors[1] as Player:null;
                if(first!=null || second!=null){
                    var visual=new GameObject("Twin clock fronts");visual.transform.SetParent(transform,false);
                    waves=visual.AddComponent<ChronoStopEffect>();
                    waves.StartEffect(first??second,first==null?null:second,true);
                }
                int tick=0;bool locked=false;
                for(float a=0;tick<HealTicks;a+=Time.deltaTime){
                    int step=Mathf.Min(HealTicks,Mathf.FloorToInt(a*2));
                    float poseTime=a*.5f;
                    if(!locked && a>=.42f){
                        locked=true;SoundManager.PlayAudio("ImpactChaos",.65f);
                        CameraController.ShakeCamera(.15f);
                    }
                    float lockIn=Mathf.Clamp01(a/.42f);
                    float turn=1-(1-lockIn)*(1-lockIn);
                    float pulse=Mathf.Max(0,1-Mathf.Abs(a-.42f)*4);
                    float radius=2.7f+1.05f*turn+1.48f*pulse+.11f*Mathf.Cos(a*6.283f);
                    float opacity=Mathf.Clamp01((5-a)*5);

                    for(int i=0;i<2;i++){
                        var e=actors[i];var sr=resting[i];if(sr==null || !Alive(e))continue;
                        e.rigidbody2D.position=seats[i];e.transform.position=seats[i];
                        float sign=i==0?1:-1;
                        faces[i].transform.localScale=Vector3.one*radius;
                        faces[i].color=new Color(.97f,.79f,1,(.75f+.25f*pulse)*opacity);
                        minute[i].transform.localScale=new Vector3(radius*.47f,3.6f,1);
                        hour[i].transform.localScale=new Vector3(radius*.32f,3.3f,1);
                        minute[i].transform.rotation=Quaternion.Euler(0,0,90+sign*430*(1-turn));
                        hour[i].transform.rotation=Quaternion.Euler(0,0,90+sign*(58+163*(1-turn)));
                        minute[i].color=hour[i].color=hubs[i].color=new Color(1,.87f,.95f,opacity);
                        e.spriteRenderer.enabled=false;
                        sr.color=new Color(1.55f,.72f+.1f*Mathf.Sin(poseTime*6.28f),.61f);
                        if(powerFrames.Length>0){
                            sr.sprite=powerFrames[(int)(poseTime*12)%powerFrames.Length];
                            sr.sharedMaterial=e.spriteRenderer.sharedMaterial;
                            sr.transform.position=e.spriteRenderer.transform.position+Vector3.up*(.06f+.06f*Mathf.Sin(poseTime*6.28f));
                            sr.transform.localScale=e.spriteRenderer.transform.lossyScale;
                        }else{
                            sr.sharedMaterial=e.spriteRenderer.sharedMaterial;
                            sr.sprite=e.spriteRenderer.sprite;
                            sr.transform.position=e.spriteRenderer.transform.position;
                            sr.transform.localScale=e.spriteRenderer.transform.lossyScale;
                        }
                        if(step>tick){
                            int total=Mathf.RoundToInt(maximum[i]/3f);
                            int portion=total*step/HealTicks-total*tick/HealTicks;
                            int before=e.health.CurrentHealthValue;
                            e.health.CurrentHealthValue=Mathf.Min(maximum[i],before+portion);
                            if(e.health.CurrentHealthValue>before)Number(e,"+"+(e.health.CurrentHealthValue-before),Color.green,2.65f);
                            if(step==1 || step==HealTicks)SoundManager.PlayWithDistAndSPR("Powerup",e.transform.position,.56f);
                        }
                    }
                    tick=step;
                    yield return null;
                }
                // Award once per surviving echo. Use the native 25-HP pickup after the heal.
                for(int i=0;i<2;i++)
                    if((group&(1<<i))!=0 && Alive(actors[i]))LootManager.DropHealth(seats[i],2);
            }finally{
                restoringTwins=false;EndCounter();ClearRecovery();
                foreach(var set in new[]{faces,minute,hour,hubs})
                    foreach(var sprite in set)if(sprite!=null)Destroy(sprite.gameObject);
                if(waves!=null)waves.FinishEffect();
            }
        }
        private const int HealTicks=10;
        private Sprite[] powerFrames=new Sprite[0];
        private void CacheRest(Player boss){
            var source=boss.anim;
            if(source==null || source.runtimeAnimatorController==null || powerFrames.Length>0)return;
            foreach(var clip in source.runtimeAnimatorController.animationClips)
                if(clip!=null && clip.name.IndexOf("ChargeDown",System.StringComparison.OrdinalIgnoreCase)>=0){

                    // Animation curves bind to the named child below the animator, not to its root.
                    var host=new GameObject("Power pose sampler");
                    var path=new System.Collections.Generic.Stack<string>();
                    var tr=boss.spriteRenderer.transform;
                    while(tr!=null && tr!=source.transform){path.Push(tr.name);tr=tr.parent;}
                    var node=host.transform;
                    while(path.Count>0){var child=new GameObject(path.Pop()).transform;child.SetParent(node,false);node=child;}
                    var sr=node.gameObject.AddComponent<SpriteRenderer>();
                    var driver=host.AddComponent<Animator>();
                    driver.runtimeAnimatorController=source.runtimeAnimatorController;
                    driver.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                    driver.Rebind();
                    var frames=new System.Collections.Generic.List<Sprite>();
                    for(int i=0;i<Mathf.CeilToInt(clip.length*12);i++){
                        driver.Play("ChargeDown",0,i/12f/clip.length);
                        driver.Update(0);
                        if(sr.sprite==null)clip.SampleAnimation(host,i/12f);
                        if(sr.sprite!=null)frames.Add(sr.sprite);
                    }
                    powerFrames=frames.ToArray();host.SetActive(false);Destroy(host);break;
                }
        }
        private IEnumerator TwinSpoils(Player focus){

            for(int i=0;i<2;i++){
                LootManager.DropHealth(echoFeet[i],2);
                yield return StartCoroutine(GemRain(echoFeet[i],focus,50));
            }
        }
        private IEnumerator GemRain(Vector2 origin,Player p,int amount){
            // The native wallet is shared. Animate a handful of gems and credit the bundle once.
            Sprite icon=System.Array.Find(Resources.FindObjectsOfTypeAll<Sprite>(),x=>x.name=="Platinum");
            var rays=new SpriteRenderer[amount==200?20:9];
            for(int i=0;i<rays.Length;i++){
                var sr=rays[i]=ElderArt.Part(transform,"Returning gem",icon??ClockElderArt.Hub,origin,.36f,32);
                sr.sortingLayerName="Overlay";
                if(icon==null)sr.color=new Color(.72f,.52f,1);
            }
            for(float a=0;a<.94f;a+=Time.deltaTime){
                for(int i=0;i<rays.Length;i++){
                    float q=Mathf.Clamp01((a-.19f*i/rays.Length)/.75f);
                    Vector2 offset=Rotate(Vector2.up,i*137.5f)*(.6f+.25f*(i%3));
                    rays[i].transform.position=Vector2.Lerp(origin,(Vector2)p.transform.position+Vector2.up,q*q)+
                        (offset+Vector2.up*.7f)*Mathf.Sin(Mathf.PI*q);
                }
                yield return null;
            }
            foreach(var r in rays)Destroy(r.gameObject);
            int old=Player.platWallet.balance;
            Player.platWallet.Deposit(amount);
            Number(p,"+"+(Player.platWallet.balance-old),new Color(.83f,.63f,1),2.5f);
            SoundManager.PlayAudio("Gem");
        }
    }
}
