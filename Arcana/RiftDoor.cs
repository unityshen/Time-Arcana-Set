using UnityEngine;

namespace ChaosFlame
{
    // A narrow ink silhouette, muted violet lip, counter-rotating ribbons and paired notches.
    internal sealed class RiftDoor:MonoBehaviour
    {
        private static readonly Sprite[,] frames=new Sprite[2,12];
        private SpriteRenderer art;
        private bool left;
        private float age;
        internal void Open(SpriteRenderer r,bool entry){art=r;left=entry;}
        private void Update(){
            if(art==null || ChaosTimeStop.Active)return;
            age+=Time.deltaTime;
            art.sprite=Frame(left,(int)(age*11)%12);
            float grow=Mathf.SmoothStep(.25f,1,age/.16f);
            art.transform.localScale=new Vector3(1.74f*grow,1.74f,1);
        }
        internal static Sprite Frame(bool entry,int step){
            int k=entry?0:1;
            if(frames[k,step]!=null)return frames[k,step];
            const int w=30,h=44;
            var texture=new Texture2D(w,h,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[w*h];
            var edge=new Color32(29,20,38,255);
            var lip=new Color32(89,62,105,255);
            var light=new Color32(184,143,193,255);
            var glow=entry?new Color32(151,125,191,255):new Color32(188,121,164,255);
            var middle=entry?new Color32(92,72,135,255):new Color32(119,64,108,255);
            var dark=entry?new Color32(50,37,72,244):new Color32(64,34,68,244);
            float t=(entry?1:-1)*step*Mathf.PI/6;
            for(int j=0;j<h;j++)for(int i=0;i<w;i++){
                float x=i-14.5f,y=j-21.5f,u=x/8f,v=y/18f;
                float r=Mathf.Sqrt(u*u+v*v),a=Mathf.Atan2(v,u);
                Color32 c=default(Color32);
                float bands=Mathf.Cos(a*2+t-r*7);
                if(r<1.16f)c=edge;
                if(r<1.05f)c=Mathf.Cos(a*3-t)>.36f?lip:dark;
                if(r<.95f)c=middle;
                if(r<.84f)c=dark;
                if(r<.76f)c=bands>.58f?dark:new Color32(26,17,36,244);
                if(r>.71f && r<.93f && bands>.15f)c=glow;
                if(r<.66f && r>.35f && bands>.9f)c=middle;
                if(r>1.02f && r<1.18f && Mathf.Cos(a*6+t)>.78f)c=lip;
                float jewel=Mathf.Abs(x)+Mathf.Abs(Mathf.Abs(y)-18);
                if(jewel<4)c=edge;
                if(jewel<3)c=lip;
                if(jewel<2)c=(entry?y>0:y<0)?light:middle;
                float rune=Mathf.Abs(Mathf.Abs(x)-9)+Mathf.Abs(y);
                if(rune<3.1f)c=edge;
                if(rune<2)c=entry?light:glow;
                if(r>1.25f && r<1.45f && Mathf.Sin(7*a+t)>.975f && Mathf.Abs(y)<16)c=glow;
                pixels[j*w+i]=c;
            }
            texture.SetPixels32(pixels);texture.Apply(false,true);
            return frames[k,step]=Sprite.Create(texture,new Rect(0,0,w,h),Vector2.one*.5f,w,0,SpriteMeshType.FullRect);
        }
    }
}