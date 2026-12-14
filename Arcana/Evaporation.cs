using UnityEngine;

namespace ChaosFlame
{
    // The horizon flipbook first contracts at frame 207 of 240. A single
    // dynamic mesh carries the ion heads and their tapering wakes.
    internal sealed class Evaporation : MonoBehaviour
    {
        private const float Shrink=207f/24f;
        private const int Capacity=320;
        private struct Ion
        {
            internal Vector2 direction;
            internal float distance,speed,life,age,width;
            internal bool contact;
        }
        private readonly Ion[] ions=new Ion[Capacity];
        private readonly Vector3[] vertices=new Vector3[Capacity*12];
        private readonly Color32[] colors=new Color32[Capacity*12];
        private Mesh mesh;
        private Material material;
        private int emitted,count,used;
        private bool dispersing;
        private System.Action<Vector2,Vector2,float> strike;

        private void Init()
        {
            mesh=new Mesh{name="White electron spray"};
            mesh.MarkDynamic();
            mesh.vertices=vertices;
            mesh.colors32=colors;
            int[] indices=new int[Capacity*18];
            for(int i=0;i<Capacity*3;i++){
                int v=i*4,j=i*6;
                indices[j]=v;indices[j+1]=v+1;indices[j+2]=v+2;
                indices[j+3]=v;indices[j+4]=v+2;indices[j+5]=v+3;
            }
            mesh.triangles=indices;
            mesh.bounds=new Bounds(Vector3.zero,new Vector3(60,60,1));
            gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            material=new Material(Shader.Find("Sprites/Default")){mainTexture=Texture2D.whiteTexture};
            var renderer=gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.sortingLayerName="Overlay";renderer.sortingOrder=18;
        }

        internal void Advance(float age,float dt)
        {
            if(age<Shrink || dispersing)return;
            if(mesh==null)Init();
            float t=Mathf.InverseLerp(Shrink,10f,age);
            float heat=t*t*t;
            // Integral emission count keeps the last instant visible even at low frame rates.
            int goal=Mathf.FloorToInt(14*t+30*t*t+92*heat*heat);
            while(emitted<goal)Emit(heat,false);
            Draw(dt);
        }

        private void Emit(float heat,bool flash)
        {
            float angle=emitted++*2.399963f;
            float k=Mathf.Repeat(emitted*.618034f,1f);
            float depth=.48f+.52f*Mathf.Abs(Mathf.Sin(emitted*3.76f));
            ions[count++]=new Ion{
                direction=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle)),
                distance=flash?0:.51f*(1-heat),
                contact=flash && strike!=null,
                speed=flash && strike!=null ? (1.85f+.85f*depth)/(.46f+.33f*(1-k)) : depth*(flash?12+19*k:3.5f+heat*(12+12*k)),
                width=.046f+.05f*k,life=.46f+.33f*(1-k)
            };
        }

        internal void Finish(System.Action<Vector2,Vector2,float> onFlash=null)
        {
            strike=onFlash;
            dispersing=true;
            transform.SetParent(null,true);
            for(int i=0;i<104;i++)Emit(1,true);
            Draw(.009f);
        }

        private void Update()
        {
            if(!dispersing || ChaosTimeStop.Active)return;
            Draw(Time.deltaTime);
            if(count==0)Destroy(gameObject);
        }

        private void Draw(float dt)
        {
            int previous=used;
            used=0;
            for(int i=count-1;i>=0;i--){
                Ion p=ions[i];
                p.age+=dt;
                if(p.age>=p.life){ions[i]=ions[--count];continue;}
                p.distance+=p.speed*dt;
                if(p.contact){
                    Vector2 origin=transform.position;
                    strike(origin+p.direction*(p.distance-p.speed*dt),origin+p.direction*p.distance,p.width);
                }
                ions[i]=p;
                float fade=1-Mathf.SmoothStep(0,1,p.age/p.life);
                Vector2 head=p.direction*p.distance;
                Vector2 normal=new Vector2(-p.direction.y,p.direction.x)*p.width;
                float tail=Mathf.Min(p.distance,.047f*p.speed);
                Strip(head-p.direction*tail,head,normal*.37f,0,178*fade);
                Strip(head-p.direction*p.width*1.7f,head+p.direction*p.width,normal*1.32f,16*fade,60*fade);
                Strip(head-p.direction*p.width,head+p.direction*p.width*.52f,normal*.63f,246*fade,255*fade);
            }
            if(previous>used)System.Array.Clear(colors,used,previous-used);
            mesh.vertices=vertices;mesh.colors32=colors;
        }

        private void Strip(Vector2 a,Vector2 b,Vector2 normal,float startAlpha,float endAlpha)
        {
            vertices[used]=a-normal;vertices[used+1]=a+normal;
            vertices[used+2]=b+normal;vertices[used+3]=b-normal;
            colors[used]=colors[used+1]=new Color32(195,225,255,(byte)startAlpha);
            colors[used+2]=colors[used+3]=new Color32(255,255,255,(byte)endAlpha);
            used+=4;
        }
        private void OnDestroy(){
            if(mesh!=null)Destroy(mesh);
            if(material!=null)Destroy(material);
        }
    }
}
