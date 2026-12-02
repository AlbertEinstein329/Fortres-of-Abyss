using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace AbyssTools.SceneValidator.Rules
{
    /// <summary>
    /// Walks the outer edges of the reachable NavMesh. At each edge it looks one step outward:
    /// if there is no wall and no floor below, the player can fall into the void there.
    /// Limit: it only sees places where the NavMesh reaches. Areas the player can jump to
    /// but the NavMesh doesn't cover are not checked.
    /// </summary>
    public sealed class FallHoleRule : IValidationRule
    {
        private const float WeldPrecision = 20f; // 5 cm
        private const float RayHeight = 0.5f;
        private const float MinDistanceBetweenIssues = 1.5f;

        public string Name => "Fall holes";
        public string Description => "Edges of the walkable NavMesh with no wall and no floor below (void), or with a drop higher than the safe value.";

        public void Run(ValidationContext context)
        {
            SceneValidatorSettings s = context.Settings;
            NavMeshTriangulation mesh = NavMesh.CalculateTriangulation();
            if (mesh.vertices.Length == 0)
            {
                context.Report(Severity.Info, "Skipped: no NavMesh is baked, so there are no walkable edges to check.");
                return;
            }

            Physics.SyncTransforms();

            int[] welded = WeldVertices(mesh.vertices, out int weldedCount);
            int[] indices = mesh.indices;
            int triangleCount = indices.Length / 3;

            Dictionary<long, int> edgeUses = CountEdges(indices, welded, weldedCount);
            bool[] reachable = FindReachableTriangles(context, mesh.vertices, indices, welded, weldedCount);

            var problems = new List<Problem>();

            for (int t = 0; t < triangleCount; t++)
            {
                if (!reachable[t]) continue;

                for (int e = 0; e < 3; e++)
                {
                    int i0 = indices[t * 3 + e];
                    int i1 = indices[t * 3 + (e + 1) % 3];
                    int i2 = indices[t * 3 + (e + 2) % 3];
                    if (edgeUses[EdgeKey(welded[i0], welded[i1], weldedCount)] != 1) continue; // shared edge = not a border

                    Vector3 a = mesh.vertices[i0], b = mesh.vertices[i1], c = mesh.vertices[i2];
                    Vector3 outward = new Vector3(-(b.z - a.z), 0f, b.x - a.x).normalized;
                    if (Vector3.Dot(outward, c - a) > 0f) outward = -outward;

                    float length = Vector3.Distance(a, b);
                    int samples = Mathf.Max(1, Mathf.CeilToInt(length / Mathf.Max(0.1f, s.probeSpacing)));

                    for (int k = 0; k < samples; k++)
                    {
                        Vector3 point = Vector3.Lerp(a, b, (k + 0.5f) / samples);
                        if (CheckPoint(point, outward, s, out Problem problem)) problems.Add(problem);
                    }
                }
            }

            ReportGrouped(context, problems, s);
        }

        private struct Problem
        {
            public Vector3 Point;
            public bool IsVoid;
            public float Drop;
        }

        /// <summary>
        /// Neighbouring problem points become one issue ("a 40 m stretch of edge"), so a long
        /// open border shows as a single line in the list instead of hundreds.
        /// </summary>
        private static void ReportGrouped(ValidationContext context, List<Problem> problems, SceneValidatorSettings s)
        {
            float link = Mathf.Max(MinDistanceBetweenIssues, s.probeSpacing * 2f);
            List<List<Problem>> groups = Cluster(problems, link);
            groups.Sort((x, y) => y.Count.CompareTo(x.Count));

            int listed = 0;
            foreach (List<Problem> group in groups)
            {
                if (listed >= s.maxFallIssues)
                {
                    context.Report(Severity.Info, $"{groups.Count - listed} more fall areas not listed (limit {s.maxFallIssues}).");
                    break;
                }
                listed++;

                bool isVoid = group.Exists(p => p.IsVoid);
                Vector3 center = Vector3.zero;
                float maxDrop = 0f;
                foreach (Problem p in group)
                {
                    center += p.Point;
                    maxDrop = Mathf.Max(maxDrop, p.Drop);
                }
                center /= group.Count;

                // Marker on a real point of the group, the one nearest its center.
                Vector3 marker = group[0].Point;
                foreach (Problem p in group)
                    if ((p.Point - center).sqrMagnitude < (marker - center).sqrMagnitude) marker = p.Point;

                string size = group.Count > 1 ? $"~{group.Count * s.probeSpacing:0} m of edge" : "one spot";
                if (isVoid)
                    context.Report(Severity.Error, $"No wall and no floor below, {size} near {Format(marker)}: the player can fall into the void.", null, marker);
                else
                    context.Report(Severity.Warning, $"Drop of up to {maxDrop:0.0} m, {size} near {Format(marker)} (safe limit {s.maxSafeDrop} m). Can the player get back up?", null, marker);
            }
        }

        /// <summary>Groups points closer than 'link' to each other, using a grid so it stays fast on big scenes.</summary>
        private static List<List<Problem>> Cluster(List<Problem> problems, float link)
        {
            var parent = new int[problems.Count];
            for (int i = 0; i < parent.Length; i++) parent[i] = i;
            int Find(int i)
            {
                while (parent[i] != i) i = parent[i] = parent[parent[i]];
                return i;
            }

            var grid = new Dictionary<Vector3Int, List<int>>();
            Vector3Int Cell(Vector3 p) => new Vector3Int(Mathf.FloorToInt(p.x / link), Mathf.FloorToInt(p.y / link), Mathf.FloorToInt(p.z / link));

            for (int i = 0; i < problems.Count; i++)
            {
                Vector3 p = problems[i].Point;
                Vector3Int cell = Cell(p);
                for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                for (int z = -1; z <= 1; z++)
                {
                    if (!grid.TryGetValue(cell + new Vector3Int(x, y, z), out List<int> near)) continue;
                    foreach (int j in near)
                        if ((problems[j].Point - p).sqrMagnitude <= link * link) parent[Find(i)] = Find(j);
                }
                if (!grid.TryGetValue(cell, out List<int> list)) grid[cell] = list = new List<int>();
                list.Add(i);
            }

            var groups = new Dictionary<int, List<Problem>>();
            for (int i = 0; i < problems.Count; i++)
            {
                int root = Find(i);
                if (!groups.TryGetValue(root, out List<Problem> g)) groups[root] = g = new List<Problem>();
                g.Add(problems[i]);
            }
            return new List<List<Problem>>(groups.Values);
        }

        /// <summary>True if this edge point is a problem.</summary>
        private static bool CheckPoint(Vector3 point, Vector3 outward, SceneValidatorSettings s, out Problem problem)
        {
            problem = new Problem { Point = point };
            Vector3 origin = point + Vector3.up * RayHeight;

            // A wall or obstacle right next to the edge: the player can't walk off here.
            if (Physics.Raycast(origin, outward, s.probeDistance + 0.1f, s.geometryMask, QueryTriggerInteraction.Ignore))
                return false;

            Vector3 probe = origin + outward * s.probeDistance;
            if (!Physics.Raycast(probe, Vector3.down, out RaycastHit hit, s.voidRayLength, s.geometryMask, QueryTriggerInteraction.Ignore))
            {
                problem.IsVoid = true;
                return true;
            }

            problem.Drop = hit.distance - RayHeight;
            return problem.Drop > s.maxSafeDrop;
        }

        /// <summary>
        /// Only NavMesh connected to the player, enemies, etc. counts. This skips roofs and loose islands
        /// that the NavMesh bake creates on top of walls and ceilings.
        /// </summary>
        private static bool[] FindReachableTriangles(ValidationContext context, Vector3[] vertices, int[] indices, int[] welded, int weldedCount)
        {
            int triangleCount = indices.Length / 3;
            var reachable = new bool[triangleCount];
            var queue = new Queue<int>();

            foreach (string typeName in context.Settings.reachableFromTypes ?? new string[0])
            {
                foreach (Component c in context.ComponentsByTypeName(typeName, onlyActive: true))
                {
                    if (!NavMesh.SamplePosition(c.transform.position, out NavMeshHit hit, 3f, NavMesh.AllAreas)) continue;
                    int start = ClosestTriangle(hit.position, vertices, indices);
                    if (start >= 0 && !reachable[start])
                    {
                        reachable[start] = true;
                        queue.Enqueue(start);
                    }
                }
            }

            if (queue.Count == 0)
            {
                context.Report(Severity.Info, "Fall check: no player or enemy found to start from, so ALL NavMesh was checked (roofs may show up as false holes).");
                for (int i = 0; i < triangleCount; i++) reachable[i] = true;
                return reachable;
            }

            // Triangles that share a vertex are connected.
            var trianglesOfVertex = new List<int>[weldedCount];
            for (int t = 0; t < triangleCount; t++)
            {
                for (int e = 0; e < 3; e++)
                {
                    int v = welded[indices[t * 3 + e]];
                    (trianglesOfVertex[v] ??= new List<int>()).Add(t);
                }
            }

            while (queue.Count > 0)
            {
                int t = queue.Dequeue();
                for (int e = 0; e < 3; e++)
                {
                    foreach (int next in trianglesOfVertex[welded[indices[t * 3 + e]]])
                    {
                        if (reachable[next]) continue;
                        reachable[next] = true;
                        queue.Enqueue(next);
                    }
                }
            }
            return reachable;
        }

        private static int ClosestTriangle(Vector3 point, Vector3[] vertices, int[] indices)
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int t = 0; t < indices.Length / 3; t++)
            {
                Vector3 center = (vertices[indices[t * 3]] + vertices[indices[t * 3 + 1]] + vertices[indices[t * 3 + 2]]) / 3f;
                float d = (center - point).sqrMagnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = t;
                }
            }
            return best;
        }

        /// <summary>NavMesh tiles repeat vertices; give equal positions the same id.</summary>
        private static int[] WeldVertices(Vector3[] vertices, out int count)
        {
            var ids = new Dictionary<Vector3Int, int>();
            var welded = new int[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 p = vertices[i];
                var key = new Vector3Int(Mathf.RoundToInt(p.x * WeldPrecision), Mathf.RoundToInt(p.y * WeldPrecision), Mathf.RoundToInt(p.z * WeldPrecision));
                if (!ids.TryGetValue(key, out int id))
                {
                    id = ids.Count;
                    ids.Add(key, id);
                }
                welded[i] = id;
            }
            count = ids.Count;
            return welded;
        }

        private static Dictionary<long, int> CountEdges(int[] indices, int[] welded, int weldedCount)
        {
            var uses = new Dictionary<long, int>();
            for (int t = 0; t < indices.Length / 3; t++)
            {
                for (int e = 0; e < 3; e++)
                {
                    long key = EdgeKey(welded[indices[t * 3 + e]], welded[indices[t * 3 + (e + 1) % 3]], weldedCount);
                    uses.TryGetValue(key, out int n);
                    uses[key] = n + 1;
                }
            }
            return uses;
        }

        private static long EdgeKey(int a, int b, int count) => a < b ? (long)a * count + b : (long)b * count + a;

        private static string Format(Vector3 p) => $"({p.x:0.0}, {p.y:0.0}, {p.z:0.0})";
    }
}
