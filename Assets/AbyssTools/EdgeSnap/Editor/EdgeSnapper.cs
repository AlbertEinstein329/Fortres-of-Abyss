using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AbyssTools.EdgeSnap
{
    /// <summary>
    /// Watches the Move tool. While you drag, after Unity moves the selection, this nudges it so the
    /// nearest faces touch. Unity's handle recalculates the position from the mouse every frame, so the
    /// snap feels like a magnet: close enough it sticks, drag further and it lets go.
    /// </summary>
    [InitializeOnLoad]
    public static class EdgeSnapper
    {
        private static bool wasDragging;
        private static Transform[] moving = new Transform[0];
        private static Vector3 dragStartPosition;
        private static readonly Dictionary<Transform, Vector3> lastPositions = new Dictionary<Transform, Vector3>();
        private static List<SnapTarget> targets = new List<SnapTarget>();

        // For drawing the guide.
        private static Bounds? snappedTo;
        private static Bounds? movingBounds;

        static EdgeSnapper()
        {
            EditorApplication.update += Update;
            SceneView.duringSceneGui += DrawGuides;
        }

        private static void Update()
        {
            bool dragging = EdgeSnapSettings.Enabled
                            && GUIUtility.hotControl != 0
                            && (Tools.current == Tool.Move || Tools.current == Tool.Transform)
                            && Selection.transforms.Length > 0;

            if (dragging && !wasDragging) BeginDrag();
            if (!dragging && wasDragging) EndDrag();
            wasDragging = dragging;

            if (dragging) SnapIfMoved();
        }

        private static void BeginDrag()
        {
            // Selection.transforms already skips children of other selected objects.
            moving = Selection.transforms.Where(t => !EditorUtility.IsPersistent(t)).ToArray();
            lastPositions.Clear();
            foreach (Transform t in moving) lastPositions[t] = t.position;
            dragStartPosition = Selection.activeTransform != null ? Selection.activeTransform.position : Vector3.zero;
            targets = EdgeSnapCore.CollectTargets(moving, EdgeSnapSettings.UseColliders);
        }

        private static void EndDrag()
        {
            moving = new Transform[0];
            lastPositions.Clear();
            targets.Clear();
            snappedTo = null;
            movingBounds = null;
            SceneView.RepaintAll();
        }

        private static void SnapIfMoved()
        {
            bool moved = moving.Any(t => t != null && lastPositions.TryGetValue(t, out Vector3 last) && t.position != last);
            if (!moved) return;

            Transform active = Selection.activeTransform != null ? Selection.activeTransform : moving[0];
            Vector3 travelled = active.position - dragStartPosition;
            // Only snap along the axes you are actually dragging on.
            var freeAxes = new[] { Mathf.Abs(travelled.x) > 1e-4f, Mathf.Abs(travelled.y) > 1e-4f, Mathf.Abs(travelled.z) > 1e-4f };

            snappedTo = null;
            movingBounds = null;
            if (!SnapNow(moving, targets, freeAxes, recordUndo: true, out Bounds result, out Bounds? target)) { Remember(); return; }

            movingBounds = result;
            snappedTo = target;
            Remember();
            SceneView.RepaintAll();
        }

        private static void Remember()
        {
            foreach (Transform t in moving)
                if (t != null) lastPositions[t] = t.position;
        }

        /// <summary>Moves the objects so their faces stick to the nearest target faces. True if something moved.</summary>
        public static bool SnapNow(Transform[] objects, List<SnapTarget> snapTargets, bool[] freeAxes, bool recordUndo,
            out Bounds movedBounds, out Bounds? target)
        {
            target = null;
            movedBounds = default;
            if (!EdgeSnapCore.TryGetBounds(objects, EdgeSnapSettings.UseColliders, out Bounds bounds)) return false;

            Vector3 delta = EdgeSnapCore.ComputeDelta(bounds, snapTargets, EdgeSnapSettings.Distance,
                EdgeSnapSettings.AlignEdges, freeAxes, out int index);
            if (index < 0 || delta == Vector3.zero) return false;

            foreach (Transform t in objects)
            {
                if (recordUndo) Undo.RecordObject(t, "Edge Snap");
                t.position += delta;
            }

            bounds.center += delta;
            movedBounds = bounds;
            target = snapTargets[index].Bounds;
            return true;
        }

        /// <summary>One-shot version for pieces already placed: closes small gaps and overlaps around the selection.</summary>
        [MenuItem("Tools/Abyss/Edge Snap/Snap Selection Now %#e")]
        public static void SnapSelection()
        {
            Transform[] selected = Selection.transforms.Where(t => !EditorUtility.IsPersistent(t)).ToArray();
            if (selected.Length == 0) return;

            List<SnapTarget> all = EdgeSnapCore.CollectTargets(selected, EdgeSnapSettings.UseColliders);
            bool moved = SnapNow(selected, all, new[] { true, true, true }, recordUndo: true, out _, out _);
            Debug.Log(moved ? "Edge Snap: selection snapped to its neighbours." : "Edge Snap: no face close enough (distance " + EdgeSnapSettings.Distance + " m).");
        }

        [MenuItem("Tools/Abyss/Edge Snap/Enabled")]
        private static void ToggleEnabled() => EdgeSnapSettings.Enabled = !EdgeSnapSettings.Enabled;

        [MenuItem("Tools/Abyss/Edge Snap/Enabled", true)]
        private static bool ToggleEnabledValidate()
        {
            Menu.SetChecked("Tools/Abyss/Edge Snap/Enabled", EdgeSnapSettings.Enabled);
            return true;
        }

        /// <summary>While snapped, outlines the piece you move (yellow) and the one it stuck to (cyan).</summary>
        private static void DrawGuides(SceneView view)
        {
            if (!wasDragging || snappedTo == null || movingBounds == null) return;
            Handles.color = Color.cyan;
            Handles.DrawWireCube(snappedTo.Value.center, snappedTo.Value.size);
            Handles.color = Color.yellow;
            Handles.DrawWireCube(movingBounds.Value.center, movingBounds.Value.size);
        }
    }
}

