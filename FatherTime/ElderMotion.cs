using System.Collections.Generic;
using UnityEngine;

namespace ChaosFlame
{
    internal enum ElderPose { Rest,Stride,Raise,Cast,Kneel,Rush,Dizzy,Invoke,Recoil,Bow,Cut,Rise }

    internal static class ElderArt
    {
        private static Sprite[] fx;
        private static int Frame(float t)=>Mathf.Clamp((int)(t*12),0,11);
        internal static Sprite Fx(int row,float t){
            if(fx==null)fx=ArcanaPixels.Frames("Trial_ElderFx",72);
            return fx[12*row+Frame(t)];
        }
        internal static SpriteRenderer Part(Transform parent,string name,Sprite sprite,Vector2 pos,float width,int order,bool floor=false){
            return ClockElderArt.Place(parent,name,sprite,pos,width,floor,order);
        }
    }

    internal sealed class ElderMotion
    {
        private readonly KeeperRig body;
        private readonly SpriteRenderer glass,ward,power,shadow;
        private struct Sample{internal Vector2 pos;internal bool flip;internal Sprite pose;}
        private readonly Sample[] record=new Sample[120];
        private readonly SpriteRenderer[] echoes=new SpriteRenderer[4];
        private int head;
        private float last;
        internal Vector2 Feet {get;private set;}
        internal ElderMotion(Transform parent,Vector2 at,SpriteRenderer reference){
            body=new KeeperRig(parent,reference,10);
            glass=ElderArt.Part(parent,"Crown glass",KeeperRig.Glass??ClockElderArt.Glass,at,.75f,11);
            ward=ElderArt.Part(parent,"Gold guard",ElderArt.Fx(4,0),at,1.92f,6);
            power=ElderArt.Part(parent,"Conjuration",ElderArt.Fx(3,0),at,2.2f,9);
            shadow=ElderArt.Part(parent,"Footwork",ClockElderArt.Mark,at,1.1f,14,true);
            shadow.color=new Color(.13f,.07f,.17f,.57f);shadow.transform.localScale=new Vector3(1.1f,.46f,1);
            for(int i=0;i<4;i++){
                echoes[i]=ElderArt.Part(parent,"Fourth dimension",KeeperRig.Stand,at,.75f,5-i);
                echoes[i].color=new Color(.78f,.53f,1,.44f-i*.075f);
            }
            Hide();
        }
        internal void ShowBreak(Vector2 foot,float elapsed){
            glass.enabled=true;
            glass.transform.position=foot+Vector2.up*(2.93f+.055f*Mathf.Sin(8*elapsed));
            glass.transform.rotation=Quaternion.Euler(0,0,-360*elapsed);
            glass.color=Color.white;power.enabled=false;
        }
        internal void Hide(){
            body.Hide();glass.enabled=power.enabled=ward.enabled=shadow.enabled=false;
            foreach(var e in echoes)e.enabled=false;
            head=0;last=-1;
        }
        internal void Draw(Vector2 point,bool left,ElderPose pose,float t,float age,bool armored,bool recordTime,float spin=-1){
            Feet=point;shadow.enabled=true;
            shadow.transform.position=point;
            body.Draw(point,left,spin>=0 && pose==ElderPose.Raise?ElderPose.Invoke:pose,t);
            ward.enabled=armored;
            if(armored){
                ward.transform.position=point+Vector2.up*.84f;ward.sprite=ElderArt.Fx(4,Mathf.Repeat(age*.74f,1));
                ward.color=new Color(1,.82f,.41f,.46f);
            }
            glass.enabled=spin>=0;power.enabled=spin>=0;
            if(spin>=0){
                float lift=Mathf.SmoothStep(0,1,Mathf.Clamp01(spin*4));
                float drop=Mathf.SmoothStep(0,1,Mathf.Clamp01((spin-.81f)/.19f));
                float height=lift-.82f*drop;
                glass.transform.position=point+new Vector2((left?1:-1)*.76f*(1-height),.64f+2.43f*height);
                glass.color=new Color(1,1,1,1-drop);
                power.color=new Color(1,1,1,lift*(1-drop));
                glass.transform.rotation=Quaternion.Euler(0,0,360*Mathf.SmoothStep(0,1,spin));
                power.transform.position=glass.transform.position;power.sprite=ElderArt.Fx(3,spin);
            }
            if(!recordTime)return;
            if(last<0)last=age-.034f;
            while(age-last>=1f/30f){
                record[head++%record.Length]=new Sample{pos=point,pose=KeeperRig.Stand,flip=!left};
                last+=1f/30f;
            }
            for(int i=0;i<4;i++){
                int ix=head-1-(int)((1+i*.52f)*30);
                if(ix<0)continue;
                var s=record[ix%record.Length];var echo=echoes[i];
                echo.enabled=true;echo.transform.position=s.pos;echo.sprite=s.pose;echo.flipX=s.flip;
            }
        }
    }
}
