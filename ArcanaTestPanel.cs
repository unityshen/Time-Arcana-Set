#if ELDER_TEST
using UnityEngine;
using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine.SceneManagement;

namespace ChaosFlame
{
    internal sealed class ArcanaTestPanel : MonoBehaviour
    {
        private int tab,slot,index;
        private string query="";
        private string[] spells,items;
        private Player current;
        private static readonly string[] Tabs={"快捷","奥术","遗物","跳关"};
        private static readonly string[] Slots={"自动","标准","特殊","备用一","备用二"};
        private static readonly string[] Regions={"Fire","Ice","Air","Earth","Lightning"};
        private static readonly string[] Titles={"火","冰","风","地","雷"};
        private static readonly string[] StageLabels={"第一层","第二层","议员"};
        private int tier;
        private void LoadList(Player p){
            if(current==p && spells!=null && items!=null)return;
            current=p;
            var catalog=HarmonyLib.AccessTools.Field(typeof(LootManager),"completeSkillList")?.GetValue(null) as List<string>;
            var book=catalog!=null && catalog.Count>0?new HashSet<string>(catalog):new HashSet<string>(p.skillsDict.Keys);
            book.UnionWith(ChaosFlamePlugin.SkillIds);
            spells=p.skillsDict.Where(x=>book.Contains(x.Key) && x.Value!=null && !string.IsNullOrEmpty(x.Key) && x.Value.skillID==x.Key)
                .Select(x=>x.Key).OrderBy(x=>ChaosFlamePlugin.IndexOf(x)<0?1:0).ThenBy(x=>x).ToArray();
            items=LootManager.completeItemDict.Where(x=>x.Value!=null && !string.IsNullOrEmpty(x.Key))
                .Select(x=>x.Key).OrderBy(x=>x.StartsWith("Time")?0:1).ThenBy(x=>x).ToArray();
        }
        private void Equip(Player p,string id){
            if(!p.skillsDict.TryGetValue(id,out var skill) || skill==null){status="奥术未加载";return;}
            bool sig=SignatureCards.Only(id);
            int dest=skill.isBasic?0:skill.isDash?1:sig?3:slot==0?(id==ChaosFlamePlugin.BloodId || id==TimeIds.FourD?3:2):slot+1;
            if(dest>=p.assignedSkills.Length || (dest==3 && !skill.hasSignatureVariant)){
                status="该奥术不能装入此槽";return;
            }
            int from=Array.FindIndex(p.assignedSkills,v=>v?.skillID==id);
            var old=p.assignedSkills[dest];
            if(from>=0 && from!=dest && ((from<4 && old==null) || (from==3 && !old.hasSignatureVariant) ||
                (from!=3 && old!=null && SignatureCards.Only(old.skillID)))){
                status="请先更换原槽位的奥术";return;
            }
            if(old!=null && old!=skill){old.isSignature=false;old.skillSlot=-1;}
            if(from>=0 && from!=dest)p.AssignSkillSlot(from,old?.skillID??"",true,from==3);
            p.AssignSkillSlot(dest,id,true,dest==3);
            skill.SetEmpowered(enhanced,EmpowerStatMods.DefaultEmpowerMod);
            status="已装备 "+TextManager.GetSkillName(id)+"  ·  槽 "+(dest+1);
        }
        private void Relic(Player p,string id){
            if(p.inventory.ContainsItem(id) && id!=TimeRelics.Bead){
                status=p.inventory.RemoveItem(id,true,false)?"已移除 "+TextManager.GetItemName(id):"无法移除";return;
            }
            if(p.inventory.IsFull && !p.inventory.ContainsItem(id)){status="背包已满，点击已持有的遗物腾出空位";return;}
            status=p.inventory.AddItem(id,true,false)?"已领取 "+TextManager.GetItemName(id):"无法添加";
        }
        private void Catalog(Player p){
            LoadList(p);
            GUILayout.BeginHorizontal();GUILayout.Label("搜索",GUILayout.Width(40));query=GUILayout.TextField(query,60);
            if(GUILayout.Button("清空",GUILayout.Width(48)))query="";
            GUILayout.EndHorizontal();
            if(tab==1){
                enhanced=GUILayout.Toggle(enhanced,"强化版  ·  基础和冲刺自动选槽");
                slot=GUILayout.Toolbar(slot,Slots);
            }else GUILayout.Label("点击领取，已持有则移除。星环可叠加。");
            scroll=GUILayout.BeginScrollView(scroll);
            foreach(var id in tab==1?spells:items){
                string label=(tab==1?TextManager.GetSkillName(id):TextManager.GetItemName(id))??id;
                if(query.Length>0 && label.IndexOf(query,StringComparison.OrdinalIgnoreCase)<0 && id.IndexOf(query,StringComparison.OrdinalIgnoreCase)<0)continue;
                bool held=tab==1?p.HasSkill(id):p.inventory.ContainsItem(id);
                if(GUILayout.Button((held?"◆  ":"")+label,GUILayout.Height(26))){
                    try{if(tab==1)Equip(p,id);else Relic(p,id);}
                    catch(Exception ex){status="操作失败 "+id;ChaosFlamePlugin.Log.LogWarning(status+" "+ex.Message);}
                }
            }
            GUILayout.EndScrollView();
        }
        private void Jump(string region,int level){
            if(LoadingScreen.loading || FindObjectOfType<ClockElderTrial>()!=null || GameUI.dialogManager==null || GameUI.dialogManager.IsActive ||
                ClockElderTrial.Rewinding || ElderRun.Withheld || ElderRun.RolledBack || ElderRun.Practicing){
                status="请先结束对话或时间老人战斗";return;
            }
            string scene=SceneManager.GetActiveScene().name;
            if(scene=="PlayerRoom" || scene=="Hub")RunData.InitRun();
            if(region=="FinalBossLevel"){
                GameController.tierCount=3;GameController.stageCount=0;
            }else{
                GameController.NextLevelName=region;
                GameController.tierCount=tier;
                GameController.stageCount=level==2?GameController.stagesPerTier+1:level;
                GameController.lastTierName=region;
            }
            open=false;
            GameController.LoadLevel(level==2?GameController.bossLevelNameDict[region]:region);
        }
        private void Routes(){
            GUILayout.Label("跳至指定关卡，保留当前装备");
            tier=GUILayout.Toolbar(tier,new[]{"第一章","第二章","第三章"});
            index=GUILayout.Toolbar(index,Titles);
            for(int i=0;i<StageLabels.Length;i++)
                if(GUILayout.Button(Titles[index]+"  ·  "+StageLabels[i],GUILayout.Height(34)))Jump(Regions[index],i);
            if(GUILayout.Button("苏拉门前",GUILayout.Height(34)))Jump("FinalBossLevel",0);
        }
        internal static bool Invincible;
        private bool open, enhanced;
        private Vector2 scroll;
        private string status = "";

