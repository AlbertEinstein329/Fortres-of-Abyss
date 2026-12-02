using System.Collections.Generic;
using UnityEngine;

namespace AbyssTools.ColliderFitter
{
    public enum ShapeKind { Box, Capsule, Sphere }

    /// <summary>One primitive collider, in the mesh's local space.</summary>
    public struct FitShape
    {
        public ShapeKind Kind;
        public Vector3 Center;
        public Vector3 Size;      // Box
        public float Radius;      // Capsule, Sphere
        public float Height;      // Capsule
        public int Direction;     // Capsule: 0 = X, 1 = Y, 2 = Z
    }

    public sealed class FitResult
    {
        public readonly List<FitShape> Shapes = new List<FitShape>();
        /// <summary>How much of the colliders' volume is really the object (1 = perfect, 0.5 = half is air).</summary>
        public float Tightness;
        public int SourceTriangles;
    }

    [System.Serializable]
    public sealed class FitSettings
    {
        [Tooltip("Voxels along the longest side. More = closer to the shape, but slower and more colliders.")]
        public int detail = 16;
        [Tooltip("Max colliders per mesh. 1 = a single box around everything.")]
        public int maxShapes = 4;
        [Tooltip("Two boxes merge into one if the merged box adds less than this fraction of empty space.")]
        [Range(0f, 0.5f)] public float mergeTolerance = 0.15f;
        [Tooltip("Minimum thickness of a box, in meters. Flat meshes (a plane) need some thickness to stop the player.")]
        public float minThickness = 0.1f;
        [Tooltip("Also try a capsule or a sphere (pillars, barrels, rocks).")]
        public bool allowRound = true;
        [Tooltip("Meshes smaller than this (meters, longest side) are skipped: small props don't need colliders.")]
        public float skipSmallerThan = 0.25f;
    }

    /// <summary>Turns a mesh into a few primitive colliders that approximate its shape.</summary>
    public static class ColliderFitCore
    {
        private struct VoxelBox
        {
            public Vector3Int Min, Max; // Max exclusive
            public int Volume => (Max.x - Min.x) * (Max.y - Min.y) * (Max.z - Min.z);
        }

        /// <param name="lossyScale">World scale of the object, so the minimum thickness is in real meters.</param>
        public static FitResult Fit(Mesh mesh, FitSettings settings, Vector3 lossyScale)
        {
            var result = new FitResult();
            Vector3[] vertices = mesh.vertices;
            int[] triangles = mesh.triangles;
            result.SourceTriangles = triangles.Length / 3;
            if (vertices.Length == 0 || triangles.Length == 0) return result;

            Bounds bounds = mesh.bounds;
            VoxelGrid grid = VoxelGrid.Build(vertices, triangles, bounds, Mathf.Clamp(settings.detail, 2, 48));
            if (grid.SolidCount == 0) return result;

            // 1. Boxes made of voxels, then merged until there are few enough.
            List<VoxelBox> boxes = GreedyBoxes(grid);
            MergeBoxes(grid, boxes, Mathf.Max(1, settings.maxShapes), settings.mergeTolerance);
            float boxTightness = grid.SolidCount / (float)Mathf.Max(1, CountCovered(grid, boxes));

            var boxShapes = new List<FitShape>();
            foreach (VoxelBox b in boxes)
            {
                Bounds tight = KeepSharedFaces(grid, b, grid.TightBounds(b.Min, b.Max));
                boxShapes.Add(new FitShape { Kind = ShapeKind.Box, Center = tight.center, Size = EnsureThickness(tight.size, settings.minThickness, lossyScale) });
            }

            // 2. A single round shape, if it fits about as well: one collider is cheaper than several.
            float bestScore = boxTightness - 0.03f * (boxShapes.Count - 1);
            List<FitShape> best = boxShapes;
            result.Tightness = boxTightness;

            if (settings.allowRound)
            {
                if (TryCapsule(grid, bounds, lossyScale, out FitShape capsule, out float capsuleTightness) && capsuleTightness > 0.55f && capsuleTightness - 0.02f > bestScore)
                {
                    best = new List<FitShape> { capsule };
                    bestScore = capsuleTightness;
                    result.Tightness = capsuleTightness;
                }
                if (TrySphere(grid, lossyScale, out FitShape sphere, out float sphereTightness) && sphereTightness > 0.55f && sphereTightness - 0.02f > bestScore)
                {
                    best = new List<FitShape> { sphere };
                    result.Tightness = sphereTightness;
                }
            }

            result.Shapes.AddRange(best);
            return result;
        }

