using HarmonyLib;
using UnityEngine;

namespace ChaosFlame
{
    internal sealed class ClockElderChoice : MonoBehaviour
    {
        private const string IntroId="ChaosFlame.ClockElder.Duel";
        internal bool choseDuel;
        internal static string Text(string zh,string en) => TextManager.currentLanguage==ChaosLang.Chinese?zh:en;

        internal static void Prepare(LoopNpc npc)
        {
            if(!npc.isActiveAndEnabled || !DialogManager.dialogDict.TryGetValue(npc.myDialogID,out var entry) || entry.messages.Length<6)return;
            var choice=entry.messages[2];
            choice.message=Text("我可以送你回到过去。还是说，你想亲手打破这个循环？","I can turn back time for you. Or would you rather break the cycle?");
            choice.confirmText=Text("回到过去（25宝石）","Turn back (25 gems)");
            choice.cancelText=Text("我想打破循环","Break the cycle");
            var greeting=new DialogMessage(entry.messages[0]);
            // Scope the new display name to this encounter; leave Looper's vanilla conversation intact.
            if(greeting.LeftSpeaker!=null){
                var local=(DialogSpeakerInfo)AccessTools.Method(typeof(object),"MemberwiseClone").Invoke(greeting.LeftSpeaker,null);
                local.displayName=Text("时间老人","Father Time");local.speakerID=IntroId;
                DialogManager.speakerDict[IntroId]=local;
                greeting.leftSpeakerID=IntroId;AccessTools.Field(typeof(DialogMessage),"leftSpeakerInitialized").SetValue(greeting,false);
            }
            greeting.message=Text("贪婪的试炼者，你永远走不出这个循环。时间是永恒，命运是既定的。","Greedy challenger, you will never escape this cycle. Time is eternal. Fate is sealed.");
            var dialog=new DialogEntry(-1){ID=IntroId,messages=new[]{greeting}};
            dialog.Initialize();dialog.Reset();DialogManager.dialogDict[IntroId]=dialog;
            Transition(".Threshold",greeting,
                Text("上一次，我送你回了家。可你还带着那枚勋章。","Last time, I sent you home. Yet you kept the medal."),
                Text("六道封印，七颗还在跳动的心。等虚影散去，趁钟针走动时击晕封印。","Six seals. Seven hearts still beating. When each echo fades, strike the seal as its hands start moving."));
            string[] names={"阿特拉斯","芙蕾雅","泽尔","雷霆双子","山风","苏拉"};
            string[] en={"Atlas","Freya","Zeal","Thunder Twins","Shuu","Sura"};
            string[][] words={
                new[]{Text("每次钟声一响，这道裂缝就会合上。哈！这回它还在。",
                    "Every time the bell rang, this crack sealed itself. Ha! Still there.")},
                new[]{Text("冰里还留着天裂开时的倒影。看见了吗？那只眼睛，正望着我们。",
                    "The ice caught the sky the instant it split. Look closely. That eye is watching us.")},
                new[]{Text("上回我忙着把人送出广场，没空招呼它。这回，给我留个位置。",
                    "Last time I was too busy getting everyone out of the plaza to give it a proper welcome. Save me a spot.")},
                new[]{Text("那天，闪电已经划过了天空……", "That day, our lightning lit up the sky…"),
                      Text("可雷声还没来得及响。走吧，咱俩去补上！",
                    "But the thunder never came. Come on! We owe it one hell of a rumble.")},
                new[]{Text("嘘……风从裂缝里钻进来了。外头的钟敲了一半，还没敲完。",
                    "Hush… A breeze, through the crack. Outside, the bell is still in the middle of a single toll.")},
                new[]{Text("历代试炼者走到这里，挡在他们面前的，都是我。",
                    "For generations, I have stood in the way of every wizard who came this far."),
                      Text("今日，传说法师，尽管向前。\n我与整个议会，站在你身后。",
                    "Go forth, Wizard of Legend.\nToday I stand behind you. And with me, the entire Council.")}};
            for(int i=0;i<words.Length;i++){
                string id=IntroId+".Free"+i;
                var portrait=new[]{"EarthBoss","IceBoss","FireBoss","LightningBossA","AirBoss","FinalBoss"}[i];
                DialogSpeakerInfo original;
                if(!DialogManager.speakerDict.TryGetValue(portrait,out original) || original==null)original=greeting.LeftSpeaker;
                var voice=(DialogSpeakerInfo)AccessTools.Method(typeof(object),"MemberwiseClone").Invoke(original,null);
                voice.displayName=original!=greeting.LeftSpeaker && !string.IsNullOrEmpty(original.displayName)?original.displayName:Text(names[i],en[i]);voice.speakerID=id;DialogManager.speakerDict[id]=voice;
                var messages=System.Array.ConvertAll(words[i],word=>{
                    var line=new DialogMessage(greeting){leftSpeakerID=id,message=word};
                    AccessTools.Field(typeof(DialogMessage),"leftSpeakerInitialized").SetValue(line,false);
                    return line;
                });
                var freed=new DialogEntry(-1){ID=id,messages=messages};
                freed.Initialize();freed.Reset();DialogManager.dialogDict[id]=freed;
            }
            Transition(".DuelLast",greeting,
                Text("苏拉，我等你说这句话，等了多少个轮回……",
                     "Sura… How many cycles have I waited to hear you say that?"),
                Text("还剩我这最后一道封印。看准秒针的断处，穿过去！",
                     "One seal remains. Mine. Watch for the gaps in the second hand. Slip through!"));
            Transition(".Truth",greeting,
                Text("那只眼睛睁开时，我把最后一秒留了下来。","When that eye opened, I held on to the last second."),
                Text("我在这一秒里重来过无数次。只有这一次，你把他们全带回来了。",
                     "I’ve lived that second more times than I can count. Only this time did you bring them all back."),
                Text("听，钟响了。传说法师，下一秒，交给你们了。",
                     "Hear the bell, Wizards of Legend? The next second is yours."));
            Transition(".Twins",greeting,
                Text("你敲碎了我的沙漏。可你听，钟还在走。","You shattered my hourglasses. But listen. The clock still ticks."),
                Text("回头看看。一个是昨日的你，另一个……已经见过你的结局。","Look behind you. One shadow is your past. The other… has already seen your end."));
            Transition(".Rewind",greeting,
                Text("命运注定的事，又为何抗拒呢？","Why resist what fate has already decreed?"));
            Transition(".Last",greeting,
                Text("篡改时间，过着偷来的未来","To rewrite time and live out a stolen future…"),
                Text("不会是你想要的！！！","Is that truly what you want?!"));
            var last=new DialogMessage(greeting){message=Text("你永远无法逃离你的命运。","You can never escape your fate.")};
            var ending=new DialogEntry(-1){ID=IntroId+".End",messages=new[]{last}};
            ending.Initialize();ending.Reset();DialogManager.dialogDict[ending.ID]=ending;
            var farewell=new DialogEntry(-1){ID=IntroId+".Home",messages=new[]{
                new DialogMessage(greeting){message=Text("够了，你永远逃不出循环。","Enough. You will never escape the cycle.")},
                new DialogMessage(greeting){message=Text("这些议员的死亡是无法挽回的。过去已成过去。","The council members cannot be brought back. What is past is past.")}
            }};
            farewell.Initialize();farewell.Reset();DialogManager.dialogDict[farewell.ID]=farewell;
            if(npc.GetComponent<ClockElderChoice>()==null)npc.gameObject.AddComponent<ClockElderChoice>();
        }