        // Unity 5 sometimes reports an invalid animation with no managed call site.
        // Keep a small, local, per-session sample, including the actions in progress.
        private int animationSamples;
        private float sampleAfter;
        private bool sampling;
        private void OnEnable(){Application.logMessageReceived+=TraceAnimation;}
        private void OnDisable(){Application.logMessageReceived-=TraceAnimation;OneShot=false;Invincible=false;}
        private void TraceAnimation(string message,string stack,LogType type){
            if(type!=LogType.Warning || sampling || animationSamples>=5 || string.IsNullOrEmpty(message) ||
                (!message.StartsWith("Animator.GotoState",StringComparison.Ordinal) &&
                 !message.StartsWith("Invalid Layer Index",StringComparison.Ordinal)) ||
                Time.realtimeSinceStartup<sampleAfter)return;
            sampling=true;
            try{
                sampleAfter=Time.realtimeSinceStartup+2;
                var report=new System.Text.StringBuilder();
                report.AppendLine(SceneManager.GetActiveScene().name+" t="+Time.realtimeSinceStartup+" "+message);
                foreach(var p in FindObjectsOfType<Player>().Take(12)){
                    if(p==null || p.fsm==null)continue;
                    report.Append(p.skillCategory).Append(" ").Append(p.fsm.currentStateName);
                    if(p.assignedSkills!=null)foreach(var skill in p.assignedSkills)
                        if(skill!=null)report.Append(" ").Append(skill.skillID);
                    report.AppendLine();
                }
                report.AppendLine(string.IsNullOrEmpty(stack)?new System.Diagnostics.StackTrace(1,false).ToString():stack);
                string file=System.IO.Path.Combine(BepInEx.Paths.ConfigPath,"TimeArcana-Animation.log");
                if(animationSamples++==0)System.IO.File.WriteAllText(file,report.ToString());
                else System.IO.File.AppendAllText(file,report.ToString());
            }catch(Exception){animationSamples=5;} // Diagnostics must never interrupt a cast.
            finally{sampling=false;}
        }

