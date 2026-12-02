using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AbyssTools.SceneValidator
{
    /// <summary>Tools > Abyss > Scene Validator. Click an issue to select it, double-click to frame it.</summary>
    public sealed class SceneValidatorWindow : EditorWindow
    {
        private List<ValidationIssue> issues = new List<ValidationIssue>();
        private SceneValidatorSettings settings;
        private Vector2 scroll;
        private bool showRules;
        private bool showErrors = true, showWarnings = true, showInfos = true;
        private string lastRunInfo = "Not run yet.";
        private ValidationIssue selected;

        private GUIContent errorIcon, warningIcon, infoIcon;

        [MenuItem("Tools/Abyss/Scene Validator")]
        public static void Open() => GetWindow<SceneValidatorWindow>("Scene Validator");

        private void OnEnable()
        {
            errorIcon = EditorGUIUtility.IconContent("console.erroricon.sml");
            warningIcon = EditorGUIUtility.IconContent("console.warnicon.sml");
            infoIcon = EditorGUIUtility.IconContent("console.infoicon.sml");
            settings = SceneValidatorSettings.LoadOrDefault();

            SceneView.duringSceneGui += DrawInSceneView;
            EditorSceneManager.activeSceneChangedInEditMode += OnSceneChanged;
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= DrawInSceneView;
            EditorSceneManager.activeSceneChangedInEditMode -= OnSceneChanged;
        }

        private void OnSceneChanged(Scene from, Scene to)
        {
            issues.Clear();
            selected = null;
            lastRunInfo = "Scene changed. Run again.";
            Repaint();
        }

        private void RunValidation()
        {
            if (settings == null) settings = SceneValidatorSettings.LoadOrDefault();
            Scene scene = SceneManager.GetActiveScene();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            issues = SceneValidator.Run(scene, settings);
            selected = null;
            lastRunInfo = $"'{scene.name}' checked in {watch.ElapsedMilliseconds} ms.";
            SceneView.RepaintAll();
        }

        private void OnGUI()
        {
            DrawToolbar();
            DrawSettings();
            DrawRules();
            EditorGUILayout.LabelField(lastRunInfo, EditorStyles.miniLabel);
            DrawIssues();
        }

        private void DrawToolbar()
        {
            int errors = issues.Count(i => i.Severity == Severity.Error);
            int warnings = issues.Count(i => i.Severity == Severity.Warning);
            int infos = issues.Count(i => i.Severity == Severity.Info);

            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button("Run", EditorStyles.toolbarButton, GUILayout.Width(60))) RunValidation();
                GUILayout.FlexibleSpace();
                showErrors = GUILayout.Toggle(showErrors, new GUIContent(" " + errors, errorIcon.image), EditorStyles.toolbarButton);
                showWarnings = GUILayout.Toggle(showWarnings, new GUIContent(" " + warnings, warningIcon.image), EditorStyles.toolbarButton);
                showInfos = GUILayout.Toggle(showInfos, new GUIContent(" " + infos, infoIcon.image), EditorStyles.toolbarButton);
            }
        }

        private void DrawSettings()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                bool isAsset = settings != null && AssetDatabase.Contains(settings);
                var picked = (SceneValidatorSettings)EditorGUILayout.ObjectField("Settings", isAsset ? settings : null, typeof(SceneValidatorSettings), false);
                if (picked != null) settings = picked;
                else if (isAsset) settings = SceneValidatorSettings.LoadOrDefault();

                if (!isAsset && GUILayout.Button("Create", GUILayout.Width(60))) CreateSettingsAsset();
            }
            if (settings != null && !AssetDatabase.Contains(settings))
                EditorGUILayout.HelpBox("Using default settings. Click Create to save an editable settings asset.", MessageType.None);
        }

        private void CreateSettingsAsset()
        {
            string path = EditorUtility.SaveFilePanelInProject("Scene Validator Settings", "SceneValidatorSettings", "asset", "Where to save the settings?");
            if (string.IsNullOrEmpty(path)) return;
            var asset = CreateInstance<SceneValidatorSettings>();
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            settings = asset;
            EditorGUIUtility.PingObject(asset);
        }

        private void DrawRules()
        {
            showRules = EditorGUILayout.Foldout(showRules, "Rules", true);
            if (!showRules) return;

            EditorGUI.indentLevel++;
            foreach (IValidationRule rule in SceneValidator.Rules)
            {
                bool enabled = SceneValidator.IsEnabled(rule);
                bool now = EditorGUILayout.ToggleLeft(new GUIContent(rule.Name, rule.Description), enabled);
                if (now != enabled) SceneValidator.SetEnabled(rule, now);
            }
            EditorGUI.indentLevel--;
        }

        private void DrawIssues()
        {
            if (issues.Count == 0)
            {
                EditorGUILayout.HelpBox(lastRunInfo.StartsWith("Not") || lastRunInfo.StartsWith("Scene changed") ? "Press Run." : "No issues found.", MessageType.Info);
                return;
            }

            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (ValidationIssue issue in issues)
            {
                if (!IsVisible(issue)) continue;
                DrawIssueRow(issue);
            }
            EditorGUILayout.EndScrollView();
        }

        private bool IsVisible(ValidationIssue issue) => issue.Severity switch
        {
            Severity.Error => showErrors,
            Severity.Warning => showWarnings,
            _ => showInfos
        };

        private void DrawIssueRow(ValidationIssue issue)
        {
            GUIContent icon = issue.Severity switch
            {
                Severity.Error => errorIcon,
                Severity.Warning => warningIcon,
                _ => infoIcon
            };

            var style = new GUIStyle(EditorStyles.label) { wordWrap = true, richText = false };
            var content = new GUIContent($"[{issue.RuleName}] {issue.Message}", icon.image);
            float height = Mathf.Max(20f, style.CalcHeight(content, position.width - 20f));
            Rect rect = GUILayoutUtility.GetRect(content, style, GUILayout.Height(height));

            if (issue == selected) EditorGUI.DrawRect(rect, new Color(0.24f, 0.48f, 0.9f, 0.35f));
            GUI.Label(rect, content, style);

            Event e = Event.current;
            if (e.type == EventType.MouseDown && rect.Contains(e.mousePosition))
            {
                selected = issue;
                Focus(issue, e.clickCount > 1);
                e.Use();
                Repaint();
            }
        }

        private static void Focus(ValidationIssue issue, bool frame)
        {
            if (issue.Target != null)
            {
                Selection.activeObject = issue.Target;
                EditorGUIUtility.PingObject(issue.Target);
                if (frame) SceneView.lastActiveSceneView?.FrameSelected();
            }
            else if (issue.WorldPosition.HasValue && SceneView.lastActiveSceneView != null)
            {
                SceneView.lastActiveSceneView.LookAt(issue.WorldPosition.Value, SceneView.lastActiveSceneView.rotation, frame ? 4f : 10f);
            }
        }

        /// <summary>Draws a marker at every issue that has a world position (e.g. fall holes).</summary>
        private void DrawInSceneView(SceneView view)
        {
            foreach (ValidationIssue issue in issues)
            {
                if (!issue.WorldPosition.HasValue || !IsVisible(issue)) continue;
                Vector3 p = issue.WorldPosition.Value;
                Color color = issue.Severity == Severity.Error ? Color.red : new Color(1f, 0.75f, 0f);
                if (issue == selected) color = Color.cyan;

                Handles.color = color;
                Handles.DrawWireDisc(p, Vector3.up, 0.4f);
                Handles.DrawLine(p, p + Vector3.up * 2f);
            }
        }
    }
}