        private static void Transition(string suffix,DialogMessage speaker,params string[] text){
            var dialog=new DialogEntry(-1){ID=IntroId+suffix,messages=System.Array.ConvertAll(text,
                line=>new DialogMessage(speaker){message=line})};
            dialog.Initialize();dialog.Reset();DialogManager.dialogDict[dialog.ID]=dialog;
        }
        internal static bool Between(int phase){
            var id=IntroId+(phase==1?".Twins":phase==2?".Rewind":".Last");
            return !DialogManager.dialogDict.ContainsKey(id) || GameUI.dialogManager.HandleDialog(id,true,false,.25f);
        }
        internal static bool Beyond(string suffix){
            string id=IntroId+"."+suffix;
            return !DialogManager.dialogDict.ContainsKey(id) || GameUI.dialogManager.HandleDialog(id,true,false,.25f);
        }
        internal static bool Homecoming()=>GameUI.dialogManager.HandleDialog(IntroId+".Home",true,false,.25f);
        internal static bool Farewell()=>GameUI.dialogManager.HandleDialog(IntroId+".End",true,false,.25f);
        internal static bool AdvanceGreeting()=>GameUI.dialogManager.HandleDialog(IntroId,true,true,.25f);
    }

    [HarmonyPatch(typeof(LoopNpc),"Start")]
    internal static class ClockElderGreeting
    {
        private static void Postfix(LoopNpc __instance)=>ClockElderChoice.Prepare(__instance);
    }

    [HarmonyPatch(typeof(Npc),"Update")]
    internal static class ClockElderDecision
    {
        private static void Prefix(Npc __instance,Player ___player,ref bool __state)
        {
            if(!(__instance is LoopNpc) || ___player==null || ___player.inputDevice==null ||
                !GameUI.dialogManager.IsActive || DialogManager.currentDialogID!=__instance.myDialogID)return;
            __state=__instance.CurrentDialogIndex==3 && ___player.inputDevice.GetButtonUp("Cancel");
        }
        private static void Postfix(Npc __instance,bool __state,bool ___playerLeavingDialog)
        {
            if(!__state || !___playerLeavingDialog)return;
            var choice=__instance.GetComponent<ClockElderChoice>();
            if(choice!=null)choice.choseDuel=true;
        }
    }

    [HarmonyPatch(typeof(LoopNpc),"Exiting")]
    internal static class ClockElderDeparture
    {
        private static void Postfix(LoopNpc __instance)
        {
            var choice=__instance.GetComponent<ClockElderChoice>();
            if(choice==null || !choice.choseDuel)return;
            choice.choseDuel=false;
            ClockElderTrial.Begin(__instance);
        }
    }
}