        internal static bool OneShot;
        private string command="";
        private float notice;
        private void Notify(string text){status=text;notice=Time.realtimeSinceStartup+3;}
        internal void ExecuteCommand(string text){
            switch((text??"").Trim().ToLowerInvariant()){
                case "/blackhole":
                    var home=GetComponent<ClockElderVisit>();
                    if(home!=null && home.Travel(true,false,true)){
                        open=false;Notify("前往第三阶段 · 黑洞");
                    }else Notify("请先回到小屋并结束对话");
                    break;
                case "/phase4":
                    var visit=GetComponent<ClockElderVisit>();
                    if(ClockElderTrial.TestAdvance() || (visit!=null && visit.Travel(true,true))){
                        open=false;Notify("正在进入第四阶段");
                    }else Notify("请在小屋或前三阶段战斗中使用，先结束对话、时停或转场");
                    break;
                case "/oneshot":
                case "/oneshot on":
                case "/oneshot off":
                    var arg=text.Trim().ToLowerInvariant();
                    OneShot=arg=="/oneshot"?!OneShot:arg.EndsWith(" on");
                    Notify(OneShot?"一击秒杀已开启 · 仅限玩家有效命中":"一击秒杀已关闭");
                    break;
                default:Notify("指令 /blackhole、/phase4 或 /oneshot [on|off]");break;
            }
        }
        private void Update(){
            if(LoadingScreen.loading){open=false;current=null;return;}
            if(Input.GetKeyDown(KeyCode.F8))open=!open;
            if(Input.GetKeyDown(KeyCode.F6))ExecuteCommand("/blackhole");
            else if(Input.GetKeyDown(KeyCode.F9))ExecuteCommand("/phase4");
            else if(Input.GetKeyDown(KeyCode.F10))ExecuteCommand("/oneshot");
        }

