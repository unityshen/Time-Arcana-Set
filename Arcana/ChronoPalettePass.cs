using UnityEngine;

// Match the game's postprocessing path. Keep the source image live so moving players
// and every hit animation are graded together, at the resolution chosen by the game.
namespace ChaosFlame
{
    public sealed class ChronoPalettePass : MonoBehaviour
    {
        internal ChronoStopEffect Owner;
        private const float FrontDuration = 0.38f;
        private Camera sceneCamera;
        private Material desaturate, frozen, impact, copy;
        private Texture2D neutralRamp, frozenRamp, impactRamp;

        // Ink, night blue, violet stone, pale lilac. The impact reverses the light
        // direction of the same palette without putting a white flash over the HUD.
        private static readonly Color32[] FrozenColors = {
            new Color32(5, 6, 13, 255), new Color32(45, 43, 64, 255),
            new Color32(84, 80, 105, 255), new Color32(123, 117, 144, 255),
            new Color32(162, 155, 177, 255), new Color32(209, 198, 214, 255),
            new Color32(249, 237, 244, 255)
        };
        private static readonly Color32[] ImpactColors = {
            new Color32(187, 158, 210, 255), new Color32(154, 112, 193, 255),
            new Color32(119, 75, 161, 255), new Color32(87, 44, 125, 255),
            new Color32(57, 25, 86, 255), new Color32(32, 17, 53, 255),
            new Color32(19, 12, 35, 255)
        };

        private void Awake()
        {
            sceneCamera = GetComponent<Camera>();
            Shader grade = Shader.Find("Hidden/ColorCorrectionCurvesSimple");
            Shader texture = Shader.Find("Sprites/Default");
            if (grade == null || !grade.isSupported || texture == null || !texture.isSupported) return;
            neutralRamp = MakeRamp(null);
            frozenRamp = MakeRamp(FrozenColors);
            impactRamp = MakeRamp(ImpactColors);
            desaturate = CreateGrade(grade, neutralRamp, 0.63f);
            frozen = CreateGrade(grade, frozenRamp, 1f);
            impact = CreateGrade(grade, impactRamp, 1f);
            copy = new Material(texture) { hideFlags = HideFlags.HideAndDontSave };
        }

