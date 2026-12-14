using UnityEngine;

namespace ChaosFlame {
    // The texture and the hit test share the same half-open intervals.
    // The minute and hour hands intentionally remain solid.
    internal static class BrokenSecond {
        internal const float Length=13.05f;
        internal const int Width=184;
        private const int GapA=46,ResumeA=78,GapB=107,ResumeB=140;
        internal static bool Solid(int x){
            return (uint)x<Width && (x<GapA || (x>=ResumeA && x<GapB) || x>=ResumeB);
        }
        internal static int FaceDistance(int x){
            if(x<GapA)return GapA-1-x;
            if(x<GapB)return Mathf.Min(x-ResumeA,GapB-1-x);
            return x-ResumeB;
        }
        internal static bool Hits(Vector2 relative,float angle,float swept){
            float radius=relative.magnitude;
            if(radius<1.25f || radius>=Length || !Solid(Mathf.FloorToInt(radius*Width/Length)))
                return false;
            // Test the entire swept angle in one pass, including crossings of 0.
            // A capsule on each end would intrude into the open radial corridors.
            float bearing=Mathf.Atan2(relative.y,relative.x)*Mathf.Rad2Deg;
            float distance=Mathf.Abs(Mathf.DeltaAngle(angle-swept*.5f,bearing));
            return distance<=Mathf.Abs(swept)*.5f+Mathf.Asin(.28f/radius)*Mathf.Rad2Deg;
        }
    }
}
