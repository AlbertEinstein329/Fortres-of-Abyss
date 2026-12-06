using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AbyssTools.AnimationTools
{
    /// <summary>
    /// Tools > Abyss > Animation Event Editor. Scrub a clip on a character, mark the hit frame,
    /// write the windupTime of an enemy from it, and check a folder for clips missing their events.
    /// </summary>
    public sealed class AnimationEventEditorWindow : EditorWindow
    {
        private static readonly string[] PresetFunctions = { "AnimEvent_ActionHit", "AnimEvent_ActionEnd", "AnimEvent_Strike" };

        // Preview and clip
        [SerializeField] private Animator previewCharacter;
        [SerializeField] private AnimationClip clip;
        [SerializeField] private float time;
        [SerializeField] private float speed = 1f;
        private bool playing;
        private double lastTick;

        // Events being edited (saved only on Save)
        private List<AnimationEvent> events = new List<AnimationEvent>();
        private bool dirty;
        [SerializeField] private string customFunction = "";

        // Windup
        [SerializeField] private Object windupTarget;
        [SerializeField] private string windupField = "windupTime";
        [SerializeField] private string windupFunction = "AnimEvent_Strike";
        [SerializeField] private float stateSpeed = 1f;
        [SerializeField] private float extraDelay = 0f;

        // Folder check
        [SerializeField] private DefaultAsset checkFolder;
        [SerializeField] private string requiredFunctions = "AnimEvent_ActionHit, AnimEvent_ActionEnd";
        [SerializeField] private string checkFilter = "Attack, Skill";
        private List<(AnimationClip clip, string missing)> checkResults = new List<(AnimationClip, string)>();
        private bool checkRun;

        private Vector2 scroll;
        private string status = "";

        [MenuItem("Tools/Abyss/Animation Event Editor")]
        public static void Open() => GetWindow<AnimationEventEditorWindow>("Animation Events");

        private void OnEnable()
        {
            EditorApplication.update += Tick;
            if (clip == null && Selection.activeObject is AnimationClip selected) SetClip(selected);
            else if (clip != null) events = ClipEventIO.Load(clip);
            if (previewCharacter == null && Selection.activeGameObject != null)
                previewCharacter = Selection.activeGameObject.GetComponentInParent<Animator>();
        }

        private void OnDisable()
        {
            EditorApplication.update -= Tick;
            playing = false;
            ClipPreview.Stop();
            if (dirty && clip != null && EditorUtility.DisplayDialog("Animation events", $"Save the event changes in '{clip.name}'?", "Save", "Discard"))
                SaveEvents();
        }

        private void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            DrawClipSection();
            if (clip != null)
            {
                DrawTimeline();
                DrawEvents();
                DrawWindup();
            }
            DrawFolderCheck();
            if (!string.IsNullOrEmpty(status)) EditorGUILayout.HelpBox(status, MessageType.Info);
            EditorGUILayout.EndScrollView();
        }

        // ---------- Clip ----------

        private void DrawClipSection()
        {
            Header("Clip");
            previewCharacter = (Animator)EditorGUILayout.ObjectField(new GUIContent("Preview character", "Optional: a character in the scene to pose while scrubbing."), previewCharacter, typeof(Animator), true);
            if (previewCharacter != null && EditorUtility.IsPersistent(previewCharacter))
            {
                EditorGUILayout.HelpBox("Use a character in the scene, not the prefab asset.", MessageType.Warning);
                previewCharacter = null;
            }

            // Clips of the preview character's controller, for quick access.
            if (previewCharacter != null && previewCharacter.runtimeAnimatorController != null)
            {
                AnimationClip[] clips = previewCharacter.runtimeAnimatorController.animationClips.Distinct().OrderBy(c => c.name).ToArray();
                int index = System.Array.IndexOf(clips, clip);
                int picked = EditorGUILayout.Popup("From controller", index, clips.Select(c => c.name).ToArray());
                if (picked != index && picked >= 0) SetClip(clips[picked]);
            }

            EditorGUI.BeginChangeCheck();
            var other = (AnimationClip)EditorGUILayout.ObjectField("Clip", clip, typeof(AnimationClip), false);
            if (EditorGUI.EndChangeCheck()) SetClip(other);

            if (clip == null)
            {
                EditorGUILayout.HelpBox("Pick a clip (or select one in the Project and reopen the window).", MessageType.None);
                return;
            }

            // Previous / next clip in the same folder: go through all attacks of a weapon quickly.
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("◀ Prev in folder")) StepClip(-1);
                EditorGUILayout.LabelField(ClipEventIO.IsInsideModel(clip) ? "Inside a model (FBX): saved in its import settings" : ".anim file", EditorStyles.centeredGreyMiniLabel);
                if (GUILayout.Button("Next in folder ▶")) StepClip(1);
            }
        }

        private void SetClip(AnimationClip newClip)
        {
            if (newClip == clip) return;
            if (dirty && clip != null && EditorUtility.DisplayDialog("Animation events", $"Save the event changes in '{clip.name}'?", "Save", "Discard"))
                SaveEvents();
            clip = newClip;
            time = 0f;
            playing = false;
            dirty = false;
            events = ClipEventIO.Load(clip);
            Sample();
        }

        private void StepClip(int direction)
        {
            string folder = System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(clip)).Replace('\\', '/');
            List<AnimationClip> clips = AssetDatabase.FindAssets("t:AnimationClip", new[] { folder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => System.IO.Path.GetDirectoryName(p).Replace('\\', '/') == folder)
                .SelectMany(p => AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>())
                .Where(c => !c.name.StartsWith("__preview"))
                .OrderBy(c => c.name).ToList();
            if (clips.Count == 0) return;
            int i = clips.IndexOf(clip);
            SetClip(clips[(i + direction + clips.Count) % clips.Count]);
        }

        // ---------- Timeline ----------

        private void DrawTimeline()
        {
            Header($"Timeline  ({clip.length:0.00} s, {Frames(clip.length)} frames)");

            Rect rect = GUILayoutUtility.GetRect(10, 34, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(rect, new Color(0.16f, 0.16f, 0.16f));

            // Second ticks.
            for (float s = 0f; s <= clip.length; s += 0.1f)
            {
                float x = rect.x + rect.width * (s / clip.length);
                bool whole = Mathf.Abs(s - Mathf.Round(s)) < 0.001f;
                EditorGUI.DrawRect(new Rect(x, rect.yMax - (whole ? 10 : 5), 1, whole ? 10 : 5), new Color(1, 1, 1, 0.25f));
            }

            // Events: green = hit, red = end, yellow = others.
            foreach (AnimationEvent e in events)
            {
                float x = rect.x + rect.width * Mathf.Clamp01(e.time / clip.length);
                Color c = e.functionName.Contains("Hit") || e.functionName.Contains("Strike") ? new Color(0.3f, 1f, 0.4f)
                    : e.functionName.Contains("End") ? new Color(1f, 0.35f, 0.3f) : new Color(1f, 0.85f, 0.2f);
                EditorGUI.DrawRect(new Rect(x - 1, rect.y, 3, rect.height), c);
            }

            // Playhead.
            float px = rect.x + rect.width * (time / Mathf.Max(clip.length, 0.0001f));
            EditorGUI.DrawRect(new Rect(px - 1, rect.y, 2, rect.height), Color.white);

            // Click or drag to scrub.
            Event ev = Event.current;
            if ((ev.type == EventType.MouseDown || ev.type == EventType.MouseDrag) && rect.Contains(ev.mousePosition))
            {
                playing = false;
                time = Mathf.Clamp01((ev.mousePosition.x - rect.x) / rect.width) * clip.length;
                Sample();
                ev.Use();
                Repaint();
            }

            EditorGUI.BeginChangeCheck();
            time = EditorGUILayout.Slider($"Time (frame {Frames(time)}, {time / Mathf.Max(clip.length, 0.0001f):P0})", time, 0f, clip.length);
            if (EditorGUI.EndChangeCheck()) { playing = false; Sample(); }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(playing ? "Pause" : "Play")) { playing = !playing; lastTick = EditorApplication.timeSinceStartup; }
                if (GUILayout.Button("< Frame")) Step(-1);
                if (GUILayout.Button("Frame >")) Step(1);
                if (GUILayout.Button("Rest pose")) { playing = false; ClipPreview.Stop(); }
            }
            speed = EditorGUILayout.Slider("Play speed", speed, 0.05f, 2f);
            if (previewCharacter == null)
                EditorGUILayout.HelpBox("Set a Preview character to see the pose in the Scene view while you scrub.", MessageType.None);
        }

        private int Frames(float seconds) => Mathf.RoundToInt(seconds * (clip.frameRate > 0 ? clip.frameRate : 30f));

        private void Step(int frames)
        {
            playing = false;
            float frame = 1f / (clip.frameRate > 0 ? clip.frameRate : 30f);
            time = Mathf.Clamp(time + frames * frame, 0f, clip.length);
            Sample();
        }

        private void Sample()
        {
            if (previewCharacter != null && clip != null) ClipPreview.Sample(previewCharacter.gameObject, clip, time);
        }

        private void Tick()
        {
            if (!playing || clip == null) return;
            double now = EditorApplication.timeSinceStartup;
            time = Mathf.Repeat(time + (float)(now - lastTick) * speed, Mathf.Max(0.0001f, clip.length));
            lastTick = now;
            Sample();
            Repaint();
        }

        // ---------- Events ----------

        private void DrawEvents()
        {
            Header("Events" + (dirty ? "  (not saved)" : ""));

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("Add at playhead:", GUILayout.Width(100));
                foreach (string f in PresetFunctions)
                    if (GUILayout.Button(f.Replace("AnimEvent_", ""), EditorStyles.miniButton)) AddEvent(f, time);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                customFunction = EditorGUILayout.TextField("Custom function", customFunction);
                using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(customFunction)))
                    if (GUILayout.Button("Add", GUILayout.Width(50))) AddEvent(customFunction.Trim(), time);
            }
            if (GUILayout.Button(new GUIContent("Add ActionEnd at 95%", "Typical end marker: near the end so the next action can blend in.")))
                AddEvent("AnimEvent_ActionEnd", clip.length * 0.95f);

            if (events.Count == 0) EditorGUILayout.HelpBox("This clip has no events.", MessageType.None);

            for (int i = 0; i < events.Count; i++)
            {
                AnimationEvent e = events[i];
                using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                {
                    EditorGUI.BeginChangeCheck();
                    e.functionName = EditorGUILayout.TextField(e.functionName, GUILayout.MinWidth(120));
                    float newTime = EditorGUILayout.FloatField(e.time, GUILayout.Width(55));
                    if (EditorGUI.EndChangeCheck()) { e.time = Mathf.Clamp(newTime, 0f, clip.length); dirty = true; }
                    EditorGUILayout.LabelField($"s  f{Frames(e.time)}  {e.time / Mathf.Max(clip.length, 0.0001f):P0}", GUILayout.Width(95));
                    if (GUILayout.Button(new GUIContent("Go", "Move the playhead to this event."), EditorStyles.miniButtonLeft, GUILayout.Width(30))) { time = e.time; playing = false; Sample(); }
                    if (GUILayout.Button(new GUIContent("Here", "Move this event to the playhead."), EditorStyles.miniButtonMid, GUILayout.Width(40))) { e.time = time; dirty = true; }
                    if (GUILayout.Button("X", EditorStyles.miniButtonRight, GUILayout.Width(22))) { events.RemoveAt(i); dirty = true; break; }
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(!dirty))
                {
                    if (GUILayout.Button("Save", GUILayout.Height(24))) SaveEvents();
                    if (GUILayout.Button("Revert", GUILayout.Height(24))) { events = ClipEventIO.Load(clip); dirty = false; }
                }
            }
        }

        private void AddEvent(string function, float at)
        {
            events.Add(new AnimationEvent { functionName = function, time = Mathf.Clamp(at, 0f, clip.length) });
            events = events.OrderBy(e => e.time).ToList();
            dirty = true;
        }

        private void SaveEvents()
        {
            ClipEventIO.Save(clip, events);
            dirty = false;
            status = $"Events saved in '{clip.name}' ({events.Count}).";
        }

        // ---------- Windup ----------

        /// <summary>
        /// windupTime = time from "attack starts" to the strike event. With the clip at normal speed that is
        /// just the event time; a faster state (speed 2) halves it, and a transition delay adds to it.
        /// </summary>
        private void DrawWindup()
        {
            Header("Write windupTime (enemies)");
            windupTarget = EditorGUILayout.ObjectField(new GUIContent("Target", "The asset or component that has the field, e.g. an EnemyData asset."), windupTarget, typeof(Object), true);
            windupField = EditorGUILayout.TextField(new GUIContent("Field", "Serialized field to write, in seconds."), windupField);
            windupFunction = EditorGUILayout.TextField(new GUIContent("Strike event", "The first event with this function marks the hit."), windupFunction);
            stateSpeed = Mathf.Max(0.01f, EditorGUILayout.FloatField(new GUIContent("Animator state speed", "Speed of the attack state in the Animator (1 = normal)."), stateSpeed));
            extraDelay = Mathf.Max(0f, EditorGUILayout.FloatField(new GUIContent("Extra delay (s)", "Time before the clip really starts, e.g. the transition into the attack."), extraDelay));

            AnimationEvent strike = events.Where(e => e.functionName == windupFunction).OrderBy(e => e.time).FirstOrDefault();
            if (strike == null)
            {
                EditorGUILayout.HelpBox($"This clip has no '{windupFunction}' event yet. Add it at the hit frame first.", MessageType.None);
                return;
            }

            float value = strike.time / stateSpeed + extraDelay;
            SerializedProperty prop = null;
            if (windupTarget != null)
            {
                var so = new SerializedObject(windupTarget);
                prop = so.FindProperty(windupField);
            }

            string current = prop != null && prop.propertyType == SerializedPropertyType.Float ? $"{prop.floatValue:0.###} s" : "—";
            EditorGUILayout.LabelField("Result", $"{value:0.###} s  (now: {current})");

            using (new EditorGUI.DisabledScope(prop == null || prop.propertyType != SerializedPropertyType.Float))
            {
                if (GUILayout.Button($"Write {value:0.###} s to {windupField}"))
                {
                    Undo.RecordObject(windupTarget, "Write windupTime");
                    prop.serializedObject.Update();
                    prop.floatValue = value;
                    prop.serializedObject.ApplyModifiedProperties();
                    AssetDatabase.SaveAssets();
                    status = $"{windupTarget.name}.{windupField} = {value:0.###} s (strike at {strike.time:0.###} s / speed {stateSpeed} + {extraDelay} s).";
                }
            }
            if (windupTarget != null && prop == null)
                EditorGUILayout.HelpBox($"'{windupTarget.name}' has no serialized field '{windupField}'.", MessageType.Warning);
        }

        // ---------- Folder check ----------

        private void DrawFolderCheck()
        {
            Header("Check a folder for missing events");
            checkFolder = (DefaultAsset)EditorGUILayout.ObjectField("Folder", checkFolder, typeof(DefaultAsset), false);
            requiredFunctions = EditorGUILayout.TextField(new GUIContent("Required events", "Comma separated."), requiredFunctions);
            checkFilter = EditorGUILayout.TextField(new GUIContent("Only clips whose path contains", "Comma separated; empty = all clips. E.g. Attack, Skill: idles and walks don't need hit events."), checkFilter);

            using (new EditorGUI.DisabledScope(checkFolder == null))
                if (GUILayout.Button("Check")) RunCheck();

            if (!checkRun) return;
            if (checkResults.Count == 0) { EditorGUILayout.HelpBox("Every clip has the required events.", MessageType.Info); return; }

            foreach ((AnimationClip c, string missing) in checkResults)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(c.name, EditorStyles.linkLabel, GUILayout.MaxWidth(260))) SetClip(c);
                    EditorGUILayout.LabelField("missing: " + missing, EditorStyles.miniLabel);
                }
            }
        }

        private void RunCheck()
        {
            string folder = AssetDatabase.GetAssetPath(checkFolder);
            string[] required = requiredFunctions.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();
            string[] filters = checkFilter.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();

            checkResults = new List<(AnimationClip, string)>();
            foreach (string path in AssetDatabase.FindAssets("t:AnimationClip", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).Distinct().OrderBy(p => p))
            {
                if (filters.Length > 0 && !filters.Any(f => path.IndexOf(f, System.StringComparison.OrdinalIgnoreCase) >= 0)) continue;
                foreach (AnimationClip c in AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(x => !x.name.StartsWith("__preview")))
                {
                    var names = ClipEventIO.Load(c).Select(e => e.functionName).ToList();
                    string[] missing = required.Where(r => !names.Contains(r)).ToArray();
                    if (missing.Length > 0) checkResults.Add((c, string.Join(", ", missing)));
                }
            }
            checkRun = true;
            status = $"Checked '{folder}': {checkResults.Count} clip(s) missing events.";
        }

        private static void Header(string text)
        {
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField(text, EditorStyles.boldLabel);
        }
    }
}
