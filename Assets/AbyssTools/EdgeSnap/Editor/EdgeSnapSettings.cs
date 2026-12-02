using UnityEditor;

namespace AbyssTools.EdgeSnap
{
    /// <summary>Per-user settings, saved in EditorPrefs (they are not part of the project).</summary>
    public static class EdgeSnapSettings
    {
        private const string Prefix = "AbyssTools.EdgeSnap.";

        /// <summary>Snap while dragging with the Move tool.</summary>
        public static bool Enabled
        {
            get => EditorPrefs.GetBool(Prefix + "Enabled", true);
            set => EditorPrefs.SetBool(Prefix + "Enabled", value);
        }

        /// <summary>How close (meters) two faces must be before they stick together.</summary>
        public static float Distance
        {
            get => EditorPrefs.GetFloat(Prefix + "Distance", 0.3f);
            set => EditorPrefs.SetFloat(Prefix + "Distance", value < 0.01f ? 0.01f : value);
        }

        /// <summary>Also line up the edges of pieces placed side by side (two floor tiles in a row).</summary>
        public static bool AlignEdges
        {
            get => EditorPrefs.GetBool(Prefix + "AlignEdges", true);
            set => EditorPrefs.SetBool(Prefix + "AlignEdges", value);
        }

        /// <summary>Use collider shapes instead of the visible mesh. Better for rocky walls with uneven edges.</summary>
        public static bool UseColliders
        {
            get => EditorPrefs.GetBool(Prefix + "UseColliders", false);
            set => EditorPrefs.SetBool(Prefix + "UseColliders", value);
        }
    }
}