        /// <summary>Grows boxes over solid voxels: first along X, then Y, then Z.</summary>
        private static List<VoxelBox> GreedyBoxes(VoxelGrid g)
        {
            var used = new bool[g.Solid.Length];
            var boxes = new List<VoxelBox>();
            bool Free(int x, int y, int z) { int i = g.Index(x, y, z); return g.Solid[i] && !used[i]; }

            for (int z = 0; z < g.Nz; z++)
            for (int y = 0; y < g.Ny; y++)
            for (int x = 0; x < g.Nx; x++)
            {
                if (!Free(x, y, z)) continue;

                int x2 = x;
                while (x2 + 1 < g.Nx && Free(x2 + 1, y, z)) x2++;

                int y2 = y;
                while (y2 + 1 < g.Ny && RowFree(x, x2, y2 + 1, z)) y2++;

                int z2 = z;
                while (z2 + 1 < g.Nz && PlaneFree(x, x2, y, y2, z2 + 1)) z2++;

                for (int zz = z; zz <= z2; zz++)
                for (int yy = y; yy <= y2; yy++)
                for (int xx = x; xx <= x2; xx++)
                    used[g.Index(xx, yy, zz)] = true;

                boxes.Add(new VoxelBox { Min = new Vector3Int(x, y, z), Max = new Vector3Int(x2 + 1, y2 + 1, z2 + 1) });
            }
            return boxes;

            bool RowFree(int x0, int x1, int yy, int zz)
            {
                for (int xx = x0; xx <= x1; xx++) if (!Free(xx, yy, zz)) return false;
                return true;
            }

            bool PlaneFree(int x0, int x1, int y0, int y1, int zz)
            {
                for (int yy = y0; yy <= y1; yy++) if (!RowFree(x0, x1, yy, zz)) return false;
                return true;
            }
        }

        /// <summary>
        /// Repeatedly joins the two boxes whose union adds the least empty space.
        /// It must join while there are more than 'maxBoxes', and it may keep joining while the
        /// union is still mostly solid (the tolerance), so simple shapes end with very few boxes.
        /// </summary>
        private static void MergeBoxes(VoxelGrid g, List<VoxelBox> boxes, int maxBoxes, float tolerance)
        {
            while (boxes.Count > 1)
            {
                int bestA = -1, bestB = -1;
                float bestAdded = float.MaxValue, bestEmptyFraction = 1f;
                VoxelBox bestUnion = default;

                for (int a = 0; a < boxes.Count; a++)
                {
                    int emptyA = boxes[a].Volume - g.CountSolid(boxes[a].Min, boxes[a].Max);
                    for (int b = a + 1; b < boxes.Count; b++)
                    {
                        var union = new VoxelBox { Min = Vector3Int.Min(boxes[a].Min, boxes[b].Min), Max = Vector3Int.Max(boxes[a].Max, boxes[b].Max) };
                        int unionEmpty = union.Volume - g.CountSolid(union.Min, union.Max);
                        int emptyB = boxes[b].Volume - g.CountSolid(boxes[b].Min, boxes[b].Max);
                        float added = unionEmpty - emptyA - emptyB;
                        if (added < bestAdded)
                        {
                            bestAdded = added;
                            bestA = a;
                            bestB = b;
                            bestUnion = union;
                            bestEmptyFraction = unionEmpty / (float)union.Volume;
                        }
                    }
                }

                bool mustMerge = boxes.Count > maxBoxes;
                if (!mustMerge && bestEmptyFraction > tolerance) break;

                boxes[bestA] = bestUnion;
                boxes.RemoveAt(bestB);
                // Boxes now fully inside the union are redundant.
                boxes.RemoveAll(b => !b.Equals(bestUnion) && Contains(bestUnion, b));
            }
        }

        /// <summary>
        /// Shrinking a box to the real surface is good on the outside of the object, but a face that touches
        /// more solid (another box) must stay on the voxel line, or a thin gap opens between the two boxes.
        /// </summary>
        private static Bounds KeepSharedFaces(VoxelGrid g, VoxelBox b, Bounds tight)
        {
            Vector3 voxelMin = g.Origin + (Vector3)b.Min * g.CellSize;
            Vector3 voxelMax = g.Origin + (Vector3)b.Max * g.CellSize;
            // The surface is sampled at half-voxel steps, so on sloped faces the true edge can be a bit
            // further out than the samples. A small margin (never past the voxel line) covers that.
            float margin = g.CellSize * 0.25f;
            Vector3 lo = Vector3.Max(voxelMin, tight.min - Vector3.one * margin);
            Vector3 hi = Vector3.Min(voxelMax, tight.max + Vector3.one * margin);
            int[] size = { g.Nx, g.Ny, g.Nz };

            for (int axis = 0; axis < 3; axis++)
            {
                if (b.Min[axis] > 0)
                {
                    Vector3Int min = b.Min, max = b.Max;
                    min[axis] = b.Min[axis] - 1;
                    max[axis] = b.Min[axis];
                    if (g.CountSolid(min, max) > 0) lo[axis] = Mathf.Min(lo[axis], voxelMin[axis]);
                }
                if (b.Max[axis] < size[axis])
                {
                    Vector3Int min = b.Min, max = b.Max;
                    min[axis] = b.Max[axis];
                    max[axis] = b.Max[axis] + 1;
                    if (g.CountSolid(min, max) > 0) hi[axis] = Mathf.Max(hi[axis], voxelMax[axis]);
                }
            }

            var result = new Bounds();
            result.SetMinMax(lo, hi);
            return result;
        }

