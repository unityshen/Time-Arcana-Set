using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChaosFlame
{
    // Exists only for a completed fourth act. Never opens the gate on a vanilla museum visit.
    internal sealed class LastMuseum:MonoBehaviour
    {
        private static LastMuseum visit;
        private readonly Dictionary<int,ElderLoadout> kits=new Dictionary<int,ElderLoadout>();
        private readonly Dictionary<int,Player> dressed=new Dictionary<int,Player>();
        private bool film;
        private void OnDestroy(){if(ReferenceEquals(visit,this))visit=null;}
        [HarmonyLib.HarmonyPatch(typeof(Epilogue),"LoadPlayerMuseumSpells")]
        internal static class KeepFinalSpells {
            private static bool Prefix(){
                if(visit==null || Scene!="Epilogue" || GameController.activePlayers==null)return true;
                foreach(var p in GameController.activePlayers)if(p!=null && !visit.kits.ContainsKey(p.playerID))return true;
                visit.DressParty();
                return false;
            }
        }
        private void DressParty(){
            if(GameController.activePlayers==null)return;
            foreach(var p in GameController.activePlayers){
                if(p==null || p.skillsDict==null || p.skillsDict.Count==0 || p.assignedSkills==null ||
                   !kits.TryGetValue(p.playerID,out var kit) || (dressed.TryGetValue(p.playerID,out var prior) && prior==p))continue;
                kit.DressForMuseum(p);
                dressed[p.playerID]=p;
            }
        }
        private float fade,age;
        private ChaosInputDevice device;
        private GUIStyle caption;
        internal static void Arrive(){
            var g=new GameObject("Outside the loop");DontDestroyOnLoad(g);
            var e=g.AddComponent<LastMuseum>();
            visit=e;
            if(GameController.activePlayers!=null)foreach(var actor in GameController.activePlayers)
                if(actor!=null && actor.inventory!=null && actor.assignedSkills!=null)e.kits[actor.playerID]=new ElderLoadout(actor);
            var p=Lead();
            if(p!=null)e.device=p.inputDevice;
        }
        private static Player Lead(){
            var a=GameController.activePlayers;
            return a==null?null:System.Array.Find(a,p=>p!=null);
        }
        private static string Scene=>SceneManager.GetActiveScene().name;
        private IEnumerator WaitRoom(string target){
            float until=Time.realtimeSinceStartup+45;
            while((Scene!=target || LoadingScreen.loading) && Time.realtimeSinceStartup<until)yield return null;
            if(Scene!=target)yield break;
            yield return new WaitForSecondsRealtime(.8f);
            // The epilogue normally spawns the party through the input manager. Some modded
            // starts leave that list empty after the loading screen. Reuse the same device.
            if(Lead()==null && device!=null && FindObjectOfType<Player>()==null){
                var local=Player.Spawn(device);
                if(local!=null){local.AssignPlayerID(0);GameController.activePlayers=new[]{local};}
            }
        }
        private IEnumerator Start(){
            yield return StartCoroutine(WaitRoom("Epilogue"));
            if(Scene!="Epilogue"){Destroy(gameObject);yield break;}
            DressParty();
            var home=GameObject.Find("ExitPortal");
            Vector2 portal=home!=null?(Vector2)home.transform.position:new Vector2(127,-23);
            Vector2 threshold=portal+Vector2.up*2.16f;
            // Keep the ropes and both flanking NPCs in place. The gap is centered on the statue.
            var gate=ElderArt.Part(null,"The final door",RiftDoor.Frame(false,0),threshold+Vector2.up*.70f,1.86f,22);
            var rune=ElderArt.Part(null,"Exit sigil",ClockElderArt.Ring,threshold,1.58f,3,true);
            rune.transform.localScale=new Vector3(1.58f,.42f,1);rune.color=new Color(.78f,.58f,.91f);
            while(Scene=="Epilogue"){
                DressParty();
                if(gate!=null){
                    gate.sprite=RiftDoor.Frame(false,Mathf.FloorToInt(Time.time*11)%12);
                    gate.transform.localScale=new Vector3(2.15f,1.72f,1);
                }
                if(!LoadingScreen.loading && (GameUI.dialogManager==null || !GameUI.dialogManager.IsActive) &&
                    GameController.activePlayers!=null && System.Array.Exists(GameController.activePlayers,p=>{
                        if(p==null || p.IsDead)return false;
                        var delta=(Vector2)p.transform.position-threshold;
                        return Mathf.Abs(delta.x)<.65f && Mathf.Abs(delta.y)<.56f;
                    }))break;
                yield return null;
            }
            if(Scene!="Epilogue"){Destroy(gameObject);yield break;}
            SoundManager.PlayAudio("Teleport");
            var player=Lead();
            if(player!=null){
                GameController.PauseAllPlayers(true);
                var terrace=gameObject.AddComponent<TerraceFilm>();
                try{
                    terrace.Build(player);film=true;
                    while(Scene=="Epilogue" && age<16.41f){
                        age+=Mathf.Min(.06f,Time.unscaledDeltaTime);
                        terrace.Draw(age);
                        fade=Mathf.Max(1-Mathf.Clamp01(age*1.65f),Mathf.Clamp01((age-12.15f)*6));
                        yield return null;
                    }
                }finally{
                    film=false;
                    GameController.PauseAllPlayers(false);
                    if(Scene=="Epilogue")GameController.LoadLevel("PlayerRoom");
                    Destroy(gameObject);
                }
            }else Destroy(gameObject);
        }
        private void OnGUI(){
            if(!film || fade<=0)return;
            int z=GUI.depth;Color saved=GUI.color;GUI.depth=-500;
            GUI.color=new Color(0,0,0,fade);GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
            if(age>12.76f){
                if(caption==null)caption=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter};
                caption.fontSize=Mathf.Max(16,Screen.height/26);
                caption.normal.textColor=new Color(.93f,.86f,.98f);
                GUI.color=new Color(1,1,1,Mathf.Clamp01((age-12.76f)*2));
                GUI.Label(new Rect(0,0,Screen.width,Screen.height),ClockElderChoice.Text("无数次循环，只为这一次相遇而战","Countless cycles, so we could stand together just this once."),caption);
            }
            GUI.color=saved;GUI.depth=z;
        }
    }
}
