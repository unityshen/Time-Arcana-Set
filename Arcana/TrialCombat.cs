using System.Collections.Generic;
using UnityEngine;

namespace ChaosFlame
{
    internal static class TrialCombat
    {
        private static TrainingDummy[] dummies;
        private static float nextDummyScan;
        internal static bool Target(Player source,Entity e)
        {
            if(e==null || e==source)return false;
            var echo=TimeClone.For(e);
            if(echo!=null)return TimeCloneHooks.Opponents(source,e) && !BossSafetyHelper.IsInProtectedPhaseOrState(e);
            return (e is Enemy || e is TrainingDummy)
                && !BossSafetyHelper.IsInProtectedPhaseOrState(e)
                && (GameController.allies==null || !GameController.allies.Contains(e.gameObject));
        }

        internal static List<Entity> Nearby(Player owner,Vector2 pos,float radius)
        {
            var result=new List<Entity>();
            CollectNearby(result,owner,pos,radius);
            return result;
        }
        internal static void CollectNearby(List<Entity> result,Player owner,Vector2 pos,float radius)
        {
            result.Clear();
            var group=TimeCloneHooks.EnemiesOf(owner);
            if(group!=null) foreach(var go in group)
                if(go!=null) Add(owner,Entity.GetEntityFromObject(go),pos,radius,result);
            if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="PlayerRoom" || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Hub")
            {
                if(dummies==null || Time.unscaledTime>=nextDummyScan){dummies=Object.FindObjectsOfType<TrainingDummy>();nextDummyScan=Time.unscaledTime+.5f;}
                foreach(var dummy in dummies) Add(owner,dummy,pos,radius,result);
            }
        }

        private static void Add(Player owner,Entity e,Vector2 pos,float radius,List<Entity> result)
        {
            if(Target(owner,e) && (ChaosReturnOrb.Center(e)-pos).sqrMagnitude<=radius*radius && !result.Contains(e))
                result.Add(e);
        }

        internal static void Hit(Player owner,Entity target,string id,int damage,Vector2 from,bool empowered,bool burn=false)
        {
            if(owner==null || target==null || target.health==null || target.health.invulnerable)return;
            var info=new AttackInfo(AttackInfo.GetInfo(owner,owner.skillCategory,id,empowered?2:1,false));
            info.entity=owner; info.gameObject=owner.gameObject; info.attackerPosition=from;
            info.targetPosition=ChaosReturnOrb.Center(target); info.damage=damage; info.isDamageOverride=true;
            if(burn){info.burnChance=1f;info.burnLevel=empowered?2:1;}
            if(target is Player && id==TimeIds.Genesis)info.skillID=GenesisState.SelfDamageSkillId;
            bool launch=id==TimeIds.RiftBlade;
            info.canHitStun=launch;
            info.knockbackMultiplier=launch?(empowered?5f:4f):0f;
            if(launch){
                Vector2 away=info.targetPosition-from;
                if(away.sqrMagnitude<.001f)away=Entity.GetFacingDirectionVector(owner.facingDirection);
                info.knockbackOverwrite=true;info.knockbackVector=away.normalized*info.knockbackMultiplier;
                info.hitStunDurationModifier=empowered?1.25f:1f;
            }
            if(target is Player || TimeClone.IsClone(owner)) info.odProgMultiplier=0;
            int before=target.health.CurrentHealthValue;
            target.health.TakeDamage(info,owner,critPreCalculated:true);
            bool landed=target.health.CurrentHealthValue<before;
            if(landed && launch && target is Enemy && !BossSafetyHelper.IsBossOrMiniBoss(target) &&
                target.health.CurrentHealthValue>0 && !target.health.IgnoreKnockback)
                RiftLift.Apply(target);
        }
    }
}
