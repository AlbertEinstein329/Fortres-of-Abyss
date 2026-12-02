using System.Collections.Generic;
using UnityEngine;

namespace AbyssTools.ColliderFitter
{
    /// <summary>
    /// The mesh turned into little cubes (voxels), in the mesh's local space.
    /// A voxel is solid if the surface passes through it or if it is inside a closed mesh.
    /// </summary>
    internal sealed class VoxelGrid
    {
        public readonly int Nx, Ny, Nz;
        public readonly Vector3 Origin;
        public readonly float CellSize;
        public readonly bool[] Solid;
        public int SolidCount { get; private set; }

        // Exact extents of the surface points that fell in each voxel (to shrink boxes to the real shape).
        private readonly bool[] hasSamples;
        private readonly Vector3[] sampleMin, sampleMax;
        private int[] prefix;

        private VoxelGrid(Bounds bounds, int detail)
        {
            Vector3 size = bounds.size;
            float longest = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
            CellSize = Mathf.Max(longest / Mathf.Max(1, detail), 0.0001f);
            Nx = Mathf.Max(1, Mathf.CeilToInt(size.x / CellSize));
            Ny = Mathf.Max(1, Mathf.CeilToInt(size.y / CellSize));
            Nz = Mathf.Max(1, Mathf.CeilToInt(size.z / CellSize));
            // Centered, so a flat mesh (0 thickness) sits in the middle of its single layer of voxels.
            Origin = bounds.center - new Vector3(Nx, Ny, Nz) * (CellSize * 0.5f);

            int count = Nx * Ny * Nz;
            Solid = new bool[count];
            hasSamples = new bool[count];
            sampleMin = new Vector3[count];
            sampleMax = new Vector3[count];
        }

        public int Index(int x, int y, int z) => x + Nx * (y + Ny * z);

        public Vector3 CellCenter(int x, int y, int z) => Origin + new Vector3(x + 0.5f, y + 0.5f, z + 0.5f) * CellSize;

        public static VoxelGrid Build(Vector3[] vertices, int[] triangles, Bounds bounds, int detail)
        {
            var grid = new VoxelGrid(bounds, detail);
            grid.MarkSurface(vertices, triangles);
            grid.FillInterior();
            grid.BuildPrefix();
            return grid;
        }

        /// <summary>Walks each triangle with small steps and marks every voxel it touches.</summary>
        private void MarkSurface(Vector3[] v, int[] tris)
        {
            float step = CellSize * 0.5f;
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                Vector3 a = v[tris[t]], b = v[tris[t + 1]], c = v[tris[t + 2]];
                float longestEdge = Mathf.Max((b - a).magnitude, Mathf.Max((c - a).magnitude, (c - b).magnitude));
                int n = Mathf.Clamp(Mathf.CeilToInt(longestEdge / step), 1, 128);
                for (int i = 0; i <= n; i++)
                {
                    for (int j = 0; j <= n - i; j++)
                    {
                        Vector3 p = a + (b - a) * ((float)i / n) + (c - a) * ((float)j / n);
                        MarkPoint(p);
                    }
                }
            }
        }

        private void MarkPoint(Vector3 p)
        {
            Vector3 local = (p - Origin) / CellSize;
            int x = Mathf.Clamp(Mathf.FloorToInt(local.x), 0, Nx - 1);
            int y = Mathf.Clamp(Mathf.FloorToInt(local.y), 0, Ny - 1);
            int z = Mathf.Clamp(Mathf.FloorToInt(local.z), 0, Nz - 1);
            int i = Index(x, y, z);
            if (!hasSamples[i])
            {
                hasSamples[i] = true;
                Solid[i] = true;
                sampleMin[i] = p;
                sampleMax[i] = p;
            }
            else
            {
                sampleMin[i] = Vector3.Min(sampleMin[i], p);
                sampleMax[i] = Vector3.Max(sampleMax[i], p);
            }
        }

