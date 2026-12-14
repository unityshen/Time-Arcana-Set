using System.Collections.Generic;
using UnityEngine;

namespace ChaosFlame
{
    // A private camera in the museum. Performers are sprite rigs, never additional Players.
    internal sealed partial class TerraceFilm:MonoBehaviour
    {
        private const int Layer=30;
        private sealed class Arrival
        {
            internal float start;
            internal int kind,side;
            internal Vector2 end,from;
            internal SpriteRenderer actor,door,shadow,shot,charge;
            internal SpriteRenderer[] trail=new SpriteRenderer[17];
        }
        private readonly List<Arrival> cast=new List<Arrival>();
        private readonly Dictionary<string,Sprite> art=new Dictionary<string,Sprite>();
        private readonly List<SpriteRenderer> landscape=new List<SpriteRenderer>();
        private readonly List<Color> tones=new List<Color>();
        private SpriteRenderer voidRift,eye,shock,leaderGlow;
        private Sprite[] rift,burst;
        private bool volley,impact;
        // Sample only the sprite channel. No live projectile, hitbox or SkillState in the museum.
        private sealed class NativeSpell
        {
            internal Sprite[] frames;
            internal float seconds,rotation;
            internal Sprite At(float time){
                return frames[Mathf.Min(frames.Length-1,(int)(Mathf.Repeat(time,seconds)/seconds*frames.Length))];
            }
        }
        private readonly NativeSpell[] spells=new NativeSpell[7];
        private static readonly string[] Shots={"VacuumFlame0","IceLance0","LightningCore1","ChargedArrow3","RockThrowLarge","ChaosOrbMed","ChaosOrbSmallGlow"};
        private readonly List<Material> palettes=new List<Material>();
        private readonly List<Sprite> plates=new List<Sprite>();
        
        private readonly Dictionary<string,Sprite[]> frames=new Dictionary<string,Sprite[]>();
        private Camera cameraRig;
        private SpriteRenderer sky,city;
        
