using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace ChaosFlame
{
    // Stretch native terrain before the game connects doors and builds walls.
    internal sealed class ExpandedCombatRoom
    {
        private static readonly Dictionary<TileGrid, ExpandedCombatRoom> cache = new Dictionary<TileGrid, ExpandedCombatRoom>();
        private readonly int[] rows;
        private readonly int[] cols;
        internal readonly TileGrid Grid;

        internal static void Clear() { cache.Clear(); }
        internal static ExpandedCombatRoom Get(TileGrid source)
        {
            ExpandedCombatRoom result;
            if (!cache.TryGetValue(source, out result))
            {
                result = new ExpandedCombatRoom(source);
                cache.Add(source, result);
            }
            return result;
        }

        private ExpandedCombatRoom(TileGrid source)
        {
            var fixedRows = new bool[source.RowCount];
            var fixedCols = new bool[source.ColCount];
            for (int r = 0; r < source.RowCount; r++)
                for (int c = 0; c < source.ColCount; c++)
                    // Preserve the native dash span in both axes. Spend the extra tiles on solid ground.
                    if (source[r, c] != null && (source[r, c].connection != Tile.ConnectionType.None ||
                        source[r,c].terrain == Tile.TerrainType.Pit))
                        fixedRows[r] = fixedCols[c] = true;
            rows = Boundaries(fixedRows);
            cols = Boundaries(fixedCols);
            Grid = new TileGrid(rows[rows.Length - 1], cols[cols.Length - 1]);
            for (int r = 0; r < source.RowCount; r++)
                for (int c = 0; c < source.ColCount; c++)
                {
                    Tile tile = source[r, c];
                    if (tile == null) continue;
                    for (int y = rows[r]; y < rows[r + 1]; y++)
                        for (int x = cols[c]; x < cols[c + 1]; x++)
                            Grid[y, x] = new Tile(tile);
                }
        }

        private static int[] Boundaries(bool[] fixedCells)
        {
            int n = fixedCells.Length;
            var edges = new int[n + 1];
            if (n == 0) return edges;
            fixedCells[0] = fixedCells[n - 1] = true;
            int expandable = 0;
            foreach (bool fixedCell in fixedCells) if (!fixedCell) expandable++;
            int extra = Mathf.RoundToInt(n * (Mathf.Sqrt(2f) - 1f));
            int seen = 0;
            for (int i = 0; i < n; i++)
            {
                if (!fixedCells[i]) seen++;
                edges[i + 1] = i + 1 + (expandable == 0 ? 0 : seen * extra / expandable);
            }
            return edges;
        }

        private static float Map(float value, int[] edges)
        {
            int i = Mathf.Clamp(Mathf.FloorToInt(value), 0, edges.Length - 2);
            return edges[i] + (value - i) * (edges[i + 1] - edges[i]);
        }

        private Vector3 MapLocal(Vector3 local)
        {
            local.x = Map(local.x, cols);
            local.y = -Map(-local.y, rows);
            return local;
        }

        private struct ColliderBoundsRecord
        {
            internal BoxCollider2D Collider;
            internal Vector3 LocalMin;
            internal Vector3 LocalMax;
        }

        internal void Apply(Room room)
        {
            room.tileGrid = Grid;
            room.SetConnectionInfo();

            var targets = new List<Transform>();
            var originalLocals = new List<Vector3>();
            var seen = new HashSet<Transform>();
            var survivalBoxes = new List<ColliderBoundsRecord>();

            foreach (Transform group in room.transform)
            {
                if (group.name == "Meshes" || group.name == "Colliders") continue;

                foreach (SurvivalRoom sr in group.GetComponentsInChildren<SurvivalRoom>(true))
                {
                    if (sr == null) continue;
                    foreach (BoxCollider2D box in sr.GetComponents<BoxCollider2D>())
                    {
                        if (box == null) continue;
                        Vector3 centerLocal = room.transform.InverseTransformPoint(sr.transform.TransformPoint(box.offset));
                        Vector3 half = new Vector3(box.size.x * 0.5f, box.size.y * 0.5f, 0f);
                        survivalBoxes.Add(new ColliderBoundsRecord
                        {
                            Collider = box,
                            LocalMin = centerLocal - half,
                            LocalMax = centerLocal + half
                        });
                    }
                }

                foreach (Transform obj in group)
                {
                    AddTarget(room.transform, obj, targets, originalLocals, seen);
                    CollectNestedPlacedNodes(room.transform, obj, targets, originalLocals, seen);
                }
            }

            for (int i = 0; i < targets.Count; i++)
                targets[i].position = room.transform.TransformPoint(MapLocal(originalLocals[i]));

            for (int i = 0; i < survivalBoxes.Count; i++)
            {
                BoxCollider2D box = survivalBoxes[i].Collider;
                if (box == null) continue;
                Vector3 mappedMin = MapLocal(survivalBoxes[i].LocalMin);
                Vector3 mappedMax = MapLocal(survivalBoxes[i].LocalMax);
                Vector3 mappedCenterWorld = room.transform.TransformPoint((mappedMin + mappedMax) * 0.5f);
                box.offset = box.transform.InverseTransformPoint(mappedCenterWorld);
                box.size = new Vector2(Mathf.Abs(mappedMax.x - mappedMin.x), Mathf.Abs(mappedMax.y - mappedMin.y));
            }
        }

        private static void AddTarget(Transform roomTrans, Transform node, List<Transform> targets, List<Vector3> locals, HashSet<Transform> seen)
        {
            if (node != null && seen.Add(node))
            {
                targets.Add(node);
                locals.Add(roomTrans.InverseTransformPoint(node.position));
            }
        }

        private static void CollectNestedPlacedNodes(Transform roomTrans, Transform parent, List<Transform> targets, List<Vector3> locals, HashSet<Transform> seen)
        {
            // Do not split composite prefabs (enemies, NPC sprites, destructibles, walls, hazards).
            if (parent.GetComponent<Entity>() != null || parent.GetComponent<RetractableWall>() != null
                || parent.GetComponent<Hazard>() != null || parent.GetComponent<Portal>() != null)
                return;

            foreach (Transform child in parent)
            {
                if (child.GetComponent<SurvivalRoom>() != null
                    || child.GetComponent<EnemyFactory>() != null
                    || child.GetComponent<Enemy>() != null
                    || child.GetComponent<RetractableWall>() != null
                    || child.name == "Checkpoint")
                {
                    AddTarget(roomTrans, child, targets, locals, seen);
                }
                CollectNestedPlacedNodes(roomTrans, child, targets, locals, seen);
            }
        }
    }
    // This Unity release uses 16-bit mesh indices. Keep UV lookup on the entire floor
    // so the tileset still sees adjacent walls across a chunk boundary.
    [HarmonyPatch(typeof(MeshGenerator), nameof(MeshGenerator.GenerateMeshes))]
    internal static class ExpandedFloorMeshes
    {
        private const int MaxQuads = 16000;

        private static bool Prefix(TileGrid tileGrid, Transform parentTrans, string forceTileSet, bool createChildContainer)
        {
            if (!ChaosPlazaElders.AtlasActive || tileGrid != Level.tileGrid || tileGrid.layerVertexData == null ||
                !tileGrid.layerVertexData.Values.Any(layer => layer.vertices.Length > MaxQuads * 4)) return true;

            var parent = createChildContainer ? Globals.FindOrCreateGameObject("Meshes", parentTrans).transform : parentTrans;
            foreach (string layer in Tile.tileLayerNames)
            {
                var data = tileGrid.layerVertexData[layer];
                var root = MeshGenerator.CreateLayerMeshObj(layer, parent);
                if (data.vertices.Length <= MaxQuads * 4)
                {
                    var native = MeshGenerator.CreateLayerMesh(tileGrid, layer, forceTileSet);
                    root.First.sharedMesh = native.First;
                    root.Second.sharedMaterials = native.Second;
                    root.First.gameObject.AddComponent<AtlasMeshOwner>().mesh = native.First;
                    continue;
                }
                var uv = MeshGenerator.InitUVs(tileGrid, layer, forceTileSet);
                var colors = MeshGenerator.InitColors(data.vertices.Length, tileGrid, layer);
                foreach (var materialGroup in data.subMeshIndices)
                {
                    var material = TileSet.GetTileSet(materialGroup.Key).material;
                    var indices = materialGroup.Value;
                    for (int first = 0; first < indices.Count; first += MaxQuads)
                    {
                        int count = Mathf.Min(MaxQuads, indices.Count - first);
                        var verts = new Vector3[count * 4];
                        var localUV = new Vector2[verts.Length];
                        var localColors = new Color[verts.Length];
                        for (int q = 0; q < count; q++)
                        {
                            int offset = indices[first + q];
                            System.Array.Copy(data.vertices, offset, verts, q * 4, 4);
                            System.Array.Copy(uv, offset, localUV, q * 4, 4);
                            System.Array.Copy(colors, offset, localColors, q * 4, 4);
                        }
                        var mesh = new Mesh();
                        mesh.vertices = verts;
                        mesh.uv = localUV;
                        mesh.colors = localColors;
                        mesh.normals = MeshGenerator.InitNormals(verts.Length);
                        mesh.triangles = MeshGenerator.InitTriangles(count);
                        var part = new GameObject(layer + " " + root.First.transform.childCount);
                        part.transform.SetParent(root.First.transform, false);
                        part.layer = root.First.gameObject.layer;
                        part.AddComponent<MeshFilter>().sharedMesh = mesh;
                        var renderer = part.AddComponent<MeshRenderer>();
                        renderer.sortingLayerName = root.Second.sortingLayerName;
                        renderer.sharedMaterial = material;
                        part.AddComponent<AtlasMeshOwner>().mesh = mesh;
                    }
                }
            }
            return false;
        }
    }

    internal sealed class AtlasMeshOwner : MonoBehaviour
    {
        internal Mesh mesh;
        private void OnDestroy() { if (mesh != null) Destroy(mesh); }
    }
}
