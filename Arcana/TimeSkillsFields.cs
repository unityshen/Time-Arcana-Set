using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace ChaosFlame
{
    public sealed class BorrowedSecondsState : ChaosStandardState
    {
        private BorrowField field;
        public BorrowedSecondsState(FSM fsm, Player player) : base(TimeSkillIds.Borrow, fsm, player) { isProjectileSkill = true; }
        protected override void Cast()
        {
            if(TimeClone.NoFields(parent))return;
            if (field != null) field.Release(true);
            field = BorrowField.Place(parent, this);
        }
    }

    internal sealed class BorrowField : MonoBehaviour
    {
        private static readonly List<BorrowField> active = new List<BorrowField>();
        private readonly List<BorrowedShot> caught = new List<BorrowedShot>();
        private Collider2D[] nearby = new Collider2D[32];
        private Player owner;
        private BorrowedSecondsState skill;
        private TimeSkillGrowth growth;
        private float remaining, initialRadius, radius;
        private Camera view;
        private Vector3 initialScale;
        private bool ended, releasedKey;

        internal static BorrowField Place(Player p, BorrowedSecondsState s)
        {
            float r=(s.IsEmpowered?3.5f:2.75f)/3f;
            var art=TimeSkillIds.Art("Borrowed Seconds",p.transform.position,TimeArt.Sprite("face"),new Color(.4f,.86f,1f,.36f),r*2);
            if(ElderContrast.Hostile(p))ElderContrast.Ring(art.transform,r*2.08f);
            var sign=TimeSkillIds.Art("Suspended hourglass",p.transform.position,TimeArt.Sprite("hourglass"),new Color(.67f,.92f,1f,.75f),.45f);
            sign.transform.SetParent(art.transform,true);
            var field=art.gameObject.AddComponent<BorrowField>();
            field.owner=p;field.skill=s;field.growth=TimeSkillGrowth.For(p);
            field.initialRadius=r;field.initialScale=art.transform.localScale;
            field.remaining=(s.IsEmpowered?4f:3f)+TimeWardrobe.TimeStopBonus(p);
            field.Resize();active.Add(field);field.Scan();
            return field;
        }
        private void Resize()
        {
            float grown=initialRadius*(1f+.01f*growth.Caught);
            if(view==null || !view.isActiveAndEnabled)view=Camera.main;
            if(view!=null && view.orthographic)
                grown=Mathf.Min(grown,.4f*view.orthographicSize*Mathf.Min(1f,view.aspect));
            if(Mathf.Approximately(radius,grown))return;
            radius=grown;
            transform.localScale=initialScale*(radius/initialRadius);
        }
        private void Scan()
        {
            int n;
            while((n=Physics2D.OverlapCircleNonAlloc(transform.position,radius,nearby))==nearby.Length)
                System.Array.Resize(ref nearby,nearby.Length*2);
            for(int i=0;i<n;i++)
            {
                if(nearby[i]!=null) TryCatch(nearby[i].GetComponentInParent<Projectile>());
            }
        }
        private bool TryCatch(Projectile shot)
        {
            if(shot==null || !shot.isActiveAndEnabled || !shot.gameObject.activeInHierarchy || shot.attackBox==null ||
                FoldGateProjectileTag.IsProtectedFromBorrow(shot) || !CanBorrow(shot.attackBox.atkInfo))return false;
            FoldGateProjectileTag.MarkClaimedByBorrow(shot);
            caught.Add(BorrowedShot.Take(shot,owner));
            growth.Caught++;Resize();return true;
        }
        private static bool CanBorrow(AttackInfo hit)=>hit?.targetNames!=null &&
            (hit.targetNames.Contains(Globals.allyHBStr) || hit.targetNames.Contains(Globals.enemyHBStr));
        internal static bool CatchReturn(ChaosReturnOrb orb,int damage,Vector2 direction)
        {
            foreach(var field in active)
            {
                if(field.ended || field.owner==null || field.owner.IsDead ||
                    ((Vector2)(orb.transform.position-field.transform.position)).sqrMagnitude>field.radius*field.radius)continue;
                var shot=orb.gameObject.AddComponent<BorrowedShot>();
                shot.FromReturn(field.owner,damage,direction);
                field.caught.Add(shot);field.growth.Caught++;field.Resize();
                return true;
            }
            return false;
        }
        internal static bool Intercept(Attack attack)
        {
            if(active.Count==0 || !CanBorrow(attack.atkInfo))return false;
            var shot=attack.GetComponentInParent<Projectile>();
            if(shot==null)return false;
            foreach(var f in active)
                if(!f.ended && f.owner!=null && !f.owner.IsDead &&
                    ((Vector2)(shot.transform.position-f.transform.position)).sqrMagnitude<=f.radius*f.radius && f.TryCatch(shot))return true;
            return false;
        }
        private void FixedUpdate()
        {
            if(ended)return;
            if(owner==null || owner.IsDead){Release(false);return;}
            if(ChaosTimeStop.Active)return;
            remaining-=Time.fixedDeltaTime;
            if(remaining<=0){Release(true);return;}
            Resize();Scan();
        }
        private void Update()
        {
            if(ended || owner==null || owner.inputDevice==null || ChaosTimeStop.Active || skill.skillSlot<0)return;
            string button="Skill"+skill.skillSlot;
            if(!owner.inputDevice.GetButton(button))releasedKey=true;
            if(releasedKey && owner.inputDevice.GetButtonDown(button) && TimeRelics.Has(owner,TimeRelics.Spring))Release(true);
        }
        internal void Release(bool launch)
        {
            if(ended)return;
            ended=true;active.Remove(this);
            if(launch && owner!=null && !owner.IsDead)
            {
                foreach(var shot in caught)if(shot!=null)shot.Launch();
                if(caught.Count>0)SoundManager.PlayWithDistAndSPR("ImpactReflect",transform.position,.7f);
                caught.Clear();
            }
            Destroy(gameObject);
        }
        private void OnDestroy()
        {
            active.Remove(this);
            foreach(var shot in caught)if(shot!=null)Destroy(shot.gameObject);
        }
    }

    [HarmonyPatch(typeof(Attack),nameof(Attack.OnTriggerEnter2D))]
    internal static class BorrowContact
    {
        private static bool Prefix(Attack __instance)=>!HorizonShots.Intercept(__instance) && !BorrowField.Intercept(__instance);
    }

    // Disarm hostile on-impact effects while retaining the game's pool/destroy policy.
    [HarmonyPatch(typeof(Projectile),nameof(Projectile.ResetProjectile))]
    internal static class BorrowedProjectileCleanup
    {
        [HarmonyReversePatch]
        internal static void Retire(Projectile instance){throw new System.NotImplementedException();}
    }
    internal sealed class BorrowedShot:MonoBehaviour
    {
        private Player owner;
        private Entity target;
        private AttackInfo hit;
        private Vector2 direction;
        private float speed,flightLeft=3f,searchAfter;
        private bool flying,radial;
        internal static BorrowedShot Take(Projectile shot,Player player)
        {
            var source=shot.projectileSpriteRenderer;
            var go=new GameObject("Borrowed projectile");
            go.transform.position=shot.transform.position;
            var image=go.AddComponent<SpriteRenderer>();
            if(source!=null && source.sprite!=null)
            {
                image.sprite=source.sprite;image.sharedMaterial=source.sharedMaterial;image.color=source.color;
                image.flipX=source.flipX;image.flipY=source.flipY;image.sortingLayerID=source.sortingLayerID;
                image.sortingOrder=source.sortingOrder;go.transform.rotation=source.transform.rotation;
                go.transform.localScale=source.transform.lossyScale;
            }
            else {image.sprite=TimeArt.Sprite("sand");image.color=new Color(.65f,.88f,1f);go.transform.localScale=Vector3.one*.35f;}
            var returned=go.AddComponent<BorrowedShot>();
            returned.owner=player;returned.direction=-shot.moveVector.normalized;
            returned.speed=Mathf.Clamp(Mathf.Abs(shot.moveSpeed),10f,30f);
            var box=shot.attackBox;
            returned.hit=new AttackInfo(box.atkInfo){
                entity=player,gameObject=go,attacker=player.skillCategory,atkObjID=go.GetInstanceID(),skillCategory=player.skillCategory,skillID=TimeIds.Borrow,
                targetNames=new List<string>{Globals.enemyHBStr},
                damage=ReturnedDamage(box.damageOverride>=0?box.damageOverride:Mathf.FloorToInt(box.atkInfo.damage*box.damageModifier))
            };
            returned.hit.attackInfoKey=player.skillCategory+TimeIds.Borrow+returned.hit.skillLevel;
            SandActors.Track(returned);
            shot.gameObject.SetActive(false);BorrowedProjectileCleanup.Retire(shot);
            return returned;
        }
        internal void FromReturn(Player p,int damage,Vector2 aim)
        {
            owner=p;direction=aim;speed=17f;
            hit=new AttackInfo{entity=p,gameObject=gameObject,skillCategory=p.skillCategory,skillID=TimeIds.Borrow,
                atkObjID=gameObject.GetInstanceID(),attacker=p.skillCategory,damage=ReturnedDamage(damage),isDamageOverride=true,
                elementType=ElementType.Chaos,subElementType=ElementType.Chaos,canHitStun=false,shakeCamera=false};
            SandActors.Track(this);
        }
        internal const float DamageFraction=.25f;
        private static int ReturnedDamage(int damage)=>damage<=0?0:Mathf.CeilToInt(damage*DamageFraction);
        internal void Scatter(Vector2 aim){
            direction=aim;radial=flying=true;target=null;
            hit.skillID=TimeIds.Genesis;hit.isDamageOverride=true;
            hit.attackInfoKey=owner.skillCategory+TimeIds.Genesis+hit.skillLevel;
            hit.damage=Mathf.Max(1,hit.damage);
            speed=Mathf.Max(14f,speed);
        }
        internal void Launch(){flying=true;target=Nearest(owner,transform.position);}
        internal static bool Eligible(Player owner,Entity e)=>e!=null && e!=owner && e.health!=null && e.health.CurrentHealthValue>0 &&
            !e.health.invulnerable && e.hurtBoxCollider!=null && e.hurtBoxCollider.isActiveAndEnabled;
        internal static Entity Nearest(Player owner,Vector2 from)
        {
            Entity nearest=null;float best=float.PositiveInfinity;
            var enemies=TimeCloneHooks.EnemiesOf(owner);
            if(enemies==null)return null;
            foreach(var obj in enemies)
            {
                if(obj==null)continue;
                var e=Entity.GetEntityFromObject(obj);
                if(!Eligible(owner,e))continue;
                Vector2 point=ChaosReturnOrb.Center(e);
                float sq=(point-from).sqrMagnitude;
                if(sq<best && Globals.CheckLine(from,point,ChaosCollisions.layerUpperWallAndObst)){nearest=e;best=sq;}
            }
            return nearest;
        }
        private void FixedUpdate()
        {
            if(!flying || ChaosTimeStop.Active || ChaosTimeStop.HeldActor(this))return;
            if(owner==null || owner.IsDead || (flightLeft-=Time.fixedDeltaTime)<=0){Destroy(gameObject);return;}
            Vector2 from=transform.position;
            if(radial){
                var enemies=TimeCloneHooks.EnemiesOf(owner);
                if(enemies!=null)foreach(var obj in enemies){
                    if(obj==null)continue;
                    var enemy=Entity.GetEntityFromObject(obj);
                    if(!Eligible(owner,enemy))continue;
                    var point=ChaosReturnOrb.Center(enemy);
                    if(TimeSkillIds.SegmentDistance(point,from,from+direction*speed*Time.fixedDeltaTime)>.47f ||
                       !Globals.CheckLine(from,point,ChaosCollisions.layerUpperWallAndObst))continue;
                    hit.targetObjID=enemy.hurtBoxCollider.gameObject.GetInstanceID();
                    hit.attackerPosition=from;hit.targetPosition=point;hit.attackingVector=hit.knockbackVector=direction;
                    enemy.health.TakeDamage(hit,owner);Destroy(gameObject);return;
                }
            }
            if(!radial && !Eligible(owner,target) && Time.time>=searchAfter){target=Nearest(owner,from);searchAfter=Time.time+.1f;}
            float step=speed*Time.fixedDeltaTime;
            if(Eligible(owner,target))
            {
                Vector2 to=ChaosReturnOrb.Center(target);
                direction=(to-from).normalized;
                if((to-from).sqrMagnitude<=step*step && Globals.CheckLine(from,to,ChaosCollisions.layerUpperWallAndObst))
                {
                    if(SceneryHits.Strike(owner,from,to,.16f,TimeSkillIds.Borrow,hit.skillLevel,hit.damage,null,true,hit)){Destroy(gameObject);return;}
                    hit.targetObjID=target.hurtBoxCollider.gameObject.GetInstanceID();hit.attackerPosition=from;hit.targetPosition=to;hit.attackingVector=hit.knockbackVector=direction;
                    target.health.TakeDamage(hit,owner);
                    ChaosBurst.Spawn(to,4);Destroy(gameObject);return;
                }
            }
            Vector2 next=from+direction*step;
            if(SceneryHits.Strike(owner,from,next,.16f,radial?TimeIds.Genesis:TimeSkillIds.Borrow,hit.skillLevel,hit.damage,null,true,hit)){Destroy(gameObject);return;}
            if(!Globals.CheckLine(from,next,ChaosCollisions.layerUpperWallAndObst)){Destroy(gameObject);return;}
            if(direction!=Vector2.zero)transform.right=direction;
            transform.position=next;
        }
    }

    public sealed class SandMarkState : ChaosStandardState
    {
        public SandMarkState(FSM fsm, Player player) : base(TimeSkillIds.Sand,fsm,player) { }
        protected override void Cast()
        {
            Vector2 origin=parent.transform.position;
            if(TimeClone.NoFields(parent))return;
            Vector2 delta=inputVector.normalized*3.75f;
            if(!TimeClone.IsClone(parent) && parent.inputDevice != null && parent.inputDevice.IsMouseAim && Camera.main != null)
                delta=Vector2.ClampMagnitude((Vector2)Camera.main.ScreenToWorldPoint(Input.mousePosition)-origin,6f);
            Vector2 end=Globals.GetLinecastVector(origin,origin+delta,ChaosCollisions.layerUpperWall);
            SandField.Place(parent,this,end);
        }
    }

    internal sealed class SandField : MonoBehaviour
    {
        private Player owner;
        private int level;
        private float radius, remaining=2f;
        private readonly Dictionary<Entity,float> exposure=new Dictionary<Entity,float>();
        private readonly HashSet<Entity> inside=new HashSet<Entity>();
        private readonly List<Entity> exiting=new List<Entity>();
        private readonly HashSet<Entity> touchedProps=new HashSet<Entity>();
        private readonly HashSet<Entity> counted=new HashSet<Entity>();
        private readonly NumVarStatMod slow=new NumVarStatMod("TimeSand",-.45f,10,VarStatModType.Multiplicative);
        private SpriteRenderer glass;
        private bool expired;
        private readonly Collider2D[] hits=new Collider2D[64];
        
        private readonly HashSet<MonoBehaviour> held=new HashSet<MonoBehaviour>();
        private readonly Collider2D[] actors=new Collider2D[192];
        private readonly HashSet<MonoBehaviour> nearby=new HashSet<MonoBehaviour>();
        private readonly Transform[] grains=new Transform[13];
        private readonly Vector2[] landings=new Vector2[13];
        private float age;
        private void Awake(){SandActors.Open();}
        internal static void Place(Player p,SandMarkState skill,Vector2 origin)
        {
            float height=p.spriteRenderer!=null ? p.spriteRenderer.bounds.size.y : 0f;
            // The old normal diameter was 7 units. Fit the smaller field to the player sprite.
            float diameter=height>.01f ? Mathf.Min(3.5f,height) : 3.5f;
            float radius=.5f*diameter*(skill.IsEmpowered?1.5f:1f)*(1f+TimeSkillGrowth.For(p).RadiusBonus);
            var art=TimeSkillIds.Art("Sand Mark",origin,TimeArt.Sprite("sandfield"),Color.white,radius*2f);
            art.sortingLayerName="FloorDoodad2";art.sortingOrder=32;
            if(ElderContrast.Hostile(p))ElderContrast.Ring(art.transform,radius*2.08f);
            var field=art.gameObject.AddComponent<SandField>();
            field.owner=p; field.radius=radius; field.level=skill.IsEmpowered ? 2:1;
            field.remaining=(skill.IsEmpowered?3f:2f)+TimeWardrobe.TimeStopBonus(p);
            // The visible field and its lifetime belong to this cast, independent of pooled circles.
            var edge=TimeSkillIds.Art("Sand rim",origin,TimeArt.Sprite("ring"),new Color(.85f,.59f,1f,.82f),radius*2f);
            edge.transform.SetParent(art.transform,true);
            edge.sortingLayerName="Overlay";edge.sortingOrder=2;
            field.slow.ID="TimeSand"+field.GetInstanceID();
            for(int i=0;i<field.grains.Length;i++)
            {
                float angle=i*2.39996f;
                float ring=radius*Mathf.Sqrt((i+.5f)/field.grains.Length)*.93f;
                field.landings[i]=origin+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*ring;
                var grain=TimeSkillIds.Art("Falling sand",field.landings[i],TimeArt.Sprite("sand"),
                    new Color(1f,.86f,.61f,.9f),.16f+(i%3)*.03f);
                grain.transform.SetParent(art.transform,true);
                field.grains[i]=grain.transform;
            }
            if(TimeRelics.Has(p,TimeRelics.Glass))
                field.glass=TimeSkillIds.Art("Sand Mark Hourglass", origin, TimeArt.Sprite("hourglass"),Color.white,.6f);
        }
        private void FixedUpdate()
        {
            if(expired) return;
            if(owner == null || owner.IsDead) { Destroy(gameObject); return; }
            if(ChaosTimeStop.Active) return;
            remaining-=Time.fixedDeltaTime;
            age+=Time.fixedDeltaTime;
            for(int i=0;i<grains.Length;i++)
            {
                float drop=Mathf.Repeat(age*1.6f+i*.277f,1f);
                grains[i].position=landings[i]+new Vector2(.12f*Mathf.Sin(drop*3.1f+i),.85f*(1f-drop*drop));
            }
            SceneryHits.Strike(owner,transform.position,transform.position,radius,TimeSkillIds.Sand,level,level==2?33:22,touchedProps);
            nearby.Clear();
            SandActors.Collect(transform.position,radius,owner,nearby);
            int countNear=Physics2D.OverlapCircleNonAlloc(transform.position,radius,actors);
            for(int i=0;i<countNear;i++)
            {
                var shot=actors[i].GetComponentInParent<Projectile>();
                if(shot!=null){SandActors.Track(shot);nearby.Add(shot);continue;}
                var unit=actors[i].GetComponentInParent<Entity>();
                if(unit!=null && !SandActors.Exempt(unit,owner) && unit.health!=null && unit.health.CurrentHealthValue>0){SandActors.Track(unit);nearby.Add(unit);}
            }
            inside.Clear();
            foreach(var root in nearby)
            {
                var enemy=root as Entity;
                if(!ChaosReturnOrb.IsEnemy(owner,enemy))continue;
                inside.Add(enemy);
                if(!exposure.ContainsKey(enemy))
                {
                    Vector2 impact=ChaosReturnOrb.Center(enemy);
                    if(TimeSkillIds.Hurt(owner,enemy,TimeSkillIds.Sand,level,1f,transform.position))
                    {
                        ChaosBurst.Spawn(impact,7);
                        SoundManager.PlayWithDistAndSPR("ChaosBall",impact,.4f);
                    }
                    if(enemy==null || enemy.health.CurrentHealthValue<=0){continue;}
                }
                float seconds;
                if(!exposure.TryGetValue(enemy,out seconds) && enemy.movement != null) enemy.movement.moveSpeedStat.AddMod(slow);
                exposure[enemy]=seconds+Time.fixedDeltaTime;
                if(exposure[enemy]>=.75f && counted.Add(enemy)) TimeSkillGrowth.For(owner).Trapped++;
            }
            foreach(var root in held)if(!nearby.Contains(root))ChaosTimeStop.ReleaseArea(root,GetInstanceID());
            held.Clear();
            foreach(var root in nearby)
            {
                var ent=root as Entity;
                if(ent!=null && ent.health!=null && ent.health.CurrentHealthValue<=0){ChaosTimeStop.ReleaseAllAreas(root);continue;}
                ChaosTimeStop.HoldArea(root,GetInstanceID());held.Add(root);
            }
            exiting.Clear();
            foreach(var entry in exposure) if(!inside.Contains(entry.Key) || remaining<=0f) exiting.Add(entry.Key);
            foreach(var enemy in exiting) Detonate(enemy);
            if(remaining<=0f) { expired=true; Destroy(gameObject); return; }
            if(glass == null || age<.18f) return;
            int count=Physics2D.OverlapCircleNonAlloc(glass.transform.position,.55f,hits,1<<ChaosCollisions.layerAttack);
            for(int i=0;i<count;i++)
            {
                var attack=hits[i].GetComponentInParent<Attack>();
                var hit=attack != null ? attack.atkInfo : null;
                var cast=hit == null ? null : owner.GetSkill(hit.skillID);
                if(cast == null || !cast.isBasic || hit.skillCategory != owner.skillCategory) continue;
                exiting.Clear(); exiting.AddRange(exposure.Keys);
                foreach(var enemy in exiting) Detonate(enemy);
                expired=true; Destroy(gameObject); break;
            }
        }
        private void Detonate(Entity enemy)
        {
            float seconds=exposure[enemy]; exposure.Remove(enemy);
            if(enemy == null) return;
            if(enemy.movement != null) enemy.movement.moveSpeedStat.RemoveMod(slow);
            TimeSkillIds.Hurt(owner,enemy,TimeSkillIds.Sand,level,1f+Mathf.Min(4f,seconds)*.65f,transform.position);
            ChaosBurst.Spawn(ChaosReturnOrb.Center(enemy),5);
        }
        private void OnDestroy()
        {
            SandActors.Close();
            foreach(var root in held)ChaosTimeStop.ReleaseArea(root,GetInstanceID());
            
            foreach(var e in exposure.Keys) if(e!=null && e.movement!=null) e.movement.moveSpeedStat.RemoveMod(slow);
            if(glass!=null) Destroy(glass.gameObject);
        }
    }
}