        private static Texture2D MakeRamp(Color32[] colors)
        {
            var tex = new Texture2D(256, 4, TextureFormat.RGBA32, false, true);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[256 * 4];
            for (int i = 0; i < 256; i++)
            {
                Color32 c = new Color32((byte)i, (byte)i, (byte)i, 255);
                if (colors != null)
                {
                    float amount = i * (colors.Length - 1) / 255f;
                    int lo = Mathf.Min((int)amount, colors.Length - 2);
                    c = Color32.Lerp(colors[lo], colors[lo + 1], amount - lo);
                }
                pixels[i] = new Color32(c.r, c.r, c.r, 255);
                pixels[256 + i] = new Color32(c.g, c.g, c.g, 255);
                pixels[512 + i] = new Color32(c.b, c.b, c.b, 255);
                pixels[768 + i] = new Color32(255, 255, 255, 255);
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private static Material CreateGrade(Shader shader, Texture2D ramp, float saturation)
        {
            var mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            mat.SetTexture("_RgbTex", ramp);
            mat.SetFloat("_Saturation", saturation);
            return mat;
        }

        private static RenderTexture Scratch(RenderTexture source)
        {
            RenderTexture result = RenderTexture.GetTemporary(source.width, source.height, 0, source.format);
            result.filterMode = FilterMode.Point;
            return result;
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (Owner == null || copy == null || (Owner.Releasing && Owner.Age >= FrontDuration))
            {
                Graphics.Blit(source, destination);
                return;
            }
            RenderTexture grey = Scratch(source), stopped = null, rim = null;
            try
            {
                Graphics.Blit(source, grey, desaturate);
                if (Owner.Age >= FrontDuration)
                {
                    Graphics.Blit(grey, destination, frozen);
                    return;
                }
                stopped = Scratch(source);
                rim = Scratch(source);
                Graphics.Blit(grey, stopped, frozen);
                Graphics.Blit(grey, rim, impact);
                bool thaw = Owner.Releasing;
                Graphics.Blit(thaw ? stopped : source, destination);
                RenderTexture.active = destination;
                DrawFront(source,rim,thaw ? source : stopped,Owner.WaveOrigin);
                if(Owner.Paired)DrawFront(source,rim,thaw ? source : stopped,Owner.OtherOrigin);
            }
            finally
            {
                RenderTexture.ReleaseTemporary(grey);
                if (stopped != null) RenderTexture.ReleaseTemporary(stopped);
                if (rim != null) RenderTexture.ReleaseTemporary(rim);
            }
        }

        private void DrawFront(RenderTexture source, Texture crest, Texture behind,Vector3 world)
        {
            Vector3 center = sceneCamera.WorldToViewportPoint(world);
            int rows = Mathf.Clamp(Mathf.RoundToInt(sceneCamera.orthographicSize * 2 * CameraController.pixelsPerUnit), 96, 432);
            int cols = Mathf.Max(1, Mathf.RoundToInt(rows * (float)source.width / source.height));
            Vector2 origin = new Vector2(Mathf.Round(center.x * cols), Mathf.Round(center.y * rows));
            float farX = Mathf.Max(Mathf.Abs(origin.x), Mathf.Abs(cols - origin.x));
            float farY = Mathf.Max(Mathf.Abs(origin.y), Mathf.Abs(rows - origin.y));
            float maximum = Mathf.Sqrt(farX * farX + farY * farY);
            float t = Mathf.Clamp01(Owner.Age / FrontDuration);
            float radius = Mathf.Lerp(4,maximum+32,1f-(1f-t)*(1f-t));
            GL.PushMatrix();
            try
            {
                GL.LoadOrtho();
                PaintRows(behind, radius, origin, rows, cols, Band.Interior);
                PaintRows(behind, radius, origin, rows, cols, Band.Refraction);
                PaintRows(behind, radius, origin, rows, cols, Band.Fracture);
                PaintRows(crest, radius, origin, rows, cols, Band.Glint);
            }
            finally { GL.PopMatrix(); }
        }

        private enum Band { Interior, Refraction, Fracture, Glint }

        private void PaintRows(Texture texture, float radius, Vector2 center, int rows, int cols, Band band)
        {
            copy.mainTexture = texture;
            if (!copy.SetPass(0)) return;
            GL.Begin(GL.QUADS);
            GL.Color(Color.white);
            int first = Mathf.Max(0, Mathf.FloorToInt(center.y - radius));
            int last = Mathf.Min(rows, Mathf.CeilToInt(center.y + radius));
            for (int row = first; row < last; row++)
            {
                float dy = row + 0.5f - center.y;
                float half = HalfSpan(radius, dy);
                float fold = 2f * Mathf.Sin(dy * 0.085f) + 1.5f * Mathf.Sin(dy * 0.19f);
                float axis = center.x + fold;
                if (band == Band.Interior)
                {
                    DrawStrip(axis-half, axis+half, row, rows, cols, 0, 0);
                    continue;
                }
                DrawEdge(-1, half, dy, axis, radius, row, rows, cols, band);
                DrawEdge(1, half, dy, axis, radius, row, rows, cols, band);
            }
            GL.End();
        }

        // Refract the actual scenery. A shelf, a tile seam or a spell silhouette visibly
        // splits as the front crosses it; featureless darkness stays dark.
        private static void DrawEdge(int side, float half, float dy, float axis, float radius,
            int row, int rows, int cols, Band band)
        {
            float angle = Mathf.Atan2(dy, side * half);
            float facet = Mathf.Sin(angle * 5f + radius * 0.013f + 0.8f * Mathf.Sin(3f * angle));
            float width = 7.5f + 4f * facet;
            float offset = 0;
            float normalX = side * half / radius;
            float normalY = dy / radius;
            float shiftX, shiftY;
            if (band == Band.Refraction)
            {
                // Three- to six-texel radial shear, snapped in the game's 16 px world grid.
                float displacement = 4.5f + 1.5f * facet;
                shiftX = normalX * displacement;
                shiftY = normalY * displacement;
            }
            else if (band == Band.Fracture)
            {
                // The trailing sliver slips in the opposite direction on the wider facets.
                if (facet < -0.2f) return;
                offset = width + 1;
                width = 1.5f + 1.1f * facet;
                shiftX = -2.5f * normalX;
                shiftY = -2.5f * normalY;
            }
            else
            {
                // Only a few broken facets catch pale light. The rest is unoutlined.
                float light = facet + 0.50f * Mathf.Sin(angle * 11f - radius * 0.017f);
                if (light < 0.94f) return;
                offset = Mathf.Round(1.5f + facet);
                width = light > 1.23f ? 1.6f : 0.85f;
                shiftX = 3 * normalX;
                shiftY = 3 * normalY;
            }
            float outer = radius - offset;
            if (outer <= Mathf.Abs(dy)) return;
            float a = axis + side * HalfSpan(outer, dy);
            float b = axis + side * HalfSpan(Mathf.Max(0, outer-width), dy);
            DrawStrip(Mathf.Min(a,b), Mathf.Max(a,b), row, rows, cols,
                Mathf.RoundToInt(shiftX), Mathf.RoundToInt(shiftY));
        }

        private static float HalfSpan(float radius, float dy)
        {
            return Mathf.Sqrt(Mathf.Max(0, radius * radius - dy * dy));
        }

        private static void DrawStrip(float left, float right, int row, int rows, int cols, int shiftX, int shiftY)
        {
            float x0 = Mathf.Clamp(Mathf.Round(left), 0, cols) / cols;
            float x1 = Mathf.Clamp(Mathf.Round(right), 0, cols) / cols;
            if (x1 <= x0) return;
            float y0 = (float)row / rows, y1 = (float)(row+1) / rows;
            float du = (float)shiftX / cols, dv = (float)shiftY / rows;
            Corner(x0,y0,du,dv); Corner(x1,y0,du,dv); Corner(x1,y1,du,dv); Corner(x0,y1,du,dv);
        }

        private static void Corner(float x, float y, float du, float dv)
        {
            GL.TexCoord2(Mathf.Clamp01(x+du), Mathf.Clamp01(y+dv));
            GL.Vertex3(x,y,0.1f);
        }

        private void OnDestroy()
        {
            Destroy(desaturate); Destroy(frozen); Destroy(impact); Destroy(copy);
            Destroy(neutralRamp); Destroy(frozenRamp); Destroy(impactRamp);
        }
    }
}
