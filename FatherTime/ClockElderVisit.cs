#if ELDER_TEST
using System.Collections;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChaosFlame
{
    internal sealed class ClockElderVisit : MonoBehaviour
    {
        internal static bool Visiting,Practice,SkipToHorizon;
        private void OnEnable(){SceneManager.activeSceneChanged+=ChangeScene;}
        private void OnDisable(){SceneManager.activeSceneChanged-=ChangeScene;Practice=SkipToHorizon=ClockElderTrial.SkipToLast=false;}
        private static void ChangeScene(Scene _,Scene scene){if(scene.name!="FinalBossLevel"){Practice=false;ClockElderTrial.SkipToLast=SkipToHorizon=false;}}
        private bool busy,near;
        private Transform gate,glass;
        private Vector2 ground;
        private static readonly Vector2[] offsets={new Vector2(1.85f,-2.4f),new Vector2(-2.2f,-2.2f),new Vector2(2.1f,1.6f),new Vector2(-2.1f,1.6f)};
        private void MakeGate(Player p){
            Vector2 origin=p.transform.position;
            ground=origin+offsets[0];
            foreach(var offset in offsets)if(ChaosPlazaElders.IsWalkableFloor(origin+offset)){
                ground=origin+offset;break;
            }
            gate=new GameObject("Elder practice portal").transform;
            gate.position=ground;
            var foot=ClockElderArt.Place(gate,"Dial",ClockElderArt.Dial,ground,2.3f,true,16);
            foot.transform.localScale=new Vector3(2.3f,.82f,1);
            var portal=ClockElderArt.Place(gate,"Passage",ClockElderArt.Gate,ground+Vector2.up*.95f,2.35f,false,2);
            portal.color=new Color(1,.97f,1,.96f);
            glass=ClockElderArt.Place(gate,"Glass",ClockElderArt.Glass,ground+Vector2.up,.92f,false,3).transform;
        }
        private void Update(){
            near=false;
            if(busy || LoadingScreen.loading || SceneManager.GetActiveScene().name!="PlayerRoom")return;
            var players=GameController.activePlayers;
            if(players==null || players.Length==0 || players[0]==null || players[0].assignedSkills==null)return;
            if(gate==null)MakeGate(players[0]);
            float t=Time.time;
            glass.localPosition=new Vector3(0,1+.06f*Mathf.Sin(t*3),0);
            glass.localRotation=Quaternion.Euler(0,0,180*Mathf.SmoothStep(0,1,Mathf.Repeat(t,3)-2));
            if(Input.GetKeyDown(KeyCode.F7)){Travel();return;}
            foreach(var p in players){
                if(p==null || p.IsDead || ((Vector2)p.transform.position-ground).sqrMagnitude>1.4f)continue;
                near=true;
                if(Input.GetKeyDown(KeyCode.E) || (p.inputDevice!=null && p.inputDevice.GetButtonDown("Interact"))){
                    Travel(true);return;
                }
            }
        }
        private void OnGUI(){
            if(!near || busy || gate==null)return;
            if(GUI.Button(new Rect(Screen.width*.5f-122,Screen.height*.73f,244,34),"[E]  进入时间老人战场"))Travel(true);
        }
        internal bool Travel(bool direct=false,bool fourth=false,bool horizon=false){
            if(busy || SceneManager.GetActiveScene().name!="PlayerRoom" ||
                LoadingScreen.loading || GameController.activePlayers==null || GameController.activePlayers.Length==0 ||
                GameUI.dialogManager==null || GameUI.dialogManager.IsActive)return false;
            ClockElderTrial.SkipToLast=fourth;SkipToHorizon=horizon && !fourth;
            StartCoroutine(Visit(direct));
            return true;
        }
        private IEnumerator Visit(bool direct){
            busy=Visiting=true;
            DialogManager.currentDialogID=string.Empty;
            try{
                RunData.InitRun();
                GameController.LoadLevel("FinalBossLevel");
                for(float t=0;t<35;t+=Time.unscaledDeltaTime){
                    yield return null;
                    if(SceneManager.GetActiveScene().name!="FinalBossLevel" || LoadingScreen.loading)continue;
                    var npc=FindObjectOfType<LoopNpc>();if(npc==null)continue;
                    Practice=true;
                    if(direct){
                        yield return null; // Allow the hallway NPC and arena to run Start first.
                        if(npc==null)continue;
                        if(npc.GetComponent<ClockElderChoice>()==null)ClockElderChoice.Prepare(npc);
                        if(npc.GetComponent<ClockElderChoice>()!=null && ClockElderTrial.Begin(npc))break;
                        ClockElderTrial.SkipToLast=SkipToHorizon=false;
                        ChaosFlamePlugin.Log.LogWarning("Arena unavailable. Using the elder dialogue shortcut.");
                    }
                    int i=0;
                    foreach(var p in GameController.activePlayers)if(p!=null && !p.IsDead){
                        var point=(Vector2)npc.transform.position+new Vector2(i++*.85f,-1.1f);
                        if(!p.TeleportToArea(point,false,false,false)){
                            p.transform.position=point;
                            if(p.rigidbody2D!=null)p.rigidbody2D.position=point;
                        }
                    }
                    break;
                }
            }finally{busy=Visiting=false;}
        }
    }

    // Only the hallway NPC's eligibility query is relaxed for the home practice shortcut.
    [HarmonyPatch(typeof(LoopNpc),"Start")]
    internal static class ClockPreviewNpcStart
    {
        internal static bool checking;
        private static void Prefix(){checking=ClockElderVisit.Visiting;}
        private static void Finalizer(){checking=false;}
    }
    [HarmonyPatch(typeof(GameDataManager),"get_GameCleared")]
    internal static class ClockPreviewAvailability
    {
        private static void Postfix(ref bool __result){if(ClockPreviewNpcStart.checking)__result=true;}
    }
}

#else
namespace ChaosFlame { internal static class ClockElderVisit {internal static bool Practice=>false;} }
#endif
