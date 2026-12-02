using UnityEditor;
using UnityEditor.Overlays;
using UnityEngine.UIElements;

namespace AbyssTools.EdgeSnap
{
    /// <summary>
    /// Small panel in the Scene view. If you don't see it: in the Scene view press the ` key (or use
    /// the ⋮ menu > Overlays) and turn on "Edge Snap".
    /// </summary>
    [Overlay(typeof(SceneView), "Edge Snap", true)]
    public sealed class EdgeSnapOverlay : Overlay
    {
        public override VisualElement CreatePanelContent()
        {
            var root = new VisualElement { style = { minWidth = 190 } };

            var enabled = new Toggle("Enabled") { value = EdgeSnapSettings.Enabled, tooltip = "Faces stick together while you drag with the Move tool." };
            enabled.RegisterValueChangedCallback(e => EdgeSnapSettings.Enabled = e.newValue);
            root.Add(enabled);

            var distance = new FloatField("Distance (m)") { value = EdgeSnapSettings.Distance, tooltip = "How close two faces must be to stick." };
            distance.RegisterValueChangedCallback(e => EdgeSnapSettings.Distance = e.newValue);
            root.Add(distance);

            var align = new Toggle("Align edges") { value = EdgeSnapSettings.AlignEdges, tooltip = "Also line up the edges of pieces side by side." };
            align.RegisterValueChangedCallback(e => EdgeSnapSettings.AlignEdges = e.newValue);
            root.Add(align);

            var colliders = new Toggle("Use colliders") { value = EdgeSnapSettings.UseColliders, tooltip = "Snap to collider shapes instead of the visible mesh (better for uneven rocky walls)." };
            colliders.RegisterValueChangedCallback(e => EdgeSnapSettings.UseColliders = e.newValue);
            root.Add(colliders);

            var snapNow = new Button(EdgeSnapper.SnapSelection) { text = "Snap selection now", tooltip = "Fix pieces already placed (Ctrl+Shift+E)." };
            root.Add(snapNow);

            return root;
        }
    }
}

