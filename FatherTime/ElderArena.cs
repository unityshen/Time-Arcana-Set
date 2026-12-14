using UnityEngine;
using System.Collections;

namespace ChaosFlame
{
    internal sealed partial class ClockElderTrial
    {
        private GameObject arenaRoot,torchRoot;
        private IEnumerator RaiseArena(){
            GameController.PauseAllPlayers(true);
            if(torchRoot!=null){
                var torches=torchRoot.GetComponentsInChildren<Torch>(true);
                foreach(var t in torches){
                    t.Toggle(false);t.torchColor=Torch.TorchColor.Purple;t.SetColor();
                }
                foreach(var r in torchRoot.GetComponentsInChildren<SpriteRenderer>(true))
                    if(r.name=="ChaosBannerLarge")r.enabled=false;
                SoundManager.PlayAudio("WindHowl");
                var interval=new WaitForSeconds(.07f);
                foreach(var key in new[]{"TorchRow5","TorchRow4","TorchRow3","TorchRow2","TorchRow1","TorchCorner","WallTorch"}){
                    foreach(var t in torches)if(t.name.StartsWith(key))t.Toggle(true);
                    SoundManager.PlayWithDistAndSPR("MageFireballRelease",center,.28f);
                    yield return interval;
                }
                yield return new WaitForSeconds(.32f);
                foreach(var t in torches)if(t.name=="TorchRow1L"){
                    foreach(var r in t.GetComponentsInChildren<SpriteRenderer>())if(r.name=="TorchSprite")LoadFire(r);
                }
                torchRoot.SetActive(false);
            }
            foreach(Transform child in arenaRoot.transform)child.gameObject.SetActive(true);
            var stage=GameObject.Find("FinalBossStageObjects");if(stage!=null)stage.SetActive(false);
            var walk=GameObject.Find("FinalBossWalkup");
            if(walk!=null)foreach(var r in walk.GetComponentsInChildren<SpriteRenderer>(true))r.enabled=false;
            // Blend half-texel neighbours on the scenery only. No camera filter on actors or telegraphs.
            foreach(var r in arenaRoot.GetComponentsInChildren<SpriteRenderer>()){
                if(r==null || r.sprite==null || !r.name.StartsWith("FinalBossArena"))continue;
                r.color=new Color(.65f,.6f,.73f,1);
                if(r.name=="FinalBossArenaWall")continue;
                foreach(var shift in new[]{Vector3.left,Vector3.right,Vector3.up,Vector3.down}){
                    var soft=new GameObject("Soft background").AddComponent<SpriteRenderer>();
                    soft.transform.SetParent(r.transform,false);
                    soft.transform.localPosition=shift*(.72f/r.sprite.pixelsPerUnit);
                    soft.sprite=r.sprite;soft.sharedMaterial=r.sharedMaterial;
                    soft.sortingLayerID=r.sortingLayerID;soft.sortingOrder=r.sortingOrder;
                    soft.color=new Color(.51f,.48f,.57f,.155f);
                }
            }
            dial.enabled=true;
            SoundManager.PlayWithDistAndSPR("ChaosLightningCrackle",center,.52f);
            ChaosBurst.Spawn(center,14);
            for(float t=0;t<.35f;t+=Time.deltaTime){
                dial.color=new Color(.85f,.75f,.92f,.52f*t/.35f);
                yield return null;
            }
        }
    }
}
