using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AbyssTools.ColliderFitter
{
    /// <summary>
    /// Tools > Abyss > Collider Fitter. Select walls (in the scene or prefabs in the Project),
    /// look at the preview, and replace their MeshColliders with a few simple colliders.
    /// </summary>
    public sealed class ColliderFitterWindow : EditorWindow
    {
        [SerializeField] private FitSettings settings = new FitSettings();
        [SerializeField] private bool removeMeshColliders = true;
        [SerializeField] private bool showPreview = true;

        private readonly List<(MeshFilter filter, FitResult fit)> preview = new List<(MeshFilter, FitResult)>();
        private bool previewDirty = true;
        private Vector2 scroll;
        private string status = "";

        [MenuItem("Tools/Abyss/Collider Fitter")]
        public static void Open() => GetWindow<ColliderFitterWindow>("Collider Fitter");

        private void OnEnable()
        {
            SceneView.duringSceneGui += DrawPreview;
            Selection.selectionChanged += OnSelectionChanged;
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= DrawPreview;
            Selection.selectionChanged -= OnSelectionChanged;
            SceneView.RepaintAll();
        }

        private void OnSelectionChanged()
        {
            previewDirty = true;
            Repaint();
            SceneView.RepaintAll();
        }

        private GameObject[] SceneSelection => Selection.gameObjects.Where(g => !EditorUtility.IsPersistent(g)).ToArray();

        private string[] PrefabSelection => Selection.gameObjects
            .Where(EditorUtility.IsPersistent)
            .Select(AssetDatabase.GetAssetPath)
            .Where(p => !string.IsNullOrEmpty(p))
            .Distinct()
            .ToArray();

        private void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);

            EditorGUILayout.LabelField("Settings", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            settings.detail = EditorGUILayout.IntSlider(new GUIContent("Detail", "Voxels along the longest side. More = closer to the shape, slower."), settings.detail, 4, 48);
            settings.maxShapes = EditorGUILayout.IntSlider(new GUIContent("Max colliders", "Per mesh. 1 = one box around everything."), settings.maxShapes, 1, 16);
            settings.mergeTolerance = EditorGUILayout.Slider(new GUIContent("Merge tolerance", "Join two boxes if the joined box adds less than this fraction of empty space. Higher = fewer, looser colliders."), settings.mergeTolerance, 0f, 0.5f);
            settings.minThickness = EditorGUILayout.FloatField(new GUIContent("Min thickness (m)", "Flat meshes get at least this thickness."), settings.minThickness);
            settings.allowRound = EditorGUILayout.Toggle(new GUIContent("Allow capsule / sphere", "Use one capsule or sphere when it fits better (pillars, barrels)."), settings.allowRound);
            settings.skipSmallerThan = EditorGUILayout.FloatField(new GUIContent("Skip smaller than (m)", "Small decorations don't get colliders."), settings.skipSmallerThan);
            if (EditorGUI.EndChangeCheck()) { previewDirty = true; SceneView.RepaintAll(); }

            removeMeshColliders = EditorGUILayout.Toggle(new GUIContent("Remove MeshColliders", "Delete the MeshCollider of each processed mesh."), removeMeshColliders);
            showPreview = EditorGUILayout.Toggle("Show preview", showPreview);

            EditorGUILayout.Space(8);
            DrawSceneSection();
            EditorGUILayout.Space(8);
            DrawPrefabSection();

            if (!string.IsNullOrEmpty(status)) EditorGUILayout.HelpBox(status, MessageType.Info);
            EditorGUILayout.EndScrollView();
        }

        private void DrawSceneSection()
        {
            EditorGUILayout.LabelField("Selected in the scene", EditorStyles.boldLabel);
            GameObject[] selection = SceneSelection;
            if (selection.Length == 0)
            {
                EditorGUILayout.HelpBox("Select walls, floors or props in the Hierarchy (a parent selects all its children).", MessageType.None);
                return;
            }

            RefreshPreview();
            int before = preview.Sum(p => p.filter.GetComponents<MeshCollider>().Length);
            int after = preview.Sum(p => p.fit.Shapes.Count);
            int triangles = preview.Where(p => p.filter.GetComponent<MeshCollider>() != null).Sum(p => p.fit.SourceTriangles);
            float tight = preview.Count > 0 ? preview.Average(p => p.fit.Tightness) : 0f;

            EditorGUILayout.LabelField("Meshes", preview.Count.ToString());
            EditorGUILayout.LabelField("MeshColliders now", $"{before} ({triangles:N0} triangles)");
            EditorGUILayout.LabelField("Colliders after", $"{after} ({preview.Sum(p => p.fit.Shapes.Count(s => s.Kind == ShapeKind.Box))} box, {preview.Sum(p => p.fit.Shapes.Count(s => s.Kind != ShapeKind.Box))} round)");
            EditorGUILayout.LabelField(new GUIContent("Average fit", "How much of the colliders' volume is really the object. Low = a lot of air inside the colliders."), new GUIContent($"{tight:P0}"));

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Apply to selection", GUILayout.Height(26))) ApplyToScene(selection);
                if (GUILayout.Button("Remove generated", GUILayout.Height(26)))
                {
                    Undo.SetCurrentGroupName("Remove generated colliders");
                    int removed = selection.Sum(g => ColliderApplier.RemoveGenerated(g.transform, useUndo: true));
                    status = $"Removed {removed} generated group(s). The MeshColliders that were deleted come back with Ctrl+Z only.";
                    previewDirty = true;
                }
            }
        }

        private void DrawPrefabSection()
        {
            EditorGUILayout.LabelField("Selected prefabs (Project window)", EditorStyles.boldLabel);
            string[] prefabs = PrefabSelection;
            if (prefabs.Length == 0)
            {
                EditorGUILayout.HelpBox("Select prefabs in the Project window to change the prefab itself: every copy in every scene gets the colliders. There is no Ctrl+Z for this; use version control.", MessageType.None);
                return;
            }

            EditorGUILayout.LabelField("Prefabs", prefabs.Length.ToString());
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Apply to prefabs", GUILayout.Height(26))) ProcessPrefabs(prefabs, removeOnly: false);
                if (GUILayout.Button("Remove generated", GUILayout.Height(26))) ProcessPrefabs(prefabs, removeOnly: true);
            }
        }

        private void RefreshPreview()
        {
            if (!previewDirty) return;
            preview.Clear();
            foreach (MeshFilter mf in ColliderApplier.FindTargets(SceneSelection, settings))
                preview.Add((mf, ColliderFitCore.Fit(mf.sharedMesh, settings, mf.transform.lossyScale)));
            previewDirty = false;
        }

        private void ApplyToScene(GameObject[] selection)
        {
            RefreshPreview();
            Undo.SetCurrentGroupName("Fit colliders");
            int group = Undo.GetCurrentGroup();
            int created = 0;
            foreach ((MeshFilter filter, FitResult fit) in preview)
                created += ColliderApplier.Apply(filter, fit, removeMeshColliders, useUndo: true);
            Undo.CollapseUndoOperations(group);

            status = $"{preview.Count} mesh(es) → {created} collider(s). Ctrl+Z undoes it. If these are prefab instances, use Overrides > Apply to save them in the prefab.";
            previewDirty = true;
        }

        private void ProcessPrefabs(string[] paths, bool removeOnly)
        {
            if (!EditorUtility.DisplayDialog("Collider Fitter",
                    $"This changes {paths.Length} prefab asset(s) on disk and can't be undone with Ctrl+Z. Continue?", "Yes", "Cancel"))
                return;

            var lines = new List<string>();
            try
            {
                for (int i = 0; i < paths.Length; i++)
                {
                    EditorUtility.DisplayProgressBar("Collider Fitter", paths[i], i / (float)paths.Length);
                    lines.Add(ColliderApplier.ProcessPrefabAsset(paths[i], settings, removeMeshColliders, removeOnly));
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
            status = string.Join("\n", lines);
            previewDirty = true;
        }

        /// <summary>Draws the colliders that would be created, in green, on the selected objects.</summary>
        private void DrawPreview(SceneView view)
        {
            if (!showPreview || SceneSelection.Length == 0) return;
            RefreshPreview();

            Handles.color = new Color(0.2f, 1f, 0.3f, 0.9f);
            foreach ((MeshFilter filter, FitResult fit) in preview)
            {
                if (filter == null) continue;
                using (new Handles.DrawingScope(Handles.color, filter.transform.localToWorldMatrix))
                {
                    foreach (FitShape s in fit.Shapes) DrawShape(s);
                }
            }
        }

        private static void DrawShape(FitShape s)
        {
            switch (s.Kind)
            {
                case ShapeKind.Box:
                    Handles.DrawWireCube(s.Center, s.Size);
                    break;
                case ShapeKind.Sphere:
                    Handles.DrawWireDisc(s.Center, Vector3.up, s.Radius);
                    Handles.DrawWireDisc(s.Center, Vector3.right, s.Radius);
                    Handles.DrawWireDisc(s.Center, Vector3.forward, s.Radius);
                    break;
                case ShapeKind.Capsule:
                    Vector3 axis = s.Direction == 0 ? Vector3.right : s.Direction == 1 ? Vector3.up : Vector3.forward;
                    float half = Mathf.Max(0f, s.Height * 0.5f - s.Radius);
                    Vector3 top = s.Center + axis * half, bottom = s.Center - axis * half;
                    Handles.DrawWireDisc(top, axis, s.Radius);
                    Handles.DrawWireDisc(bottom, axis, s.Radius);
                    Vector3 side1 = Vector3.Cross(axis, axis == Vector3.up ? Vector3.right : Vector3.up).normalized * s.Radius;
                    Vector3 side2 = Vector3.Cross(axis, side1).normalized * s.Radius;
                    foreach (Vector3 o in new[] { side1, -side1, side2, -side2 }) Handles.DrawLine(top + o, bottom + o);
                    Handles.DrawWireArc(top, side2, side1, 180f, s.Radius);
                    Handles.DrawWireArc(top, side1, -side2, 180f, s.Radius);
                    Handles.DrawWireArc(bottom, side2, -side1, 180f, s.Radius);
                    Handles.DrawWireArc(bottom, side1, side2, 180f, s.Radius);
                    break;
            }
        }
    }
}
