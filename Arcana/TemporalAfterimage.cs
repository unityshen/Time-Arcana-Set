using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace ChaosFlame
{
    [HarmonyPatch(typeof(Health),nameof(Health.TakeDamage))]
    internal static class EventHorizonProtection
    {
        [HarmonyPriority(Priority.First+10)]
        private static bool Prefix(Health __instance,AttackInfo givenAttackInfo)
        {
            var p=__instance.entityScript as Player;
            if(p==null)return true;
            if(PlayerCoreFreeze.IsFrozen(p) && !ClockElderTrial.IsSentenceHit(p,givenAttackInfo))return false;
            return TimeClone.IsClone(p) || (!ArcanaTestPanel.Invincible && !ClockElderTrial.Rewinding);
        }
    }

    // Native enemies have no Player skill slots. Sample the same 3.2 seconds of
    // movement and landed attacks, then replay those attacks at their original locations.
    internal sealed class TemporalAfterimage : MonoBehaviour
    {
        private struct Pose { internal Vector3 position;internal Sprite sprite;internal bool flipped; }
        private struct Strike {internal float time;internal Vector2 point;internal AttackInfo info;}
        private readonly List<Pose> poses=new List<Pose>();
        private readonly List<Strike> hits=new List<Strike>();
        private readonly SpriteRenderer[] echoes=new SpriteRenderer[TimeSpaceConfig.FourDDamageMultipliers.Length];
        private readonly int[] played=new int[TimeSpaceConfig.FourDDamageMultipliers.Length];
        private Entity actor;
        private float elapsed;
        private const float Duration=TimeSpaceConfig.FourDRecordDuration;
        internal static void Record(Entity e)
        {
            if(e==null || e.spriteRenderer==null || e.GetComponent<TemporalAfterimage>()!=null)return;
            e.gameObject.AddComponent<TemporalAfterimage>().actor=e;
        }
        internal void Note(AttackInfo info,Vector2 point)
        {
            if(elapsed<Duration && info!=null && info.damage>0 && info.skillID!="TemporalAfterimage")
                hits.Add(new Strike{time=elapsed,point=point,info=new AttackInfo(info)});
        }
        private void LateUpdate()
        {
            if(actor==null || actor.health==null || actor.health.CurrentHealthValue<=0){Destroy(this);return;}
            if(ChaosTimeStop.Active || Time.deltaTime<=0)return;
            elapsed+=Time.deltaTime;
            var body=actor.spriteRenderer;
            if(elapsed<Duration && body!=null && body.sprite!=null && poses.Count<=elapsed*24)
                poses.Add(new Pose{position=body.transform.position,sprite=body.sprite,flipped=body.flipX});
            if(poses.Count==0)return;
            for(int i=0;i<echoes.Length;i++){
                float t=elapsed-Duration-i*.52f;
                if(t<0)break;
                if(t>Duration){if(echoes[i]!=null)echoes[i].enabled=false;continue;}
                var pose=poses[Mathf.Min(poses.Count-1,Mathf.FloorToInt(t*24))];
                if(echoes[i]==null){
                    echoes[i]=TimeSkillIds.Art("After time",pose.position,pose.sprite,new Color(.73f,.55f,.94f,.46f-i*.06f),1);
                    // Enemy atlases store palette indices in the red channel. Keep the source shader.
                    echoes[i].sharedMaterial=body.sharedMaterial;
                    var props=new MaterialPropertyBlock();
                    body.GetPropertyBlock(props);
                    echoes[i].SetPropertyBlock(props);
                    echoes[i].transform.localScale=body.transform.lossyScale;
                    echoes[i].sortingLayerID=body.sortingLayerID;echoes[i].sortingOrder=body.sortingOrder-1;
                }
                echoes[i].sprite=pose.sprite;echoes[i].flipX=pose.flipped;echoes[i].transform.position=pose.position;
                while(played[i]<hits.Count && hits[played[i]].time<=t){
                    var hit=hits[played[i]++];
                    foreach(var p in GameController.activePlayers){
                        if(p==null || p.IsDead || Vector2.Distance(p.transform.position,hit.point)>1.05f)continue;
                        var attack=new AttackInfo(hit.info){skillID="TemporalAfterimage",isDamageOverride=true,odProgMultiplier=0,
                            damage=Mathf.Max(1,Mathf.RoundToInt(hit.info.damage*TimeSpaceConfig.FourDDamageMultipliers[i]))};
                        p.health.TakeDamage(attack,actor,critPreCalculated:true);
                    }
                }
            }
            if(elapsed>Duration*2+echoes.Length*.52f)Destroy(this);
        }
        private void OnDisable(){foreach(var echo in echoes)if(echo!=null)Destroy(echo.gameObject);}
    }

    [HarmonyPatch(typeof(Health),nameof(Health.AnnounceTakeDamageActual))]
    internal static class EchoStrikeRecorder
    {
        private static void Postfix(Health __instance,AttackInfo givenAtkInfo,Entity attackEntity)
        {
            if(attackEntity!=null && __instance.entityScript is Player victim && !TimeClone.IsClone(victim))
                attackEntity.GetComponent<TemporalAfterimage>()?.Note(givenAtkInfo,victim.transform.position);
        }
    }
}