        private Sprite fallback,terraceFloor;
        private bool sound,turned,dashSound;
        private float nextSound;
        private static readonly Color[] colors={new Color(1,.43f,.17f),new Color(.39f,.84f,1),new Color(1,.83f,.22f),
            new Color(.49f,1,.76f),new Color(.82f,.57f,.31f),new Color(.86f,.46f,1),new Color(.74f,.64f,1)};
        private static Vector2 At(float x,float y)=>new Vector2((x-256)/16,(144-y)/16);
        private SpriteRenderer Make(string label,Sprite sprite,int depth){
            var r=new GameObject(label).AddComponent<SpriteRenderer>();
            r.gameObject.layer=Layer;r.transform.SetParent(transform,false);
            r.sprite=sprite;r.sortingOrder=depth;return r;
        }
        private SpriteRenderer Plate(string label,Sprite sprite,int depth){
            plates.Add(sprite);return Make(label,sprite,depth);
        }
        internal void Build(Player player){
            transform.position=new Vector3(-800,-800,0);
            cameraRig=new GameObject("Museum terrace camera").AddComponent<Camera>();
            cameraRig.transform.SetParent(transform,false);
            cameraRig.orthographic=true;cameraRig.cullingMask=1<<Layer;
            cameraRig.clearFlags=CameraClearFlags.SolidColor;cameraRig.backgroundColor=new Color(.075f,.065f,.12f);
            cameraRig.depth=512;cameraRig.farClipPlane=40;
            var scenery=new MuseumTerrace();
            sky=Plate("Dusklight",scenery.Sky(),0);city=Plate("Beyond the trial",scenery.City(),1);
            foreach(var key in new[]{"MuseumEntrance","MuseumTileSet","PlazaTileSet","Trees","SmallProps","FireProjectiles","IceLance","ChaosOrb","BallLightning","GraspingEarth","WindEffects","DashAirBurst","ChaosCircle","WaterBall","CastingCircle","DragonArc"}){
                var group=ChaosBundle.GetWithSubAssets<Sprite>(key);
                if(group!=null)foreach(var sp in group)if(sp!=null)art[sp.name]=sp;
            }
            PrepareVolley();
            BuildGround();
            voidRift=Plate("The tear",scenery.Breach(0),4);
            rift=new Sprite[12];rift[0]=voidRift.sprite;
            for(int i=1;i<rift.Length;i++){rift[i]=scenery.Breach(i);plates.Add(rift[i]);}
            eye=Plate("First light",scenery.Eye(),14);
            leaderGlow=Make("The challenger steps forward",Asset("CastingCircleOutterCircle"),15);
            leaderGlow.transform.localScale=new Vector3(.34f,.135f,1);
            burst=new Sprite[6];
            for(int i=0;i<burst.Length;i++){burst[i]=scenery.Collision(i);plates.Add(burst[i]);}
            shock=Make("Collision",burst[0],110);
            shock.enabled=false;
            fallback=player.spriteRenderer.sprite;
            var images=new Dictionary<string,Sprite>();
            foreach(var sprite in Resources.FindObjectsOfTypeAll<Sprite>())
                if(sprite!=null){
                    if(sprite.name.StartsWith("Wizard"))images[sprite.name]=sprite;
                    if(sprite.name=="ShockDragon" || sprite.name=="ShockDragonAlt")art[sprite.name]=sprite;
                }
            foreach(var pose in new[]{"IdleUp","IdleDown","RunDown","RunUp","DashRight","IdleRight","ForehandUp","BackhandUp","PBAoEUp"}){
                var strip=new List<Sprite>();
                string key="Wizard"+pose;
                if(images.TryGetValue(key,out var still))strip.Add(still);
                for(int n=0;n<10;n++)if(images.TryGetValue(key+n,out var frame))strip.Add(frame);
                if(strip.Count>0)frames[pose]=strip.ToArray();
            }
            if(frames.ContainsKey("IdleDown"))fallback=frames["IdleDown"][0];
            Add(player,0,256,184,0,0);
            int[] robe={1,4,3,2,8,16,23,6,7,10,11,14,15,12,17,18,20,22,9,19,21,13,24,5};
            // Leave the landing open. Each pair arrives from opposite sides, at different depths.
            int[] xs={187,313,148,363,113,398,208,331,162,382,130,299,94,416,215,368,178,403,143,319,104,282,234,340};
            int[] ys={187,196,181,183,201,196,220,231,216,223,234,232,238,228,252,259,264,265,265,267,268,269,271,253};
            for(int i=0;i<robe.Length;i++)Add(player,i+1,xs[i],ys[i],robe[i],i%2==0?-1:1);
            BuildWings();
        }
        private static GameObject SpellPrefab(int kind){
            switch(kind){
                case 0:return Fireball.Prefab;
                case 1:return IceLance.Prefab;
                case 2:return BallLightning.Prefab;
                case 3:return WindSlashProjectile.Prefab;
                case 4:return RockThrowProjectile.Prefab;
                case 5:return ChaosBall.Prefab;
                default:return WaterBallProjectile.Prefab;
            }
        }
        private void PrepareVolley(){
            string[] clips={"Idle","Idle","Idle","Slash",null,"Needle","Idle"};
            for(int k=0;k<spells.Length;k++){
                var spell=spells[k]=new NativeSpell{frames=new[]{Asset(Shots[k])},seconds=1};
                GameObject sample=null;
                try{
                    GameObject prefab=SpellPrefab(k);
                    if(prefab==null)continue;
                    var sr=System.Array.Find(prefab.GetComponentsInChildren<SpriteRenderer>(true),x=>x.name=="ProjectileSprite");
                    if(sr==null)continue;
                    if(sr.sprite!=null)spell.frames[0]=sr.sprite;
                    spell.rotation=sr.transform.localEulerAngles.z;
                    var anim=prefab.GetComponentInChildren<Animator>(true);
                    if(clips[k]==null || anim==null || anim.runtimeAnimatorController==null)continue;
                    var clip=System.Array.Find(anim.runtimeAnimatorController.animationClips,c=>c.name==clips[k]);
                    if(clip==null || clip.length<=0)continue;
                    sample=new GameObject("Spell frames");
                    sample.transform.SetParent(transform,false);
                    var parents=new Stack<string>();
                    for(var p=sr.transform;p!=null && p!=anim.transform;p=p.parent)parents.Push(p.name);
                    Transform leaf=sample.transform;
                    while(parents.Count>0){
                        var child=new GameObject(parents.Pop()).transform;
                        child.SetParent(leaf,false);
                        leaf=child;
                    }
                    var target=leaf.gameObject.AddComponent<SpriteRenderer>();
                    target.enabled=false;
                    var strip=new Sprite[Mathf.Clamp(Mathf.CeilToInt(clip.length*clip.frameRate),1,32)];
                    for(int j=0;j<strip.Length;j++){
                        clip.SampleAnimation(sample,j*clip.length/strip.Length);
                        strip[j]=target.sprite??spell.frames[0];
                    }
                    // Older controllers may animate a child binding that the sampler cannot
                    // resolve. Use the game's own sequential frames for those spells.
                    string sequence=k==5?"ChaosNeedle":k==2?"BallLightning_":k==6?"WaterBall_":null;
                    if(sequence!=null && System.Array.TrueForAll(strip,x=>x==strip[0])){
                        var seq=new List<Sprite>();
                        for(int j=0;j<8;j++)if(art.TryGetValue(sequence+j,out var frame))seq.Add(frame);
                        if(seq.Count>1)strip=seq.ToArray();
                    }
                    spell.frames=strip;
                    spell.seconds=clip.length;
                }catch(System.Exception err){
                    Debug.LogWarning("Museum spell preview "+k+": "+err.Message);
                }finally{if(sample!=null)Destroy(sample);}
            }
        }
        private Sprite Asset(string id){
            return art.TryGetValue(id,out var sprite)?sprite:ClockElderArt.Mark;
        }
        private void Ground(string id,int x,int top,int order,float shade=1,bool mirror=false){
            if(!art.TryGetValue(id,out var sprite))return;
            var obj=Make(id,sprite,order);
            float scale=sprite.pixelsPerUnit/16;
            obj.transform.localScale=Vector3.one*scale;
            obj.flipX=mirror;
            obj.transform.localPosition=At(x,top+sprite.rect.height*.5f)-new Vector2(sprite.bounds.center.x*(mirror?-1:1),sprite.bounds.center.y)*scale;
            obj.color=new Color(shade*.87f,shade*.84f,shade,1);
            landscape.Add(obj);tones.Add(obj.color);
        }
        private void BuildGround(){
            // Keep the weathered paving below the museum stairs. The renderer only owns
            // the new sprite view. Never dispose of the texture borrowed from the game.
            if(art.TryGetValue("MuseumEntrance",out var entry)){
                Rect rect=entry.rect;
                rect.height=Mathf.Min(271,rect.height);
                terraceFloor=Sprite.Create(entry.texture,rect,new Vector2(.5f,.5f),16,0,SpriteMeshType.FullRect);
                art["TerraceFloor"]=terraceFloor;
                Ground("TerraceFloor",256,137,7);
            }
            for(int i=0;i<2;i++){
                bool flip=i==1;
                Ground("BossWall",flip?348:164,121,8);
                Ground("BossWallRailing",flip?348:164,103,9);
                Ground("PlazaTower",flip?476:36,90,9,.68f,flip);
                Ground("MuseumDoorPillarLeft",flip?445:67,104,10,1,flip);
                Ground("MuseumDoorPillarOverlayLeft",flip?445:67,104,11,1,flip);
                Ground("TreeTallPurple",flip?492:20,123,11,.7f,flip);
                Ground("TreeMed",flip?470:42,163,12,.72f,flip);
                Ground("TreeSmallPurple",flip?460:52,213,98,.72f,flip);
                Ground("TreeMed",flip?487:25,192,99,.67f,flip);
                Ground("TreeTall",flip?431:81,254,102,.45f,flip);
                Ground("TreeSmall",flip?400:112,275,103,.5f,flip);
                Ground("PlanterLargeRound",flip?428:84,154,12);
                Ground("PlanterLargeRoundLeaves",flip?428:84,144,13);
            }
            for(int i=0;i<16;i++)Ground("FallenRose"+(i%4),98+(i*103)%318,161+(i*41)%124,8,.9f);
        }
        private Sprite Frame(string name,float time){
            if(!frames.TryGetValue(name,out var strip))
                return name.EndsWith("Up") && frames.TryGetValue("IdleUp",out var back)?back[0]:fallback;
            return strip[(int)(Mathf.Repeat(time,1)*strip.Length)%strip.Length];
        }
        private void Add(Player player,int i,float x,float y,int palette,int side){
            int kind=i==0?6:(i-1)%7;
            var a=new Arrival{start=i==0?.06f:2.1f+i*.214f,kind=kind,side=side,end=At(x,y)};
            a.from=a.end+new Vector2(side*(kind==2?3.9f:2.68f),i==0?-1.12f:kind==3?1.97f:.68f);
            int order=12+(int)y/4;
            a.actor=Make(i==0?"Challenger":"Survivor",fallback,order);
            if(i==0)a.actor.sharedMaterial=player.spriteRenderer.sharedMaterial;
            else{
                var mat=new Material(player.spriteRenderer.sharedMaterial);
                mat.SetFloat("_PaletteIndex",palette);palettes.Add(mat);a.actor.sharedMaterial=mat;
            }
            a.shot=Make("First volley",Asset(Shots[kind]),93);
            a.charge=Make("Gather",Asset("CastingCircleOutterCircle"),order+1);
            a.shot.enabled=a.charge.enabled=false;
            a.shadow=Make("Footprint",ClockElderArt.Hub,14);a.shadow.color=new Color(.07f,.07f,.14f,.64f);
            a.shadow.transform.localScale=new Vector3(1.41f,.34f,1);
            a.door=Make("Entry",RiftDoor.Frame(false,0),order-3);
            a.door.transform.localPosition=a.from+Vector2.up*.73f;
            for(int n=0;n<a.trail.Length;n++){
                string trail=kind==0?"VacuumFlame"+n%3:kind==1?"IceLance"+n%7:kind==2?"LightningCore"+n%5:
                    kind==3?"DashAirBurst_"+n%9:kind==4?"RockThrowLarge":kind==5?"ChaosOrbSmall":"ChaosOrbSmallGlow";
                a.trail[n]=Make("Dash",Asset(trail),order-1);
                a.trail[n].enabled=false;
            }
            cast.Add(a);
        }
        internal void Draw(float time){
            float t=Mathf.SmoothStep(0,1,(time-1.15f)/6.65f);
            cameraRig.orthographicSize=Mathf.Lerp(4.45f,Mathf.Max(9,16/cameraRig.aspect),t);
            cameraRig.transform.localPosition=new Vector3(0,Mathf.Lerp(-2.84f,0,t),-10);
            sky.transform.localPosition=Vector3.up*((t-1)*1.25f);city.transform.localPosition=Vector3.up*((t-1)*.5f);
            if(time>=6.87f && !sound){sound=true;SoundManager.PlayAudio("CrestSpinUp");}
            if(time>7.75f && !turned){turned=true;SoundManager.PlayAudio("ImpactChaos");}
            float threat=Mathf.SmoothStep(0,1,(time-7.9f)/2.42f);
            float open=Mathf.Clamp01((time-6.88f)/2.4f);
            float dim=1-.57f*threat;
            sky.color=new Color(dim,dim,.61f+.39f*dim);city.color=sky.color;
            voidRift.enabled=open>0;voidRift.sprite=rift[(int)(11*open)];
            eye.enabled=threat>0;
            float advance=1.08f+.9f*threat+.12f*Mathf.SmoothStep(0,1,(time-10.43f)/.73f);
            var focus=At(256,42+25*threat+Mathf.Sin(time*3));
            eye.transform.localPosition=focus;
            eye.transform.localScale=new Vector3(advance,advance*Mathf.SmoothStep(.02f,1,(time-9.34f)/.93f),1);
            eye.color=new Color(1,1,1,Mathf.Clamp01((time-9.3f)*5));
            float shadow=1-.34f*threat;
            for(int n=0;n<landscape.Count;n++){
                var c=tones[n];
                landscape[n].color=new Color(c.r*shadow,c.g*shadow,c.b*(.21f+.79f*shadow));
            }
            float rumble=(time>7.74f && time<8.16f || time>11.38f)?.125f:threat*.044f;
            cameraRig.transform.localPosition+=new Vector3(Mathf.Sin(time*72)*rumble,Mathf.Cos(time*53)*rumble,0);
            cameraRig.orthographicSize-=threat*.35f;
            if(time>11.16f && !volley){volley=true;SoundManager.PlayAudio("ChaosBall");}
            if(time>11.88f && !impact){impact=true;SoundManager.PlayAudio("ImpactChaos");}
            if(impact){
                float elapsed=time-11.88f;
                shock.enabled=elapsed<.45f;
                shock.sprite=burst[Mathf.Clamp((int)(elapsed*17),0,burst.Length-1)];
                shock.transform.localPosition=At(256,68);
                eye.transform.localScale=new Vector3(advance,advance*(1-Mathf.Clamp01(elapsed*7)*.94f),1);
                if(elapsed>.44f)cameraRig.backgroundColor=Color.black;
            }
            foreach(var a in cast)Actor(a,time);
            DrawWings(time);
        }
        private static float CastDelay(Arrival a)=>.006f*Mathf.Abs(a.end.x)+.023f*a.kind;
        private void Salvo(Arrival a,float time){
            float delay=CastDelay(a);
            float shotTime=time-11.17f-delay;
            var start=a.end+Vector2.up*1.39f;
            var goal=At(256+a.end.x*8.6f,70+Mathf.Cos(a.start*11)*12);
            var vec=goal-start;
            a.charge.enabled=time>=10.16f+delay && shotTime<.17f;
            float charge=Mathf.Clamp01((time-10.16f-delay)*1.55f);
            a.charge.transform.localPosition=start;
            a.charge.transform.localScale=Vector3.one*(.132f*charge);
            a.charge.transform.localRotation=Quaternion.Euler(0,0,time*175);
            a.charge.color=Color.Lerp(colors[a.kind],Color.white,.23f);
            a.shot.enabled=shotTime>=0 && shotTime<.92f;
            if(shotTime<0 || shotTime>1.04f)return;
            var spell=spells[a.kind];
            float angle=Mathf.Atan2(vec.y,vec.x)*Mathf.Rad2Deg-90+spell.rotation;
            if(a.kind==4)angle+=shotTime*390;
            float scale=a.side==0?.49f:a.kind==6?.36f:a.kind==3?.40f:a.kind==0?.52f:a.kind==4?.71f:a.kind==1?.72f:1.08f;
            a.shot.sprite=spell.At(shotTime);
            a.shot.transform.localRotation=Quaternion.Euler(0,0,angle);
            a.shot.transform.localScale=Vector3.one*scale;
            for(int i=0;i<=6;i++){
                float u=(shotTime-i*.016f)/.72f;
                var r=i==0?a.shot:a.trail[i-1];
                r.enabled=u>=0 && u<1;
                if(!r.enabled)continue;
                float bend=Mathf.Sin(u*Mathf.PI)*a.side*(.41f+.45f*Mathf.Sin(a.start*31));
                r.transform.localPosition=Vector2.Lerp(start,goal,u)+Vector2.right*bend;
                if(i==0)continue;
                r.sprite=spell.At(shotTime-i*.016f);
                r.sortingOrder=91-i;
                r.transform.localRotation=Quaternion.Euler(0,0,angle);
                r.transform.localScale=Vector3.one*(scale*(1-i*.075f));
                r.color=new Color(1,1,1,(7-i)*.047f);
            }
        }
        private void Actor(Arrival a,float time){
            float t=time-a.start;
            a.door.enabled=t>=0 && t<1.29f;
            if(a.door.enabled){
                float grow=Mathf.Clamp01(Mathf.Min(t*4,(1.29f-t)*2.3f));
                a.door.sprite=RiftDoor.Frame(a.kind==1 || a.kind==3,(int)(t*12)%12);
                a.door.transform.localScale=new Vector3(1.72f*grow,1.72f,1);
                a.door.color=Color.Lerp(Color.white,colors[a.kind],.37f);
            }
            a.actor.enabled=a.shadow.enabled=t>.25f;
            if(t<=.25f)return;
            bool hero=a.side==0;
            float dash=hero?1.1f:a.kind==2?.21f:a.kind==4?.56f:.43f;
            float u=Mathf.Clamp01((t-.25f)/dash);
            float v=1-(1-u)*(1-u);
            float step=Mathf.SmoothStep(0,1,(time-(hero?7.68f:8.25f+Mathf.Abs(a.end.x)*.055f))/(hero?.56f:.35f));
            var wait=hero?Vector2.down*3.62f:new Vector2(a.side*.51f,-.44f);
            var foot=Vector2.Lerp(a.from,a.end+wait*(1-step),v);
            if(hero){
                leaderGlow.enabled=step>.08f;
                leaderGlow.transform.localPosition=foot;
                leaderGlow.color=new Color(.97f,.77f,.53f,step*.83f);
                if(step>0 && step<1 && !dashSound){dashSound=true;SoundManager.PlayAudio("Teleport",.6f);}
            }
            a.shadow.transform.localPosition=foot;
            if(!hero && u<1){
                if(a.kind==3)foot.y+=Mathf.Sin(u*Mathf.PI)*1.16f;
                if(a.kind==4)foot.y+=Mathf.Sin(u*Mathf.PI)*.53f;
                if(a.kind==5)a.actor.enabled=u<.2f || u>.74f;
            }
            a.actor.transform.localPosition=foot;
            bool facing=u>=1 && (turned || t>dash+.56f);
            a.actor.flipX=a.side>0;
            float local=time-CastDelay(a);
            string state=facing?(local>11.04f?(a.kind==2 || a.kind==4 || a.kind==5?"BackhandUp":"ForehandUp"):local>10.14f?"PBAoEUp":"IdleUp"):u>=1?"IdleRight":hero?"RunDown":"DashRight";
            float pose=local>11.04f?Mathf.Clamp01((local-11.04f)*1.85f)*.95f:
                local>10.14f?Mathf.Clamp(.26f+(local-10.14f)*.22f,.26f,.37f):time*.97f+a.start;
            if(step>0 && step<1){state="RunUp";pose=step*.97f;}
            a.actor.sprite=Frame(state,u<1?u*.97f:pose);
            if(time>10.1f)Salvo(a,time);
            if(!hero && t<.38f && time>nextSound){SoundManager.PlayAudio("Teleport",.26f);nextSound=time+.69f;}
            if(t>2)return;
            for(int i=0;i<a.trail.Length;i++){
                var r=a.trail[i];float q=i/17f,life=t-.25f-q*dash;
                r.enabled=life>=0 && life<.47f;
                if(!r.enabled)continue;
                float f=1-life/.47f;
                var point=Vector2.Lerp(a.from,a.end,1-(1-q)*(1-q));
                float w=.22f,h=.14f,rotation=0;
                var color=Color.Lerp(colors[a.kind],Color.white,(i%4)*.16f);
                switch(a.kind){
                    case 0: // Flame trail
                        point.y+=life*1.55f;h=(.35f+i%4*.13f)*f;rotation=a.side*17;break;
                    case 1: // Leaning ice shards
                        h=.35f+(i%3)*.26f;w=.12f;rotation=a.side*33;point.y+=h*.28f;break;
                    case 2: // Forked flash
                        point.y+=.59f+Mathf.Sin(i*1.2f)*.28f;w=.63f;h=.09f;rotation=a.side*Mathf.Cos(i*1.2f)*47;break;
                    case 3: // Corkscrew gust
                        point.y+=.72f+Mathf.Sin(q*Mathf.PI)*1.16f+Mathf.Sin(i*1.28f)*.4f;
                        w=.53f;h=.083f;rotation=a.side*Mathf.Cos(i*1.28f)*35;break;
                    case 4: // Earth step
                        point.y+=Mathf.Sin((life/.47f)*Mathf.PI)*(.25f+i%3*.34f);w=.27f;h=.24f;rotation=life*220;break;
                    case 5: // Chaos rift
                        point.y+=.67f+Mathf.Cos(i)*.55f;rotation=45;w=h=.26f;break;
                    default: // A trail of clock ticks
                        point.y+=.71f+Mathf.Sin(q*6.28f)*.56f;point.x+=Mathf.Cos(q*6.28f)*.56f;
                        rotation=q*360;w=.25f;h=.072f;break;
                }
                color.a=f;r.color=color;r.transform.localPosition=point;
                r.transform.localRotation=Quaternion.Euler(0,0,rotation);
                float k=(a.kind==0?.59f:a.kind==3?.76f:.46f)*Mathf.Sqrt(f);
                r.transform.localScale=new Vector3(k*Mathf.Clamp(1+w-h,.64f,1.5f),k,1);
            }
        }
        private void OnDestroy(){
            if(terraceFloor!=null)Destroy(terraceFloor);
            foreach(var m in palettes)if(m!=null)Destroy(m);
            foreach(var s in plates)if(s!=null){Destroy(s.texture);Destroy(s);}
        }
    }
}

