using System.Collections;
using UnityEngine;

namespace ChaosFlame
{
    internal sealed partial class ClockElderTrial
    {
        private IEnumerator SplitHour(){
            var origin=motion.Feet;
            var blades=new SpriteRenderer[2];
            var shadows=new SpriteRenderer[2];
            var forms=new SpriteRenderer[2];
            var traces=new SpriteRenderer[6];
            // Echoes take the actual players' silhouettes before the live combat actors take over.
            for(int k=0;k<traces.Length;k++){
                traces[k]=ElderArt.Part(transform,"Escapement",ClockElderArt.Hand,center,10,16,true);
                traces[k].enabled=false;
            }
            for(int i=0;i<2;i++){
                blades[i]=ElderArt.Part(transform,"Sundered minute",ClockElderArt.Hand,center,10,18,true);
                shadows[i]=ElderArt.Part(transform,"Twin birth",ElderArt.Fx(0,0),center,3,12);
                var player=EchoSource(i==0?-1:1);
                if(player==null || player.spriteRenderer==null)continue;
                var src=player.spriteRenderer;
                var form=forms[i]=new GameObject("Hour reflection").AddComponent<SpriteRenderer>();
                form.transform.SetParent(transform,true);
                form.sharedMaterial=src.sharedMaterial;
                form.sprite=src.sprite;form.sortingLayerName="Overlay";form.sortingOrder=10;
                var scale=src.transform.lossyScale;
                scale.x=(i==0?1:-1)*Mathf.Abs(scale.x);
                form.transform.localScale=scale;
                form.enabled=false;
            }
            SoundManager.PlayAudio("CrestSpinUp");
            var size=dial.transform.localScale;
            int beatIndex=0;
            for(float elapsed=0;elapsed<1.95f;elapsed+=Time.deltaTime){
                float a=Mathf.SmoothStep(0,1,elapsed/.86f);
                float b=Mathf.SmoothStep(0,1,(elapsed-.82f)/.78f);
                float fade=Mathf.Clamp01((elapsed-1.54f)/.41f);
                dial.transform.localScale=size*Mathf.Lerp(1,.29f,a-b);
                dial.transform.rotation=Quaternion.Euler(0,0,-180*(a+b));
                dial.color=new Color(.88f,.71f,1,.87f-.55f*b);
                for(int j=0;j<traces.Length;j++){
                    var trace=traces[j];float lag=(j%3+1)*.045f;
                    float spin=Mathf.SmoothStep(0,1,(elapsed-lag)/.86f);
                    trace.enabled=elapsed>lag && elapsed<.94f;
                    if(!trace.enabled)continue;
                    trace.transform.rotation=Quaternion.Euler(0,0,(j<3?180:0)+270*(1-spin));
                    trace.transform.localScale=new Vector3(10-7*spin,4.2f,1);
                    trace.color=new Color(.80f,.46f,1,(.54f-.13f*(j%3))*(1-b));
                }
                if(elapsed<1.02f){
                    float settle=Mathf.SmoothStep(0,1,(elapsed-.12f)/.39f);
                    Vector2 pos=Vector2.Lerp(origin,center,settle);
                    motion.Draw(pos,origin.x>center.x,elapsed<.18f?ElderPose.Recoil:elapsed<.48f?ElderPose.Rush:ElderPose.Invoke,
                        elapsed<.18f?elapsed/.18f:settle,elapsed,false,false,a);
                }
                else motion.Hide();
                if(beatIndex==0 && elapsed>=.86f){
                    beatIndex++;ChaosBurst.Spawn(center,18);SoundManager.PlayAudio("ImpactChaos");
                }
                for(int i=0;i<2;i++){
                    float sign=i==0?-1:1;
                    var hand=blades[i];
                    hand.transform.rotation=Quaternion.Euler(0,0,(i==0?180:0)+270*(1-a));
                    hand.transform.localScale=new Vector3((10-7*a)*(1-b),5.7f*(1-b),1);
                    hand.transform.position=center;
                    hand.color=new Color(1,.87f,1,1-b);
                    var flame=shadows[i];
                    float flight=Mathf.SmoothStep(0,1,(elapsed-.90f)/.76f);
                    float arc=Mathf.Sin(Mathf.PI*flight);
                    Vector2 foot=center+new Vector2(sign*(2.8f*flight+.42f*arc),1.05f*arc);
                    if(forms[i]!=null){
                        var form=forms[i];
                        form.enabled=flight>0;
                        form.transform.position=foot;
                        form.color=new Color(1,.43f,.57f,Mathf.Clamp01(3*flight));
                    }
                    flame.transform.position=foot+Vector2.up*.86f;
                    flame.sprite=ElderArt.Fx(0,Mathf.Repeat(elapsed*1.8f,1));
                    flame.color=new Color(1,.65f,.76f,Mathf.Clamp01(b*3)*(1-fade*.68f));
                }
                while(beatIndex>=1 && beatIndex<=3 && b>=beatIndex*.28f){
                    for(int s=-1;s<=1;s+=2)Flash(center+Vector2.right*(s*beatIndex*2.8f),3,2.9f,.43f);
                    beatIndex++;
                }
                if(beatIndex==4 && elapsed>=1.63f){
                    beatIndex++;
                    for(int sign=-1;sign<=1;sign+=2){
                        var p=center+Vector2.right*(sign*2.8f);
                        Flash(p,4,2.65f,.32f);ChaosBurst.Spawn(p,8);
                    }
                    SoundManager.PlayAudio("Teleport");
                }
                TickEffects(Time.deltaTime);yield return null;
            }
            foreach(var r in forms)if(r!=null)Destroy(r.gameObject);
            foreach(var r in traces)Destroy(r.gameObject);
            foreach(var r in blades)Destroy(r.gameObject);
            foreach(var r in shadows)Destroy(r.gameObject);
            dial.transform.localScale=size;dial.transform.rotation=Quaternion.identity;
            GameController.PauseAllPlayers(false);Rewinding=false;StartPhase(2);
        }
        private IEnumerator Dismiss(){
            var party=GameController.activePlayers;
            var target=System.Array.Find(party,p=>p!=null && !p.IsDead);
            Vector2 at=target==null?center:(Vector2)target.transform.position;
            Vector2 dir=(at-center).normalized;
            if(dir.sqrMagnitude<.1f)dir=Vector2.down;
            Vector2 home=ClampArena(at-dir*3.15f);
            var origin=motion.Feet;
            for(float t=0;t<.68f;t+=Time.deltaTime){
                float u=Mathf.Clamp01(t/.68f);
                motion.Draw(Vector2.Lerp(origin,home,Mathf.SmoothStep(0,1,u)),dir.x<0,
                    u<.32f?ElderPose.Recoil:ElderPose.Rise,u<.32f?u/.32f:(u-.32f)/.68f,t,false,false);
                yield return null;
            }
            motion.Draw(home,dir.x<0,ElderPose.Rest,0,0,false,false);
            while(!ClockElderChoice.Homecoming())yield return null;
            var end=at-dir*1.12f;
            SoundManager.PlayAudio("Teleport");
            bool struck=false;
            var origins=new Vector2[party.Length];
            for(float t=0;t<1.52f;t+=Time.deltaTime){
                float q=Mathf.Clamp01((t-.67f)/.32f);
                motion.Draw(Vector2.Lerp(home,end,Mathf.SmoothStep(0,1,t/.45f)),dir.x<0,
                    t<.45f?ElderPose.Rush:t<.67f?ElderPose.Invoke:t<1?ElderPose.Cast:ElderPose.Bow,t<.45f?t/.45f:t<.67f?(t-.45f)/.22f:t<1?q:(t-1)/.52f,t,false,false);
                if(t>=.67f){
                    for(int i=0;i<party.Length;i++){
                        var p=party[i];if(p==null || p.IsDead)continue;
                        if(!struck){
                            origins[i]=p.transform.position;
                            int loss=Mathf.Max(0,p.health.CurrentHealthValue-1);
                            p.health.CurrentHealthValue=1;
                            if(loss>0)Number(p,loss.ToString(),new Color(1,.35f,.25f),1.5f);
                            Flash(origins[i],4,3,.31f);ChaosBurst.Spawn(origins[i],12);
                        }
                        var dest=Vector2.Lerp(origins[i],ClampArena(origins[i]+dir*4),1-(1-q)*(1-q));
                        p.rigidbody2D.position=dest;p.transform.position=dest;
                    }
                    if(!struck)SoundManager.PlayAudio("ImpactChaos");
                    struck=true;
                }
                TickEffects(Time.deltaTime);yield return null;
            }
            GameController.PauseAllPlayers(true);
            yield return StartCoroutine(HomeReversal(home));
            GameController.PauseAllPlayers(false);
            ElderRun.Victory();
            foreach(var p in party)if(p!=null && !p.IsDead)p.health.CurrentHealthValue=1;
            RunData.EndRun();GameController.LoadLevel("PlayerRoom");
        }
    }

    // Loose health pickups must not chase the player through the final scripted knockback.
    [HarmonyLib.HarmonyPatch(typeof(HealthPowerup),"OnTriggerEnter2D")]
    internal static class NoInterludePickup {
        private static bool Prefix()=>!ClockElderTrial.Rewinding;
    }
}
