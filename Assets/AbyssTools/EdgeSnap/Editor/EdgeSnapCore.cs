using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AbyssTools.EdgeSnap
{
    /// <summary>A box of another object that the selection can stick to.</summary>
    public readonly struct SnapTarget
    {
        public readonly Bounds Bounds;
        public readonly GameObject Owner;

        public SnapTarget(Bounds bounds, GameObject owner)
        {
            Bounds = bounds;
            Owner = owner;
        }
    }

    /// <summary>
    /// The math, with no editor UI. Works with axis-aligned boxes (Bounds), so it is exact for pieces
    /// rotated in steps of 90°, which is how modular kits are built.
    /// </summary>
    public static class EdgeSnapCore
    {
        /// <summary>The box around everything visible (or every collider) of the objects.</summary>
        public static bool TryGetBounds(IEnumerable<Transform> objects, bool useColliders, out Bounds bounds)
        {
            bounds = default;
            bool found = false;
            foreach (Transform root in objects)
            {
                foreach (Bounds b in PieceBounds(root.gameObject, useColliders))
                {
                    if (!found) { bounds = b; found = true; }
                    else bounds.Encapsulate(b);
                }
            }
            return found;
        }

        /// <summary>Every renderer or collider in the loaded scenes, except the ones being moved.</summary>
        public static List<SnapTarget> CollectTargets(IReadOnlyList<Transform> moving, bool useColliders)
        {
            var targets = new List<SnapTarget>();
            for (int s = 0; s < SceneManager.sceneCount; s++)
            {
                Scene scene = SceneManager.GetSceneAt(s);
                if (!scene.isLoaded) continue;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    if (useColliders)
                    {
                        foreach (Collider c in root.GetComponentsInChildren<Collider>())
                            if (IsValid(c.gameObject, moving) && c.enabled && !c.isTrigger) targets.Add(new SnapTarget(c.bounds, c.gameObject));
                    }
                    else
                    {
                        foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
                            if (IsValid(r.gameObject, moving) && r.enabled && IsSolidRenderer(r)) targets.Add(new SnapTarget(r.bounds, r.gameObject));
                    }
                }
            }
            return targets;
        }

        /// <summary>
        /// How much to move 'moving' so a face touches (or lines up with) the closest nearby face.
        /// Only the axes marked in 'freeAxes' can change, so dragging along X never makes the piece jump in Y.
        /// Returns the index of the target it snapped to on any axis, or -1.
        /// </summary>
        public static Vector3 ComputeDelta(Bounds moving, IReadOnlyList<SnapTarget> targets, float distance,
            bool alignEdges, bool[] freeAxes, out int snappedTarget)
        {
            var delta = Vector3.zero;
            snappedTarget = -1;

            for (int axis = 0; axis < 3; axis++)
            {
                if (!freeAxes[axis]) continue;

                float best = float.MaxValue;
                int bestTarget = -1;

                for (int i = 0; i < targets.Count; i++)
                {
                    Bounds other = targets[i].Bounds;
                    if (!OverlapsOnOtherAxes(moving, other, axis, distance)) continue;

                    float myMin = moving.min[axis], myMax = moving.max[axis];
                    float otherMin = other.min[axis], otherMax = other.max[axis];

                    // Faces touching: my left side against its right side, and the other way around.
                    Consider(otherMax - myMin, ref best, ref bestTarget, i, distance);
                    Consider(otherMin - myMax, ref best, ref bestTarget, i, distance);

                    if (alignEdges)
                    {
                        // Edges lined up: both start (or both end) at the same coordinate.
                        Consider(otherMin - myMin, ref best, ref bestTarget, i, distance);
                        Consider(otherMax - myMax, ref best, ref bestTarget, i, distance);
                    }
                }

                if (bestTarget >= 0)
                {
                    delta[axis] = best;
                    snappedTarget = bestTarget;
                }
            }
            return delta;
        }

        private static void Consider(float candidate, ref float best, ref int bestTarget, int target, float distance)
        {
            if (Mathf.Abs(candidate) <= distance && Mathf.Abs(candidate) < Mathf.Abs(best))
            {
                best = candidate;
                bestTarget = target;
            }
        }

        /// <summary>
        /// Only neighbours count. Two boxes are neighbours on 'axis' if they overlap (or almost touch)
        /// on the other two axes; otherwise a wall far away on the same line would pull the piece.
        /// </summary>
        private static bool OverlapsOnOtherAxes(Bounds a, Bounds b, int axis, float margin)
        {
            for (int other = 0; other < 3; other++)
            {
                if (other == axis) continue;
                if (a.max[other] + margin < b.min[other] || b.max[other] + margin < a.min[other]) return false;
            }
            return true;
        }

        private static IEnumerable<Bounds> PieceBounds(GameObject go, bool useColliders)
        {
            if (useColliders)
            {
                foreach (Collider c in go.GetComponentsInChildren<Collider>())
                    if (c.enabled && !c.isTrigger) yield return c.bounds;
            }
            else
            {
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
                    if (r.enabled && IsSolidRenderer(r)) yield return r.bounds;
            }
        }

        // Particles, trails and lines have no solid edges to snap to.
        private static bool IsSolidRenderer(Renderer r) => r is MeshRenderer || r is SkinnedMeshRenderer || r is SpriteRenderer;

        private static bool IsValid(GameObject go, IReadOnlyList<Transform> moving)
        {
            if (!go.activeInHierarchy) return false;
            foreach (Transform t in moving)
                if (go.transform.IsChildOf(t)) return false;
            return true;
        }
    }
}

