using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace AbyssTools.AnimationTools
{
    /// <summary>
    /// Tools > Abyss > Arms Animator Builder. Pick the weapon folders (each with Actions/ and Skills/),
    /// check the role of each subfolder and build the Animator Controller in one click.
    /// </summary>
    public sealed class ArmsAnimatorBuilderWindow : EditorWindow
    {
        private const string DefaultController = "Assets/Animation/Player/PlayerArms_Generated.controller";
        private const string DefaultMask = "Assets/Animation/Player/ArmsOnly.mask";

        private static readonly (string name, int value)[] WeaponTypes =
        {
            ("Sword", 1), ("Axe", 2), ("Bow", 4), ("Dagger", 8), ("Staff", 16), ("Wand", 32)
        };

        [SerializeField] private List<WeaponEntry> weapons = new List<WeaponEntry>();
        [SerializeField] private string controllerPath = DefaultController;
        [SerializeField] private bool useArmsMask = true;
        [SerializeField] private float transitionDuration = 0.1f;
        private Vector2 scroll;
        private string report = "";

        [MenuItem("Tools/Abyss/Arms Animator Builder")]
        public static void Open() => GetWindow<ArmsAnimatorBuilderWindow>("Arms Animator");

        private void OnEnable()
        {
            if (weapons.Count > 0) return;
            // First time: suggest the folders that already exist in this project.
            TryAdd("Assets/Animation/Player/SwordShield", 1);
            TryAdd("Assets/Animation/Player/Bow", 4);
        }

        private void TryAdd(string path, int type)
        {
            var folder = AssetDatabase.LoadAssetAtPath<DefaultAsset>(path);
            if (folder == null) return;
            var entry = new WeaponEntry { folder = folder, weaponType = type };
            ArmsRecipeScanner.Scan(entry);
            weapons.Add(entry);
        }

        private void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);

            EditorGUILayout.LabelField("Output", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                controllerPath = EditorGUILayout.TextField("Controller", controllerPath);
                if (GUILayout.Button("...", GUILayout.Width(28)))
                {
                    string picked = EditorUtility.SaveFilePanelInProject("Animator Controller", System.IO.Path.GetFileNameWithoutExtension(controllerPath), "controller", "Where to build the controller? An existing one is rebuilt in place.", System.IO.Path.GetDirectoryName(controllerPath));
                    if (!string.IsNullOrEmpty(picked)) controllerPath = picked;
                }
            }
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath) != null)
                EditorGUILayout.HelpBox("This controller exists: it will be emptied and rebuilt (same asset, so prefabs keep pointing to it). Hand-made changes inside it are lost.", MessageType.Warning);

            useArmsMask = EditorGUILayout.ToggleLeft(new GUIContent("Arms-only Avatar Mask", "Only arms and fingers move. The torso of full-body clips (slashes, spins) stays still, so the arms don't leave the camera."), useArmsMask);
            transitionDuration = EditorGUILayout.Slider("Transition time (s)", transitionDuration, 0f, 0.5f);

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Weapons", EditorStyles.boldLabel);
            for (int i = 0; i < weapons.Count; i++)
            {
                if (DrawWeapon(weapons[i])) { weapons.RemoveAt(i); break; }
            }
            if (GUILayout.Button("+ Add weapon folder")) weapons.Add(new WeaponEntry());

            EditorGUILayout.Space(8);
            using (new EditorGUI.DisabledScope(weapons.All(w => w.folder == null)))
            {
                if (GUILayout.Button("Build Animator Controller", GUILayout.Height(30))) Build();
            }

            if (!string.IsNullOrEmpty(report)) EditorGUILayout.HelpBox(report, MessageType.Info);
            EditorGUILayout.EndScrollView();
        }

        /// <summary>Returns true if the weapon was removed.</summary>
        private bool DrawWeapon(WeaponEntry w)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    w.expanded = EditorGUILayout.Foldout(w.expanded, w.Name, true);
                    if (GUILayout.Button("Rescan", EditorStyles.miniButton, GUILayout.Width(60))) ArmsRecipeScanner.Scan(w);
                    if (GUILayout.Button("X", EditorStyles.miniButton, GUILayout.Width(22))) return true;
                }
                if (!w.expanded) return false;

                EditorGUI.BeginChangeCheck();
                w.folder = (DefaultAsset)EditorGUILayout.ObjectField(new GUIContent("Folder", "The weapon folder, with Actions/ and Skills/ inside."), w.folder, typeof(DefaultAsset), false);
                if (EditorGUI.EndChangeCheck()) { w.rules.Clear(); ArmsRecipeScanner.Scan(w); }

                int typeIndex = System.Array.FindIndex(WeaponTypes, t => t.value == w.weaponType);
                int picked = EditorGUILayout.Popup(new GUIContent("WeaponType", "The value the code puts in the WeaponType int for this weapon."), typeIndex, WeaponTypes.Select(t => $"{t.name} ({t.value})").ToArray());
                if (picked >= 0) w.weaponType = WeaponTypes[picked].value;

                if (w.rules.Count == 0)
                {
                    EditorGUILayout.HelpBox("No Actions/ or Skills/ subfolders found.", MessageType.None);
                    return false;
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("Folder", EditorStyles.miniBoldLabel, GUILayout.Width(150));
                    EditorGUILayout.LabelField("Role", EditorStyles.miniBoldLabel, GUILayout.Width(90));
                    EditorGUILayout.LabelField("Parameter", EditorStyles.miniBoldLabel, GUILayout.Width(110));
                    EditorGUILayout.LabelField(new GUIContent("Speed", "Scale with AttackSpeed"), EditorStyles.miniBoldLabel, GUILayout.Width(45));
                    EditorGUILayout.LabelField("Clips", EditorStyles.miniBoldLabel);
                }
                foreach (FolderRule r in w.rules)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.LabelField(new GUIContent(r.displayName, r.folderPath), GUILayout.Width(150));
                        r.role = (FolderRole)EditorGUILayout.EnumPopup(r.role, GUILayout.Width(90));
                        using (new EditorGUI.DisabledScope(r.role == FolderRole.Idle || r.role == FolderRole.Equip || r.role == FolderRole.Ignore))
                            r.parameter = EditorGUILayout.TextField(r.parameter, GUILayout.Width(110));
                        using (new EditorGUI.DisabledScope(r.role != FolderRole.OneShot))
                            r.useAttackSpeed = EditorGUILayout.Toggle(r.useAttackSpeed, GUILayout.Width(45));
                        EditorGUILayout.LabelField(string.Join(", ", ArmsRecipeScanner.ClipsIn(r.folderPath).Select(c => c.name)), EditorStyles.miniLabel);
                    }
                }
            }
            return false;
        }

        private void Build()
        {
            if (!controllerPath.EndsWith(".controller")) { report = "The controller path must end in .controller."; return; }
            string dir = System.IO.Path.GetDirectoryName(controllerPath).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(dir)) { report = $"The folder {dir} doesn't exist."; return; }

            var options = new ArmsAnimatorBuilder.Options
            {
                transitionDuration = transitionDuration,
                mask = useArmsMask ? ArmsAnimatorBuilder.CreateArmsOnlyMask(DefaultMask) : null
            };
            List<string> lines = ArmsAnimatorBuilder.Build(controllerPath, weapons, options);
            report = string.Join("\n", lines);
            EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath));
        }
    }
}
