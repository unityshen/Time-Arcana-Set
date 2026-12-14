using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace ChaosFlame
{
    // Use the game's original frame, hit lag and font for both Enemy and Player actors.
    internal sealed class ElderGauge:MonoBehaviour
    {
        private sealed class Row {
            internal Entity target;
            internal Image life,lag;
            internal Text name;
            internal Image[] seals=new Image[2];
            internal int max;
        }
        private static Sprite crystal,seal;
        // Five native pixels across. The dark bezel sits inside the skull's forehead.
        private static Sprite Seal(){
            if(seal!=null)return seal;
            var t=new Texture2D(5,5,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            var ink=new Color32(46,37,67,255);
            var metal=new Color32(163,131,190,255);
            var sand=new Color32(240,205,162,255);
            var hole=new Color32(0,0,0,0);
            var pattern=new[]{"01110","01210",".020.","01010","01110"};
            for(int y=0;y<5;y++)for(int x=0;x<5;x++){
                char v=pattern[y][x];t.SetPixel(x,y,v=='0'?ink:v=='1'?metal:v=='2'?sand:hole);
            }
            t.Apply();return seal=Sprite.Create(t,new Rect(0,0,5,5),Vector2.one*.5f,100);
        }
        private static Sprite Crystal(){
            if(crystal!=null)return crystal;
            var tex=new Texture2D(89,7,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            int[] bands={70,119,161,199,238,255,117};
            for(int x=0;x<89;x++)for(int y=0;y<7;y++){
                int c=bands[y];
                if(y>=4 && x%11==0)c=148;
                if(y==1 && x%11==0)c=218;
                tex.SetPixel(x,y,new Color(c/255f,c/255f,c/255f,1));
            }
            tex.Apply();
            return crystal=Sprite.Create(tex,new Rect(0,0,89,7),Vector2.one*.5f,100);
        }
        private GameObject canvas;
        private readonly List<Row> rows=new List<Row>(2);
        private List<Entity> actors;
        private int phase;
        internal void Label(string label){if(rows.Count>0)rows[0].name.text=label;}
        internal void Clear(){
            if(canvas!=null)Destroy(canvas);
            rows.Clear();
        }
        internal void Show(List<Entity> group,int stage,bool returned){
            Clear();actors=group;phase=stage;
            canvas=new GameObject("Hourglass HUD",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
            var c=canvas.GetComponent<Canvas>();c.renderMode=RenderMode.ScreenSpaceOverlay;c.sortingOrder=18;
            var scale=canvas.GetComponent<CanvasScaler>();scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution=new Vector2(1280,720);scale.matchWidthOrHeight=.5f;
            int count=Mathf.Min(group.Count,stage==2?2:1);
            for(int i=0;i<count;i++)
            {
                var bar=Instantiate(EnemyHealthBar.Prefab);
                bar.GetComponent<EnemyHealthBar>().enabled=false;
                bar.SetActive(true);
                var rect=(RectTransform)bar.transform;
                rect.SetParent(canvas.transform,false);
                rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);
                rect.sizeDelta=new Vector2(100,20);
                var frame=(RectTransform)rect.Find("HealthBarBG");
                rect.localScale=Vector3.one*(stage==2?2.75f:3.3f);
                var row=new Row{target=group[i],max=Mathf.Max(1,(int)group[i].health.healthStat.ModifiedValue)};
                row.name=rect.Find("EnemyName").GetComponent<Text>();
                row.name.text=stage==2?(i==0?ClockElderChoice.Text("昨日之影","Yesterday"):ClockElderChoice.Text("明日之影","Tomorrow")):
                    ClockElderChoice.Text("时间老人","Father Time");
                row.name.color=new Color(1,.9f,1);
                row.life=rect.Find("HealthBarFill").GetComponent<Image>();
                row.lag=rect.Find("HealthBarHurtFill").GetComponent<Image>();
                // The stock prefab uses top-anchored children. Centre on the actual meter.
                var center=rect.InverseTransformPoint(row.life.transform.TransformPoint(row.life.rectTransform.rect.center));
                rect.anchorMin=rect.anchorMax=new Vector2(.5f,0);
                rect.anchoredPosition=new Vector2(stage==2?(i==0?-164:164):0,77)-(Vector2)center*rect.localScale.x;
                row.life.sprite=row.lag.sprite=Crystal();
                row.life.type=row.lag.type=Image.Type.Filled;
                row.life.fillMethod=row.lag.fillMethod=Image.FillMethod.Horizontal;
                row.life.fillOrigin=row.lag.fillOrigin=0;
                row.life.color=stage==2?(i==0?new Color(1,.49f,.39f):new Color(1,.43f,.68f)):returned?new Color(.93f,.45f,.93f):new Color(.81f,.54f,1);
                row.lag.color=new Color(1,.8f,.53f);
                row.lag.fillAmount=1;
                rect.Find("ShieldBarFill").gameObject.SetActive(false);
                for(int side=0;side<2;side++){
                    var gem=new GameObject("Hour seal",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
                    var tr=gem.rectTransform;tr.SetParent(frame,false);
                    tr.anchorMax=tr.anchorMin=Vector2.one*.5f;tr.sizeDelta=Vector2.one*5f;
                    tr.anchoredPosition=new Vector2((side*2-1)*(frame.rect.width*.5f-6.5f),3.5f);
                    gem.sprite=Seal();row.seals[side]=gem;
                }
                foreach(var graphic in bar.GetComponentsInChildren<Graphic>())graphic.raycastTarget=false;
                rows.Add(row);
            }
        }
        private void LateUpdate(){
            foreach(var r in rows){
                int hp=r.target==null || r.target.health==null || !r.target.gameObject.activeInHierarchy?0:r.target.health.CurrentHealthValue;
                float f=Mathf.Clamp01((float)hp/r.max);
                r.life.fillAmount=f;r.lag.fillAmount=Mathf.MoveTowards(Mathf.Max(r.lag.fillAmount,f),f,Time.deltaTime*.62f);
                if(phase==1)for(int j=0;j<2;j++){
                    int lit=0;
                    for(int n=j+1;n<actors.Count;n+=2)if(actors[n]!=null && actors[n].health!=null && actors[n].health.CurrentHealthValue>0)lit++;
                    r.seals[j].color=lit==2?Color.white:lit==1?new Color(1,.68f,.32f):new Color(.35f,.28f,.48f,.65f);
                }
            }
        }
    }
}