        private static bool Contains(VoxelBox outer, VoxelBox inner) =>
            inner.Min.x >= outer.Min.x && inner.Min.y >= outer.Min.y && inner.Min.z >= outer.Min.z &&
            inner.Max.x <= outer.Max.x && inner.Max.y <= outer.Max.y && inner.Max.z <= outer.Max.z;

        private static int CountCovered(VoxelGrid g, List<VoxelBox> boxes)
        {
            var covered = new bool[g.Solid.Length];
            int count = 0;
            foreach (VoxelBox b in boxes)
                for (int z = b.Min.z; z < b.Max.z; z++)
                for (int y = b.Min.y; y < b.Max.y; y++)
                for (int x = b.Min.x; x < b.Max.x; x++)
                {
                    int i = g.Index(x, y, z);
                    if (!covered[i]) { covered[i] = true; count++; }
                }
            return count;
        }

        /// <summary>A capsule along the longest side of the mesh.</summary>
        private static bool TryCapsule(VoxelGrid g, Bounds bounds, Vector3 scale, out FitShape shape, out float tightness)
        {
            shape = default;
            tightness = 0f;
            Vector3 size = bounds.size;
            int axis = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
            int a1 = (axis + 1) % 3, a2 = (axis + 2) % 3;
            // A capsule can't stretch differently on its two round axes.
            if (!Similar(scale[a1], scale[a2])) return false;

            Vector3 centroid = SolidCentroid(g);
            float radius = 0f;
            ForEachSolid(g, p =>
            {
                float d = new Vector2(p[a1] - centroid[a1], p[a2] - centroid[a2]).magnitude;
                if (d > radius) radius = d;
            });
            radius += g.CellSize * 0.5f;

            float height = Mathf.Max(size[axis], radius * 2f);
            // Almost as tall as it is wide: that's a sphere, let TrySphere handle it.
            if (height <= radius * 2.1f) return false;
            Vector3 center = bounds.center;
            center[a1] = centroid[a1];
            center[a2] = centroid[a2];

            float cylinder = Mathf.Max(0f, height - 2f * radius);
            float volume = Mathf.PI * radius * radius * cylinder + 4f / 3f * Mathf.PI * radius * radius * radius;
            tightness = Mathf.Clamp01(g.SolidCount * Cube(g.CellSize) / Mathf.Max(volume, 1e-6f));

            shape = new FitShape { Kind = ShapeKind.Capsule, Center = center, Radius = radius, Height = height, Direction = axis };
            return true;
        }

        private static bool TrySphere(VoxelGrid g, Vector3 scale, out FitShape shape, out float tightness)
        {
            shape = default;
            tightness = 0f;
            if (!Similar(scale.x, scale.y) || !Similar(scale.y, scale.z)) return false;

            Vector3 centroid = SolidCentroid(g);
            float radius = 0f;
            ForEachSolid(g, p => radius = Mathf.Max(radius, (p - centroid).magnitude));
            radius += g.CellSize * 0.5f;

            float volume = 4f / 3f * Mathf.PI * radius * radius * radius;
            tightness = Mathf.Clamp01(g.SolidCount * Cube(g.CellSize) / Mathf.Max(volume, 1e-6f));
            shape = new FitShape { Kind = ShapeKind.Sphere, Center = centroid, Radius = radius };
            return true;
        }

        /// <summary>Flat pieces get at least 'minThickness' meters, measured in world units.</summary>
        private static Vector3 EnsureThickness(Vector3 size, float minThickness, Vector3 scale)
        {
            for (int a = 0; a < 3; a++)
            {
                float worldScale = Mathf.Abs(scale[a]) > 1e-6f ? Mathf.Abs(scale[a]) : 1f;
                float minLocal = minThickness / worldScale;
                if (size[a] < minLocal) size[a] = minLocal;
            }
            return size;
        }

        private static Vector3 SolidCentroid(VoxelGrid g)
        {
            Vector3 sum = Vector3.zero;
            int n = 0;
            ForEachSolid(g, p => { sum += p; n++; });
            return n > 0 ? sum / n : Vector3.zero;
        }

        private static void ForEachSolid(VoxelGrid g, System.Action<Vector3> action)
        {
            for (int z = 0; z < g.Nz; z++)
            for (int y = 0; y < g.Ny; y++)
            for (int x = 0; x < g.Nx; x++)
                if (g.Solid[g.Index(x, y, z)]) action(g.CellCenter(x, y, z));
        }

        private static bool Similar(float a, float b) => Mathf.Abs(Mathf.Abs(a) - Mathf.Abs(b)) <= 0.01f * Mathf.Max(Mathf.Abs(a), Mathf.Abs(b), 1e-6f);

        private static float Cube(float v) => v * v * v;
    }
}
