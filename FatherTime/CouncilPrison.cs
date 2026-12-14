using System.Collections.Generic;
using UnityEngine;

namespace ChaosFlame {
    internal sealed partial class ClockElderTrial {
        private Sprite[] currents;
        private SpriteRenderer[] tongues;
        private void Enclose(){
            currents=null; tongues=null;
            if(round!=2 && round!=4)return;
            var list=new List<Sprite>();
            var sheet=ChaosBundle.GetWithSubAssets<Sprite>(round==4?"Tornado":"Fire");
            if(sheet!=null)foreach(var s in sheet){
                if(s==null)continue;
                int frame;
                if(round==2?s.name.StartsWith("NewFire_"):
                    s.name.StartsWith("Tornado_") && int.TryParse(s.name.Substring(8),out frame) && frame>=3 && frame<=7)list.Add(s);
            }
            if(list.Count==0)return;
            list.Sort((a,b)=>string.CompareOrdinal(a.name,b.name));
            currents=list.ToArray();
            if(round!=2)return;
            // Flames behind the shoulders, then two tongues at the front lip.
            tongues=new SpriteRenderer[5];
            for(int i=0;i<tongues.Length;i++){
                var fire=tongues[i]=ElderArt.Part(prison.transform,"Cinder",currents[0],center,1,i<3?5:28);
                fire.flipX=(i&1)!=0;
            }
        }
        private void DrawPrison(int hp){
            float open=Mathf.SmoothStep(.3f,1,cycle/.28f);
            var at=center+Vector2.right*(hurtBeat*Mathf.Sin(cycle*90));
            float alpha=.56f+.44f*hp/(float)sealMax;
            if(currents==null){
                prison.sprite=LastArt.Prison(round,(int)(cycle*10));
                prison.transform.localScale=Vector3.one*((round==3?5.5f:2.95f)*open);
                prison.transform.position=at;
                prison.color=new Color(1,1,1,alpha);
            }else if(round==4){
                var frame=currents[(int)(cycle*13)%currents.Length];
                prison.sprite=frame;
                var bounds=frame.bounds;
                var scale=new Vector3(2.97f/bounds.size.x,3.11f/bounds.size.y,1)*open;
                prison.transform.localScale=scale;
                prison.transform.position=(Vector3)(at+Vector2.up*(1.36f*open))-Vector3.Scale(bounds.center,scale);
                prison.color=new Color(.83f,1,1,alpha*.69f);
            }else{
                prison.enabled=false;
                prison.transform.position=at;
                prison.transform.localScale=Vector3.one*open;
                for(int i=0;i<tongues.Length;i++){
                    var child=tongues[i];
                    child.sprite=currents[((int)(cycle*12)+i*3)%currents.Length];
                    var bounds=child.sprite.bounds;
                    float h=i<3?(i==1?2.97f:2.41f):1.03f;
                    var scale=new Vector3((i<3?1.39f:1.15f)/bounds.size.x,h/bounds.size.y,1);
                    child.transform.localScale=scale;
                    child.transform.localPosition=new Vector3(i<3?(i-1)*.56f:(i-3.5f)*.73f,h*.5f-.14f,0)-Vector3.Scale(bounds.center,scale);
                    child.color=new Color(1,.86f,.65f,alpha*(i<3?.92f:.78f));
                }
            }
        }
    }
}
