using UnityEngine;
using System.Collections.Generic;

namespace ChaosFlame
{
    internal sealed class SandSeal:MonoBehaviour
    {
        private static Sprite[] levels;
        private static Sprite[] pieces;
        private static Sprite shade;
        private SpriteRenderer glass,shadow;
        private int maximum,last;
        private float flash;
        private bool broken;
        // Read only the 12 x 20 native glass at runtime. The game atlas is not CPU-readable.
        private static Color32[] ReadGlass(Sprite original){
            var temp=RenderTexture.GetTemporary(12,20,16,RenderTextureFormat.ARGB32);
            var prev=RenderTexture.active;
            var source=new GameObject("Glass sample").AddComponent<SpriteRenderer>();
            var cam=new GameObject("Glass sampler").AddComponent<Camera>();
            var copy=new Texture2D(12,20,TextureFormat.RGBA32,false);
            try{
                source.sprite=original;source.transform.position=new Vector3(1024,1024,0);
                cam.enabled=false;cam.orthographic=true;cam.orthographicSize=10f/16;cam.aspect=.60f;
                cam.transform.position=source.transform.position+new Vector3(0,1f/16,-5);
                cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Color.clear;cam.targetTexture=temp;
                cam.Render();RenderTexture.active=temp;
                copy.ReadPixels(new Rect(0,0,12,20),0,0);copy.Apply();return copy.GetPixels32();
            }finally{
                cam.targetTexture=null;RenderTexture.active=prev;RenderTexture.ReleaseTemporary(temp);
                Destroy(copy);Destroy(cam.gameObject);Destroy(source.gameObject);
            }
        }
        private static void Load(){
            if(levels!=null && levels[0]!=null)return;
            var native=KeeperRig.Glass;
            if(native==null){levels=new[]{ClockElderArt.Glass};pieces=new Sprite[0];return;}
            var px=ReadGlass(native);
            var grains=new List<int>();
            for(int y=13;y>=4;y--)for(int x=2;x<10;x++){
                var color=px[y*12+x];
                if(color.a>128 && color.r>color.b && (y>9 || y<8))grains.Add(y*12+x);
            }
            var sheet=new Texture2D(12*(grains.Count+1),20,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            levels=new Sprite[grains.Count+1];
            for(int i=0;i<=grains.Count;i++){
                sheet.SetPixels32(12*i,0,12,20,px);
                levels[grains.Count-i]=Sprite.Create(sheet,new Rect(12*i,0,12,20),new Vector2(.5f,.45f),16,0,SpriteMeshType.FullRect);
                if(i<grains.Count)px[grains[i]]=new Color32(87,117,136,132);
            }
            sheet.Apply(false,true);
            pieces=new Sprite[6];
            for(int i=0;i<6;i++)pieces[i]=Sprite.Create(sheet,new Rect(12*grains.Count+(i%2)*6,(i/2)*6,6,i>=4?8:6),Vector2.one*.5f,16);
        }
        internal static SandSeal Create(Transform root,Vector2 pos,int hp){
            Load();
            var obj=new GameObject("Sand seal");obj.transform.position=pos;
            var seal=obj.AddComponent<SandSeal>();obj.transform.SetParent(root,true);
            seal.maximum=seal.last=hp;
            seal.glass=ElderArt.Part(obj.transform,"Hourglass",KeeperRig.Glass??ClockElderArt.Glass,pos+Vector2.up*.74f,1.08f,5);
            if(shade==null){
                var npc=Resources.FindObjectsOfTypeAll<LoopNpc>();
                if(npc.Length>0)foreach(var r in npc[0].GetComponentsInChildren<SpriteRenderer>(true))
                    if(r.name=="NpcHourglassShadowSprite")shade=r.sprite;
            }
            seal.shadow=ElderArt.Part(obj.transform,"Glass shadow",shade??ClockElderArt.Mark,pos,1.24f,13,true);
            var scale=seal.shadow.transform.localScale;scale.y*=.4f;seal.shadow.transform.localScale=scale;
            seal.shadow.color=new Color(.06f,.04f,.1f,.64f);
            return seal;
        }
        internal void SetLife(int health){
            if(broken || last==health)return;
            last=health;flash=.12f;
            glass.sprite=levels[Mathf.Clamp(Mathf.CeilToInt((levels.Length-1)*health/(float)maximum),0,levels.Length-1)];
            if(health<=0)Break();
        }
        private void Update(){
            if(broken || flash<=0)return;
            flash=Mathf.Max(0,flash-Time.deltaTime);
            glass.transform.localPosition=new Vector3(Mathf.Sin(flash*92)*flash*.72f,.74f,0);
            glass.color=Color.Lerp(Color.white,new Color(1.6f,1.34f,1.85f),flash/.12f);
        }
        internal void Break(){
            if(broken)return;broken=true;
            transform.SetParent(null,true);
            glass.enabled=false;shadow.enabled=false;
            SoundManager.PlayWithDistAndSPR("ImpactChaos",transform.position,.4f);
            StartCoroutine(Crack());
        }
        private System.Collections.IEnumerator Crack(){
            var shards=new SpriteRenderer[pieces.Length];
            for(int i=0;i<shards.Length;i++)shards[i]=ElderArt.Part(transform,"Shards",pieces[i],transform.position,.54f,7);
            for(float t=0;t<.47f;t+=Time.deltaTime){
                for(int i=0;i<shards.Length;i++){
                    float sign=(i%2==0?-1:1),row=i/2;
                    var r=shards[i];
                    r.transform.localPosition=new Vector3(sign*(.27f+t*(1.3f+.65f*row)),.18f+.55f*row+2*t-10*t*t,0);
                    r.transform.rotation=Quaternion.Euler(0,0,-sign*t*(160+90*row));
                    r.color=new Color(1,1,1,Mathf.Clamp01((.47f-t)*4));
                }
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