        private void OnGUI()
        {
            int left = Mathf.Max(0, Screen.width - 352);
            if(GUI.Button(new Rect(left,6,344,28),open?"F8   收起测试面板":"2.0.0   |   F8   奥术测试"))open=!open;
            if (!open){
                if(Time.realtimeSinceStartup<notice)GUI.Box(new Rect(left,36,344,44),status);
                else if(OneShot)GUI.Box(new Rect(left,36,344,24),"F10  一击秒杀已开启");
                return;
            }
            GUILayout.BeginArea(new Rect(left, 38, 344, Mathf.Min(565, Screen.height-38)), GUI.skin.box);
            var players = GameController.activePlayers;
            var player = players != null && players.Length > 0 ? players[0] : null;
            int next=GUILayout.Toolbar(tab,Tabs);
            if(next!=tab){tab=next;scroll=Vector2.zero;query="";status="";}
            GUILayout.Label(status);
            if (player == null || player.inventory==null || player.assignedSkills==null || player.skillsDict==null || LoadingScreen.loading)
                GUILayout.Label("进入小屋后可装备测试奥术");
            else if(tab==1 || tab==2)Catalog(player);
            else if(tab==3)Routes();
            else
            {
                scroll=GUILayout.BeginScrollView(scroll);
                GUILayout.BeginHorizontal();
                GUI.SetNextControlName("TrialCommand");
                command=GUILayout.TextField(command,32,GUILayout.Width(220));
                bool run=GUILayout.Button("运行");
                if(Event.current.type==EventType.KeyDown && Event.current.keyCode==KeyCode.Return &&
                   GUI.GetNameOfFocusedControl()=="TrialCommand"){run=true;Event.current.Use();}
                GUILayout.EndHorizontal();
                if(run){ExecuteCommand(command);command="";}
                if(GUILayout.Button("三阶段黑洞 · F6"))ExecuteCommand("/blackhole");
                if(GUILayout.Button("直达第四阶段 · F9"))ExecuteCommand("/phase4");
                if(GUILayout.Toggle(OneShot,"一击秒杀 · F10")!=OneShot)ExecuteCommand("/oneshot");
                Invincible=GUILayout.Toggle(Invincible,"无敌（测试）");
                var visit=GetComponent<ClockElderVisit>();
                if(visit!=null){
                    if(GUILayout.Button("直达时间老人战场")){
                        if(visit.Travel(true))open=false;else status="请在小屋关闭对话后使用";
                    }
                    if(GUILayout.Button("前往老人对话 · F7")){
                        if(visit.Travel())open=false;else status="请在小屋关闭对话后使用";
                    }
                }
                if(GUILayout.Button("恢复生命"))player.health.CurrentHealthValue=(int)player.health.healthStat.ModifiedValue;
                if(GUILayout.Button("试穿时间法袍") && player.EquipOutfit(TimeWardrobe.Id))status="已穿上时间法袍";

                
                if(GUILayout.Button("升级元素领主袍")){
                    if(player.outfitID==SpiritCourt.Id || player.EquipOutfit(SpiritCourt.Id))SpiritCourt.Upgrade(player);
                }
                if(GUILayout.Button("领取时间勋章"))Grant(player,new[]{TimeMedal.Id});
                if(GUILayout.Button("试穿织影法袍") && player.EquipOutfit(TimeWardrobe.EchoRobe))status="已穿上织影法袍";
                if (GUILayout.Button("充满特殊能量"))
                {
                    var sig = player.GetSignatureSkill();
                    float rate = sig is D4CState ? TimeSpaceConfig.D4COverdriveChargeMultiplier :
                        sig is ChaosBloodState ? 0.5f : 1f;
                    player.OverdriveProgress += (100f - player.OverdriveProgress) / rate;
                    status = "特殊能量 " + Mathf.RoundToInt(player.OverdriveProgress) + "%";
                }
                if(GUILayout.Button("领取时间遗物（按背包空位）")){
                    foreach(var id in TimeRewards.Order)if(TimeRewards.IsRelic(id) && !player.inventory.IsFull && !player.inventory.ContainsItem(id))player.inventory.AddItem(id,true,true);
                    status=player.inventory.IsFull?"背包已满":"已领取时间遗物";
                }
                if(GUILayout.Button("领取星系遗物"))Grant(player,new[]{TimeRelics.Hilt,TimeRelics.Veil,TimeRelics.Lens});
                if(GUILayout.Button("领取裂隙遗物"))Grant(player,new[]{TimeRelics.Spool,TimeRelics.Ember,TimeRelics.Knot});
                GUILayout.EndScrollView();
            }
            GUILayout.EndArea();
        }
        private void Grant(Player player,string[] ids)
        {
            int owned=0;
            foreach(var id in ids){
                if(!player.inventory.ContainsItem(id))player.inventory.AddItem(id,true,true);
                if(player.inventory.ContainsItem(id))owned++;
            }
            status="背包已持有 "+owned+" / "+ids.Length;
        }
    }
}

#else
namespace ChaosFlame { internal static class ArcanaTestPanel {internal static bool Invincible=>false;} }
#endif
