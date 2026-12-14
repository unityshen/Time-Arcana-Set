using UnityEngine;

namespace ChaosFlame {
    // Rig the existing dial illustration at runtime. The table, eyes and hands
    // live in the same local coordinate system, independent of camera zoom.
    internal sealed class LastBackdrop:MonoBehaviour {
        private const int Cols=152, Rows=94;
        private readonly SpriteRenderer[] eyes=new SpriteRenderer[2];
        private Mesh mesh;
        private Material mat;
        // The collision walls start at 13 units from the centre of FinalBossArena.
        // The 12 gold hour marks on the illustration are just inside its raised lip.
        internal const float FloorRadius=13.25f;
        private const float Edge=13.72f,Unit=Edge/460f;
        private static Vector3 Map(float x,float y){
            float dx=x-835f,z=612f-y;
            // Undo perspective on the tabletop only. Its near half is deeper than its far half.
            float depth=z>244 ? Edge+(z-244)*Unit : z< -276 ? -Edge+(z+276)*Unit :
                Edge*z/(260f-z*.06154f);
            // Route the seam through the dark gap between the trailing
            // fingertips and the rim. Both hands keep their original aspect.
            float border=440+Ramp(y,539,552)*32;
            float outer=Ramp(Mathf.Abs(dx),border,border+9);
            float coat=Mathf.Lerp(Edge+(z-244)*Unit,depth,Ramp(y,646,928));
            return new Vector3(dx*Unit,Mathf.Lerp(depth,coat,outer));
        }
        private Vector3[] bind,verts;
        private Color32[] sourceColors,veiled;
        internal void Withdraw(float amount){
            if(mesh==null)return;
            for(int i=0;i<veiled.Length;i++){
                var c=sourceColors[i];
                float edge=Ramp(bind[i].magnitude,Edge+.02f,Edge+1.12f);
                c.a=(byte)(c.a*(1-edge*Mathf.Clamp01(amount)));
                veiled[i]=c;
            }
            mesh.colors32=veiled;
            foreach(var lens in eyes)lens.enabled=amount<.5f;
        }
        private Vector3[] weights;
        private float t,next,hand,staff,gaze,head;
        internal float flare,windup,recoil,fade;
        internal int pose=-1;
        private static float Ramp(float v,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,v));
        internal void Build(Vector2 center){
            transform.position=center;
            transform.localScale=Vector3.one;
            var voidSky=ElderArt.Part(transform,"Beyond the rim",LastArt.Pixel(),center,128,-6,true);
            voidSky.color=new Color(.055f,.033f,.079f);
            var sprite=ArcanaPixels.Frames("LastDial",1)[0];
            var tex=sprite.texture;
            var sky=gameObject.AddComponent<MeshRenderer>();
            mat=new Material(Shader.Find("Sprites/Default")){mainTexture=tex};
            sky.sharedMaterial=mat;
            sky.sortingLayerName="FloorDoodad2";sky.sortingOrder=-5;
            int n=(Cols+1)*(Rows+1),k=0;
            bind=new Vector3[n];verts=new Vector3[n];weights=new Vector3[n];
            var uv=new Vector2[n];var tris=new int[Cols*Rows*6];var colors=new Color32[n];
            for(int y=0;y<=Rows;y++)for(int x=0;x<=Cols;x++){
                int i=y*(Cols+1)+x;
                float u=x/(float)Cols,v=y/(float)Rows;
                uv[i]=new Vector2(u,v);
                bind[i]=Map(u*1672f,(1-v)*941f);
                colors[i]=new Color32(194,184,214,255);
                // Pivot at the shoulders. The sleeves flex but the dial stays fixed.
                float rim=Ramp(bind[i].magnitude,Edge+.08f,Edge+1.85f);
                float blend=Ramp(Mathf.Min(u,1-u),0,.046f)*Ramp(v,0,.046f);
                colors[i]=Color.Lerp(new Color(.055f,.033f,.079f,0),colors[i],blend);
                weights[i]=new Vector3(Ramp(u,.36f,.18f)*Ramp(v,.93f,.56f)*rim,
                                       Ramp(u,.68f,.83f)*Ramp(v,.99f,.77f)*rim,
                                       Ramp(bind[i].y,Edge+.1f,Edge+3f)*Ramp(Mathf.Abs(bind[i].x),14,5));
                if(x==Cols || y==Rows)continue;
                tris[k++]=i;tris[k++]=i+Cols+1;tris[k++]=i+1;
                tris[k++]=i+1;tris[k++]=i+Cols+1;tris[k++]=i+Cols+2;
            }
            mesh=new Mesh{name="Hands of the witness"};mesh.MarkDynamic();
            sourceColors=colors;veiled=new Color32[n];
            mesh.vertices=bind;mesh.uv=uv;mesh.colors32=colors;mesh.triangles=tris;
            gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            for(int i=0;i<2;i++)eyes[i]=ElderArt.Part(transform,"Lens",LastArt.Pixel(),Vector2.zero,1,-4,true);
            UpdatePose();
        }
        internal Vector2 Source(int index){
            if(index<2)return eyes[index].transform.position;
            return transform.TransformPoint(index==2?Map(359,523)+new Vector3(.30f,1)*hand:Map(1508,315)+new Vector3(-.21f,1)*staff);
        }
        private void UpdatePose(){
            float lift=windup*windup;
            hand=(pose==1?lift*.033f-recoil*.012f:0)+.0015f*Mathf.Sin(t*2.4f);
            staff=pose==2?lift*.036f-recoil*.011f:0;
            gaze=pose==0?windup:0;
            float unit=Unit*1672f;
            hand*=unit;staff*=unit;
            head=(fade*-.009f-gaze*.006f+flare*.002f)*unit;
            for(int i=0;i<verts.Length;i++){
                Vector3 v=bind[i];var w=weights[i];
                v.y+=head*w.z;
                v.x+=hand*w.x*.30f-staff*w.y*.21f;
                v.y+=hand*w.x+staff*w.y;
                verts[i]=v;
            }
            mesh.vertices=verts;
            mat.color=Color.Lerp(new Color(1,.99f,.99f),new Color(.56f,.43f,.64f),fade);
            for(int i=0;i<2;i++){
                var lens=eyes[i];
                lens.transform.localPosition=Map(i==0?754:916,236)+Vector3.up*head;
                lens.transform.localScale=new Vector3((.022f+.012f*gaze)*unit,(.0071f+.004f*flare)*unit,1);
                lens.color=new Color(1,.45f+.47f*Mathf.Max(gaze,flare),.97f,
                    (.43f+.13f*Mathf.Sin(t*2.8f)+Mathf.Max(gaze,flare)*.5f)*(1-fade));
            }
        }
        private void LateUpdate(){
            if(mesh==null)return;
            float dt=ChaosTimeStop.Active?0:Time.deltaTime;
            t+=dt;
            flare=Mathf.MoveTowards(flare,0,dt*1.6f);
            if(t>=next){next=t+.05f;UpdatePose();}
        }
        private void OnDestroy(){if(mesh!=null)Destroy(mesh);if(mat!=null)Destroy(mat);}
    }
}
