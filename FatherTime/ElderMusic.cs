using System.Collections;
using UnityEngine;

namespace ChaosFlame {
    internal sealed partial class ClockElderTrial {
        private const string DuelTrack="FinalBoss";
        private bool musicRequested,musicStarted;
        private static void PlayOriginal(string name){
            // PlayBGM resolves the arrangement synchronously. Restore the user's choice before yielding.
            var preferred=SoundManager.bgmTrack;
            try{
                SoundManager.bgmTrack=BGMTrackType.Original;
                SoundManager.PlayBGM(name);
            }finally{SoundManager.bgmTrack=preferred;}
        }
        private void PreloadMusic(){
            if(SoundManager.bgmTrack==BGMTrackType.None)return;
            try{
                // Match the FinalBossRoomEventHandler preload.
                ChaosBundle.LoadBGM(DuelTrack);
                musicRequested=true;
            }catch(System.Exception ex){
                ChaosFlamePlugin.Log.LogWarning("Elder music preload: "+ex.GetBaseException().Message);
            }
        }
        private IEnumerator StartDuelMusic(){
            float until=Time.realtimeSinceStartup+8f;
            while(musicRequested && (ChaosBundle.bgmLoadInProgress || SoundManager.BGMTransitionInProgress)
                  && Time.realtimeSinceStartup<until)yield return null;
            if(!musicRequested || musicStarted || ChaosBundle.lastBGM!=DuelTrack)yield break;
            if(ChaosBundle.bgmLoadInProgress){
                ChaosFlamePlugin.Log.LogWarning("Elder music load timed out. Continuing the encounter.");
                yield break;
            }
            if(SoundManager.bgmTrack==BGMTrackType.None)yield break;
            try{
                PlayOriginal(DuelTrack);
                musicStarted=true;
            }catch(System.Exception ex){
                ChaosFlamePlugin.Log.LogWarning("Elder battle track: "+ex.GetBaseException().Message);
            }
        }
        private void EndDuelMusic(){
            musicRequested=false;
            if(!musicStarted)return;
            musicStarted=false;
            if(ChaosBundle.lastBGM!=DuelTrack)return;
            try{PlayOriginal(string.Empty);}
            catch(System.Exception ex){ChaosFlamePlugin.Log.LogWarning("Elder battle outro: "+ex.GetBaseException().Message);}
        }
    }
}
