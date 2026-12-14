using UnityEngine;

namespace ChaosFlame {
    internal sealed partial class TerraceFilm {
        // Only draw actors in the private cutscene. No live hitboxes in the museum.
        private sealed class Flight {
            internal SpriteRenderer[] links;
            internal Sprite head,flash;
            internal Vector2 launch,goal,first,second;
            internal float start;
            internal int kind;
            internal Vector2 Path(float t){
                float v=1-t;
                return launch*(v*v*v)+first*(3*v*v*t)+second*(3*v*t*t)+goal*(t*t*t);
            }
        }
        private readonly Flight[] wings=new Flight[2];
        private readonly SpriteRenderer[] shards=new SpriteRenderer[8];
        private void BuildWings(){
            // A direct trip to the museum can unload every cached storm sprite.
            // Resolve the prefab renderer without instantiating a real attack.
            if(!art.ContainsKey("ShockDragon")){
                var prefab=ChaosBundle.Get("ShockDragon");
                if(prefab!=null)foreach(var r in prefab.GetComponentsInChildren<SpriteRenderer>(true)){
                    if(r.name!="ProjectileSprite" || r.sprite==null)continue;
                    art["ShockDragon"]=r.sprite;
                    break;
                }
            }
            for(int i=0;i<2;i++){
                bool fire=i==1;
                var caster=cast[fire?8:3];
                if(!art.TryGetValue(fire?"DragonArc_0":"ShockDragon",out var head))continue;
                var f=wings[i]=new Flight{
                    kind=fire?0:2,head=head,flash=head,links=new SpriteRenderer[20],
                    start=11.12f+CastDelay(caster),launch=caster.end+Vector2.up*1.39f,
                    first=fire?At(457,155):At(45,120),second=fire?At(420,12):At(127,18),
                    goal=At(fire?275:237,68)
                };
                if(!fire && art.TryGetValue("ShockDragonAlt",out var blink))f.flash=blink;
                for(int j=0;j<f.links.Length;j++){
                    f.links[j]=Make(fire?"Dragon arc":"Storm dragon",head,104-j);
                    f.links[j].enabled=false;
                }
            }
            for(int i=0;i<shards.Length;i++){
                var r=shards[i]=Make("Ice fan",spells[1].frames[0],89);
                r.enabled=false;
            }
        }
        private void DrawWings(float time){
            if(time<11.12f)return;
            foreach(var f in wings){
                if(f==null)continue;
                bool fire=f.kind==0;
                for(int i=0;i<f.links.Length;i++){
                    float v=i/(f.links.Length-1f);
                    float t=(time-f.start-i*.016f)/.745f;
                    var r=f.links[i];
                    r.enabled=t>=0 && t<1 && time<12.17f;
                    if(!r.enabled)continue;
                    var p=f.Path(t);
                    var d=(f.Path(t+.009f)-f.Path(t-.009f)).normalized;
                    var normal=new Vector2(-d.y,d.x);
                    float turn=Mathf.Sin(t*12.56f+time*7)*.34f*Mathf.Sin(t*Mathf.PI);
                    float wave=fire?Mathf.Sin(i*2.4f+time*20)*.14f:Mathf.Sin(i*2+time*30)*.22f;
                    r.transform.localPosition=p+normal*(turn+wave*v);
                    r.transform.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg-90);
                    float size=Mathf.SmoothStep(.43f,1,Mathf.Clamp01(t*6));
                    if(i==0){
                        r.sprite=(int)(time*19)%2==0?f.head:f.flash;
                        r.transform.localScale=Vector3.one*size*(fire?1.38f:1.44f);
                    }else{
                        r.sprite=spells[f.kind].At(time-i*.043f);
                        float taper=(1-v*.82f)*size;
                        r.transform.localScale=new Vector3(taper,taper*1.28f,1)*(fire?.64f:1.45f);
                        r.color=new Color(1,1,1,(1-v*.76f)*Mathf.Clamp01((12.14f-time)*7));
                    }
                }
            }
            for(int i=0;i<shards.Length;i++){
                int side=i<4?-1:1;
                float v=(i%4-1.5f);
                float t=(time-11.25f-.045f*Mathf.Abs(v))/.68f;
                var r=shards[i];r.enabled=t>=0 && t<1;
                if(!r.enabled)continue;
                var a=cast[i<4?9:16].end+Vector2.up*1.39f;
                var b=At(256+side*(38+v*11),73-9*v);
                var arc=new Vector2(v*1.08f,-.16f*v);
                var d=b-a+arc*(Mathf.PI*Mathf.Cos(t*Mathf.PI));
                r.transform.localPosition=Vector2.Lerp(a,b,t)+arc*Mathf.Sin(t*Mathf.PI);
                r.transform.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg-90+spells[1].rotation);
                r.transform.localScale=Vector3.one*(.51f-.05f*Mathf.Abs(v));
                r.sprite=spells[1].At(t);
            }
        }
    }
}