        /// <summary>
        /// Flood fill from the outside through empty voxels. Whatever the water can't reach is inside
        /// the mesh, so it is solid too. Open meshes (a single plane) simply have no inside.
        /// </summary>
        private void FillInterior()
        {
            var outside = new bool[Solid.Length];
            var queue = new Queue<int>();

            void TrySeed(int x, int y, int z)
            {
                int i = Index(x, y, z);
                if (Solid[i] || outside[i]) return;
                outside[i] = true;
                queue.Enqueue(i);
            }

            for (int x = 0; x < Nx; x++)
            for (int y = 0; y < Ny; y++)
            for (int z = 0; z < Nz; z++)
            {
                if (x == 0 || y == 0 || z == 0 || x == Nx - 1 || y == Ny - 1 || z == Nz - 1)
                    TrySeed(x, y, z);
            }

            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                int x = i % Nx, y = (i / Nx) % Ny, z = i / (Nx * Ny);
                if (x > 0) TrySeed(x - 1, y, z);
                if (x < Nx - 1) TrySeed(x + 1, y, z);
                if (y > 0) TrySeed(x, y - 1, z);
                if (y < Ny - 1) TrySeed(x, y + 1, z);
                if (z > 0) TrySeed(x, y, z - 1);
                if (z < Nz - 1) TrySeed(x, y, z + 1);
            }

            int solid = 0;
            for (int i = 0; i < Solid.Length; i++)
            {
                if (!outside[i]) Solid[i] = true;
                if (Solid[i]) solid++;
            }
            SolidCount = solid;
        }

        /// <summary>3D running sum, so "how many solid voxels in this box" is instant.</summary>
        private void BuildPrefix()
        {
            int px = Nx + 1, py = Ny + 1;
            prefix = new int[px * py * (Nz + 1)];
            int P(int x, int y, int z) => x + px * (y + py * z);

            for (int z = 1; z <= Nz; z++)
            for (int y = 1; y <= Ny; y++)
            for (int x = 1; x <= Nx; x++)
            {
                int s = Solid[Index(x - 1, y - 1, z - 1)] ? 1 : 0;
                prefix[P(x, y, z)] = s
                    + prefix[P(x - 1, y, z)] + prefix[P(x, y - 1, z)] + prefix[P(x, y, z - 1)]
                    - prefix[P(x - 1, y - 1, z)] - prefix[P(x - 1, y, z - 1)] - prefix[P(x, y - 1, z - 1)]
                    + prefix[P(x - 1, y - 1, z - 1)];
            }
        }

        /// <summary>Solid voxels in [min, max) (max exclusive).</summary>
        public int CountSolid(Vector3Int min, Vector3Int max)
        {
            int px = Nx + 1, py = Ny + 1;
            int P(int x, int y, int z) => prefix[x + px * (y + py * z)];
            return P(max.x, max.y, max.z)
                   - P(min.x, max.y, max.z) - P(max.x, min.y, max.z) - P(max.x, max.y, min.z)
                   + P(min.x, min.y, max.z) + P(min.x, max.y, min.z) + P(max.x, min.y, min.z)
                   - P(min.x, min.y, min.z);
        }

        /// <summary>
        /// The real extents of the shape inside a voxel box: the surface points in it, plus any fully
        /// interior voxels. Much tighter than the voxel box itself for thin walls.
        /// </summary>
        public Bounds TightBounds(Vector3Int min, Vector3Int max)
        {
            bool found = false;
            var bounds = new Bounds();
            for (int z = min.z; z < max.z; z++)
            for (int y = min.y; y < max.y; y++)
            for (int x = min.x; x < max.x; x++)
            {
                int i = Index(x, y, z);
                if (!Solid[i]) continue;

                Vector3 lo, hi;
                if (hasSamples[i]) { lo = sampleMin[i]; hi = sampleMax[i]; }
                else
                {
                    lo = Origin + new Vector3(x, y, z) * CellSize;
                    hi = lo + Vector3.one * CellSize;
                }

                if (!found) { bounds.SetMinMax(lo, hi); found = true; }
                else { bounds.Encapsulate(lo); bounds.Encapsulate(hi); }
            }

            if (!found)
            {
                Vector3 lo = Origin + (Vector3)min * CellSize;
                bounds.SetMinMax(lo, Origin + (Vector3)max * CellSize);
            }
            return bounds;
        }
    }
}
