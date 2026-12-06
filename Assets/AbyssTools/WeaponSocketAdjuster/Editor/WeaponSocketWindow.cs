using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AbyssTools.WeaponSocketAdjuster
{
    /// <summary>
    /// Tools > Abyss > Weapon Socket Adjuster.
    /// Pose the character with an animation, place the weapon in its hand with the handles, save it to the prefab.
    /// </summary>
    public sealed class WeaponSocketWindow : EditorWindow
    {
        private enum HandleMode { Move, Rotate, None }

        private static readonly HumanBodyBones[] CommonBones =
        {
            HumanBodyBones.RightHand, HumanBodyBones.LeftHand, HumanBodyBones.Chest,
            HumanBodyBones.Spine, HumanBodyBones.Hips, HumanBodyBones.Head
        };

        // Character and bone
        [SerializeField] private Animator animator;
        [SerializeField] private bool useCustomBone;
        [SerializeField] private int humanBoneIndex;
        [SerializeField] private Transform customBone;
        [SerializeField] private string socketName = "WeaponSocket_R";

        // Weapons: a list, so several can be compared in the same socket.
        [SerializeField] private List<GameObject> weapons = new List<GameObject>();
        [SerializeField] private int weaponIndex;
        [SerializeField] private bool previewOnly = true;

        // Presets
        [SerializeField] private WeaponGripPreset preset;

        // Copy to other characters
        [SerializeField] private bool copyPermanentWeapons = true;

        private GameObject weaponPrefab
        {
            get
            {
                if (weapons == null || weapons.Count == 0) return null;
                weaponIndex = Mathf.Clamp(weaponIndex, 0, weapons.Count - 1);
                return weapons[weaponIndex];
            }
        }

        // Animation
        [SerializeField] private AnimationClip clip;
        [SerializeField] private float time;
        [SerializeField] private float speed = 1f;
        private bool playing;
        private double lastTick;

        // Scene view
        [SerializeField] private HandleMode handleMode = HandleMode.Move;
        private string status = "";
        private Vector2 scroll;

        private Transform Bone
        {
            get
            {
                if (useCustomBone || animator == null || !animator.isHuman) return customBone;
                return animator.GetBoneTransform(CommonBones[Mathf.Clamp(humanBoneIndex, 0, CommonBones.Length - 1)]);
            }
        }

        private Transform Socket => WeaponSocketUtility.FindSocket(Bone, socketName);

        [MenuItem("Tools/Abyss/Weapon Socket Adjuster")]
        public static void Open() => GetWindow<WeaponSocketWindow>("Weapon Socket");

        private void OnEnable()
        {
            SceneView.duringSceneGui += OnSceneGUI;
            EditorApplication.update += Tick;

            // Reopening the window: pick up the character and, if possible, the socket that is selected.
            GameObject selected = Selection.activeGameObject;
            if (animator == null && selected != null)
                animator = selected.GetComponentInParent<Animator>();
            if (animator != null && selected != null && WeaponSocketUtility.FindSockets(animator.transform).Contains(selected.transform))
                UseSocket(selected.transform);
            else
                AutoPickSocket();
        }

        /// <summary>Points the window at an existing socket: its parent becomes the bone, its name the socket name.</summary>
        private void UseSocket(Transform socket)
        {
            if (socket == null || socket.parent == null) return;
            Transform bone = socket.parent;
            socketName = socket.name;

            int humanIndex = -1;
            if (animator != null && animator.isHuman)
                humanIndex = System.Array.FindIndex(CommonBones, b => animator.GetBoneTransform(b) == bone);

            if (humanIndex >= 0)
            {
                useCustomBone = false;
                humanBoneIndex = humanIndex;
            }
            else
            {
                useCustomBone = true;
                customBone = bone;
            }
            status = $"Editing existing socket '{socket.name}' on '{bone.name}'.";
        }

        /// <summary>If the current bone/name finds nothing but the character already has sockets, use the first one.</summary>
        private void AutoPickSocket()
        {
            if (animator == null || Socket != null) return;
            List<Transform> sockets = WeaponSocketUtility.FindSockets(animator.transform);
            if (sockets.Count > 0) UseSocket(sockets[0]);
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= OnSceneGUI;
            EditorApplication.update -= Tick;
            playing = false;
            AnimationPreview.Stop();
            Transform socket = Socket;
            if (socket != null) WeaponSocketUtility.RemovePreviews(socket);
        }

        private void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            DrawCharacter();
            if (animator != null)
            {
                DrawBone();
                DrawSocket();
                DrawPresets();
                DrawWeapon();
                DrawAnimation();
                DrawSave();
                DrawCopy();
            }
            if (!string.IsNullOrEmpty(status)) EditorGUILayout.HelpBox(status, MessageType.Info);
            EditorGUILayout.EndScrollView();
        }

        // ---------- 1. Character ----------

        private void DrawCharacter()
        {
            Header("1. Character (in the scene)");
            EditorGUI.BeginChangeCheck();
            var picked = (Animator)EditorGUILayout.ObjectField("Animator", animator, typeof(Animator), true);
            if (EditorGUI.EndChangeCheck()) SetCharacter(picked);

            GameObject selected = Selection.activeGameObject;
            Animator selectedAnimator = selected != null ? selected.GetComponentInParent<Animator>() : null;
            if (selectedAnimator != null && selectedAnimator != animator && GUILayout.Button("Use selected: " + selectedAnimator.name))
                SetCharacter(selectedAnimator);

            if (animator == null)
                EditorGUILayout.HelpBox("Drag a character from the Hierarchy (it needs an Animator). Use an instance in the scene, not the prefab asset.", MessageType.None);
            else if (EditorUtility.IsPersistent(animator))
            {
                EditorGUILayout.HelpBox("That is a prefab asset. Drag the character into the scene and use the instance.", MessageType.Warning);
                animator = null;
            }
        }

        private void SetCharacter(Animator newAnimator)
        {
            playing = false;
            AnimationPreview.Stop();
            Transform old = Socket;
            if (old != null) WeaponSocketUtility.RemovePreviews(old);
            animator = newAnimator;
            clip = null;
            time = 0f;
            status = "";
            AutoPickSocket();
        }

        // ---------- 2. Bone ----------

        private void DrawBone()
        {
            Header("2. Bone that holds the weapon");
            if (animator.isHuman)
            {
                useCustomBone = EditorGUILayout.Toggle("Custom bone", useCustomBone);
                if (!useCustomBone)
                    humanBoneIndex = EditorGUILayout.Popup("Humanoid bone", humanBoneIndex, CommonBones.Select(b => b.ToString()).ToArray());
            }
            else
            {
                useCustomBone = true;
                EditorGUILayout.HelpBox("Generic rig: pick the bone by hand.", MessageType.None);
            }

            if (useCustomBone)
                customBone = (Transform)EditorGUILayout.ObjectField("Bone", customBone, typeof(Transform), true);

            Transform bone = Bone;
            if (bone == null)
            {
                EditorGUILayout.HelpBox("No bone selected.", MessageType.Warning);
                return;
            }
            if (!bone.IsChildOf(animator.transform))
                EditorGUILayout.HelpBox("That bone is not part of this character.", MessageType.Error);

            EditorGUILayout.LabelField("Using", bone.name, EditorStyles.boldLabel);

            // Many rigs already have a weapon bone (e.g. DEF-weapon-hand). Offer it.
            foreach (Transform child in bone)
            {
                if (child.name.ToLowerInvariant().Contains("weapon") && child.name != socketName &&
                    GUILayout.Button("This bone has a weapon bone: use " + child.name))
                {
                    useCustomBone = true;
                    customBone = child;
                }
            }
        }

        // ---------- 3. Socket ----------

        private void DrawSocket()
        {
            Header("3. Socket (empty object that holds the weapon)");
            DrawExistingSockets();
            socketName = EditorGUILayout.TextField("Socket name", socketName);

            Transform bone = Bone;
            if (bone == null) return;

            Transform socket = Socket;
            if (socket == null)
            {
                if (GUILayout.Button("Create new socket in " + bone.name))
                {
                    WeaponSocketUtility.CreateSocket(bone, socketName);
                    status = "Socket created. Now attach a weapon.";
                }
                return;
            }

            // Offset in real meters, measured along the bone's axes. Rigs exported in centimeters
            // have bones scaled ×100, so the raw localPosition would be 100 times off.
            EditorGUI.BeginChangeCheck();
            Vector3 offset = EditorGUILayout.Vector3Field(new GUIContent("Offset from bone (m)", "Distance in meters along the bone's axes, whatever the rig's scale."), WeaponSocketUtility.GetOffsetMeters(socket));
            Vector3 rotation = EditorGUILayout.Vector3Field("Local rotation", socket.localEulerAngles);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(socket, "Edit weapon socket");
                WeaponSocketUtility.SetOffsetMeters(socket, offset);
                socket.localEulerAngles = rotation;
            }

            handleMode = (HandleMode)GUILayout.Toolbar((int)handleMode, new[] { "Move", "Rotate", "No handle" });
            DrawRotationShortcuts(socket);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Reset"))
                {
                    Undo.RecordObject(socket, "Reset weapon socket");
                    socket.localPosition = Vector3.zero;
                    socket.localRotation = Quaternion.identity;
                }
                if (GUILayout.Button("Select")) Selection.activeTransform = socket;
                if (GUILayout.Button("Copy values"))
                {
                    EditorGUIUtility.systemCopyBuffer = WeaponSocketUtility.Describe(socket);
                    status = "Copied: " + EditorGUIUtility.systemCopyBuffer;
                }
            }

            if (WeaponSocketUtility.HasScaleProblem(socket))
            {
                EditorGUILayout.HelpBox($"The socket's world scale is {socket.lossyScale}. Weapons inside will look bigger or smaller than they are.", MessageType.Warning);
                if (GUILayout.Button("Fix scale")) WeaponSocketUtility.FixScale(socket);
            }
        }

        /// <summary>
        /// Weapons from packs often come lying down or pointing backwards: these buttons turn the socket
        /// 90° around its own axes (red X, green Y, blue Z in the Scene view).
        /// </summary>
        private void DrawRotationShortcuts(Transform socket)
        {
            string[] axes = { "X", "Y", "Z" };
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(new GUIContent("Turn 90°", "Rotate the socket around its own axes: red X, green Y, blue Z."), GUILayout.Width(EditorGUIUtility.labelWidth - 4));
                for (int a = 0; a < 3; a++)
                {
                    if (GUILayout.Button(axes[a] + " -", EditorStyles.miniButtonLeft)) WeaponSocketUtility.RotateLocal(socket, a, -90f);
                    if (GUILayout.Button(axes[a] + " +", EditorStyles.miniButtonRight)) WeaponSocketUtility.RotateLocal(socket, a, 90f);
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(EditorGUIUtility.labelWidth);
                if (GUILayout.Button(new GUIContent("Snap to 15°", "Round the rotation to the nearest 15°."), EditorStyles.miniButton)) WeaponSocketUtility.SnapRotation(socket, 15f);
                if (GUILayout.Button(new GUIContent("Flip 180° (Y)", "The weapon points backwards: turn it around."), EditorStyles.miniButton)) WeaponSocketUtility.RotateLocal(socket, 1, 180f);
                if (GUILayout.Button(new GUIContent("Align with bone", "Rotation back to the bone's own axes."), EditorStyles.miniButton))
                {
                    Undo.RecordObject(socket, "Align weapon socket");
                    socket.localRotation = Quaternion.identity;
                }
            }
        }

        // ---------- Presets ----------

        private void DrawPresets()
        {
            Transform socket = Socket;
            if (socket == null) return;

            Header("Grip presets");
            var presets = AssetDatabase.FindAssets("t:" + nameof(WeaponGripPreset))
                .Select(g => AssetDatabase.LoadAssetAtPath<WeaponGripPreset>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(p => p != null).OrderBy(p => p.name).ToList();

            if (presets.Count > 0)
            {
                int index = presets.IndexOf(preset);
                int picked = EditorGUILayout.Popup(new GUIContent("Saved presets", "Every grip preset in the project."), index, presets.Select(p => $"{p.name}  ({p.grip.BoneLabel})").ToArray());
                if (picked != index && picked >= 0) preset = presets[picked];
            }
            preset = (WeaponGripPreset)EditorGUILayout.ObjectField("Preset", preset, typeof(WeaponGripPreset), false);

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(preset == null))
                {
                    if (GUILayout.Button(new GUIContent("Apply", "Put this grip on the current character (same bone, offset and rotation).")))
                        ApplyPreset(preset);
                    if (GUILayout.Button(new GUIContent("Overwrite", "Save the current socket into the selected preset.")) &&
                        EditorUtility.DisplayDialog("Grip preset", $"Overwrite '{preset.name}' with the current socket?", "Overwrite", "Cancel"))
                    {
                        Undo.RecordObject(preset, "Overwrite grip preset");
                        preset.grip = WeaponSocketUtility.CaptureGrip(animator, socket);
                        if (weaponPrefab != null) preset.weapon = weaponPrefab;
                        EditorUtility.SetDirty(preset);
                        AssetDatabase.SaveAssets();
                        status = $"Preset '{preset.name}' updated.";
                    }
                }
                if (GUILayout.Button(new GUIContent("Save as new...", "Create a preset asset from the current socket.")))
                    SaveNewPreset(socket);
            }
        }

        private void ApplyPreset(WeaponGripPreset p)
        {
            Transform socket = WeaponSocketUtility.ApplyGrip(animator.gameObject, p.grip, useUndo: true);
            if (socket == null)
            {
                status = $"This character has no bone '{p.grip.BoneLabel}'. The preset was made for another rig.";
                return;
            }
            UseSocket(socket);
            if (p.weapon != null)
            {
                if (!weapons.Contains(p.weapon)) weapons.Add(p.weapon);
                weaponIndex = weapons.IndexOf(p.weapon);
                WeaponSocketUtility.AttachWeapon(socket, p.weapon, previewOnly: true);
            }
            status = $"Preset '{p.name}' applied to {animator.name} ({socket.parent.name} / {socket.name}).";
        }

        private void SaveNewPreset(Transform socket)
        {
            string suggested = weaponPrefab != null ? weaponPrefab.name + "_Grip" : socket.name + "_Grip";
            string path = EditorUtility.SaveFilePanelInProject("Save grip preset", suggested, "asset", "Where to save the grip preset?", "Assets/AbyssTools/WeaponSocketAdjuster");
            if (string.IsNullOrEmpty(path)) return;

            var asset = CreateInstance<WeaponGripPreset>();
            asset.grip = WeaponSocketUtility.CaptureGrip(animator, socket);
            asset.weapon = weaponPrefab;
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            preset = asset;
            status = $"Preset saved: {path}";
        }

        /// <summary>Lists the sockets the character already has, so they can be edited again instead of recreated.</summary>
        private void DrawExistingSockets()
        {
            List<Transform> sockets = WeaponSocketUtility.FindSockets(animator.transform);
            if (sockets.Count == 0)
            {
                EditorGUILayout.HelpBox("This character has no sockets yet. Create one below.", MessageType.None);
                return;
            }

            Transform current = Socket;
            string[] labels = sockets.Select(s => $"{s.parent.name} / {s.name}").ToArray();
            int index = sockets.IndexOf(current);

            EditorGUI.BeginChangeCheck();
            int picked = EditorGUILayout.Popup(new GUIContent("Existing sockets", "Sockets already in this character. Pick one to edit it."), index, labels);
            if (EditorGUI.EndChangeCheck() && picked >= 0) UseSocket(sockets[picked]);

            GameObject selected = Selection.activeGameObject;
            if (selected != null && selected.transform != current && sockets.Contains(selected.transform) &&
                GUILayout.Button("Use selected socket: " + selected.name))
                UseSocket(selected.transform);

            if (current == null)
                EditorGUILayout.HelpBox("The bone and name below don't match any socket. Pick one above, or create a new one.", MessageType.None);
        }

        // ---------- 4. Weapon ----------

        private void DrawWeapon()
        {
            Transform socket = Socket;
            if (socket == null) return;

            Header("4. Weapons (compare several in the same socket)");
            var so = new SerializedObject(this);
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(so.FindProperty(nameof(weapons)), new GUIContent("Weapon prefabs", "Add every weapon this socket should hold, then switch between them."), true);
            if (EditorGUI.EndChangeCheck()) so.ApplyModifiedProperties();

            DrawWeaponSwitcher(socket);

            previewOnly = EditorGUILayout.ToggleLeft(new GUIContent("Preview only (not saved)",
                "On: the weapon is only shown to adjust the socket. Off: the weapon becomes part of the character."), previewOnly);

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(weaponPrefab == null))
                {
                    if (GUILayout.Button(previewOnly ? "Show weapon" : "Attach weapon"))
                    {
                        WeaponSocketUtility.AttachWeapon(socket, weaponPrefab, previewOnly);
                        status = previewOnly ? "Preview weapon shown. Move the socket until the grip is in the hand." : "Weapon attached to the character.";
                    }
                }
                if (GUILayout.Button("Remove preview")) WeaponSocketUtility.RemovePreviews(socket);
            }

            // Pivot check: if the model's origin is far from its center, it will rotate around the wrong point.
            foreach (Transform child in socket)
            {
                if (!WeaponSocketUtility.TryGetBounds(child.gameObject, out Bounds bounds)) continue;
                float offset = Vector3.Distance(child.position, bounds.center);
                float size = bounds.size.magnitude;
                if (size > 0f && offset > size * 0.35f)
                {
                    EditorGUILayout.HelpBox($"'{child.name}': its pivot is {offset:0.00} m from its center. If the pivot is not in the grip, the weapon will rotate around the wrong point. Fix: put the model inside an empty object and move it until the grip is at (0, 0, 0).", MessageType.Warning);
                }
            }
        }

        /// <summary>
        /// One button per weapon, plus previous/next: shows that weapon as a preview in the socket.
        /// Useful to check that one grip works for a spear, a sword and an axe, or to see which needs its own preset.
        /// </summary>
        private void DrawWeaponSwitcher(Transform socket)
        {
            List<GameObject> valid = weapons.Where(w => w != null).ToList();
            if (valid.Count < 2) return;

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("◀", GUILayout.Width(28))) ShowWeapon(socket, (weaponIndex - 1 + weapons.Count) % weapons.Count);
                EditorGUILayout.LabelField($"{weaponIndex + 1} / {weapons.Count}: {(weaponPrefab != null ? weaponPrefab.name : "(empty)")}", EditorStyles.centeredGreyMiniLabel);
                if (GUILayout.Button("▶", GUILayout.Width(28))) ShowWeapon(socket, (weaponIndex + 1) % weapons.Count);
            }

            // A wrapping row of buttons, one per weapon.
            float width = 0f, maxWidth = position.width - 30f;
            EditorGUILayout.BeginHorizontal();
            for (int i = 0; i < weapons.Count; i++)
            {
                if (weapons[i] == null) continue;
                var content = new GUIContent(weapons[i].name);
                float w = EditorStyles.miniButton.CalcSize(content).x + 4f;
                if (width + w > maxWidth && width > 0f)
                {
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.BeginHorizontal();
                    width = 0f;
                }
                bool current = i == weaponIndex;
                if (GUILayout.Toggle(current, content, EditorStyles.miniButton) && !current) ShowWeapon(socket, i);
                width += w;
            }
            EditorGUILayout.EndHorizontal();
        }

        private void ShowWeapon(Transform socket, int index)
        {
            weaponIndex = index;
            if (weaponPrefab == null) return;
            WeaponSocketUtility.AttachWeapon(socket, weaponPrefab, previewOnly: true);
            status = $"Showing {weaponPrefab.name}.";
        }

        // ---------- 7. Copy to other characters ----------

        /// <summary>
        /// Copies the current socket (bone, offset, rotation) to other characters with the same rig:
        /// select them in the Hierarchy (scene instances) or in the Project (prefabs) and press the button.
        /// </summary>
        private void DrawCopy()
        {
            Transform socket = Socket;
            if (socket == null) return;

            Header("7. Copy this socket to other characters");
            GameObject[] targets = Selection.gameObjects
                .Where(g => g != animator.gameObject && !(g.transform.IsChildOf(animator.transform) && !EditorUtility.IsPersistent(g)))
                .Select(g => EditorUtility.IsPersistent(g) ? g : (PrefabUtility.GetOutermostPrefabInstanceRoot(g) ?? g.transform.root.gameObject))
                .Where(g => g != animator.gameObject && g.GetComponentInChildren<Animator>(true) != null) // only characters, not weapons
                .Distinct()
                .ToArray();

            GameObject[] permanent = WeaponSocketUtility.PermanentWeaponPrefabs(socket);
            if (permanent.Length > 0)
                copyPermanentWeapons = EditorGUILayout.ToggleLeft($"Also copy the weapons attached to it ({string.Join(", ", permanent.Select(p => p.name))})", copyPermanentWeapons);

            if (targets.Length == 0)
            {
                EditorGUILayout.HelpBox("Select the other characters: in the Hierarchy (instances, with Ctrl+Z) or in the Project (prefabs, saved to disk). They need the same rig, or at least a bone with the same name.", MessageType.None);
                return;
            }

            int prefabs = targets.Count(EditorUtility.IsPersistent);
            EditorGUILayout.LabelField("Targets", $"{targets.Length - prefabs} in the scene, {prefabs} prefab(s)");
            if (GUILayout.Button($"Copy '{socket.name}' to {targets.Length} character(s)"))
            {
                if (prefabs > 0 && !EditorUtility.DisplayDialog("Copy socket",
                        $"{prefabs} prefab asset(s) will be changed on disk (no Ctrl+Z). Continue?", "Copy", "Cancel"))
                    return;

                Undo.SetCurrentGroupName("Copy weapon socket");
                int group = Undo.GetCurrentGroup();
                GripData grip = WeaponSocketUtility.CaptureGrip(animator, socket);
                List<string> report = WeaponSocketUtility.CopyGripTo(targets, grip, copyPermanentWeapons ? permanent : null);
                Undo.CollapseUndoOperations(group);
                status = string.Join("\n", report);
            }
        }

        // ---------- 5. Animation ----------

        private void DrawAnimation()
        {
            if (Socket == null) return;

            Header("5. Animation pose");
            AnimationClip[] clips = animator.runtimeAnimatorController != null
                ? animator.runtimeAnimatorController.animationClips.Distinct().ToArray()
                : new AnimationClip[0];

            if (clips.Length > 0)
            {
                int index = System.Array.IndexOf(clips, clip);
                int picked = EditorGUILayout.Popup("From controller", index, clips.Select(c => c.name).ToArray());
                if (picked != index) SetClip(clips[picked]);
            }

            EditorGUI.BeginChangeCheck();
            var other = (AnimationClip)EditorGUILayout.ObjectField("Clip", clip, typeof(AnimationClip), false);
            if (EditorGUI.EndChangeCheck()) SetClip(other);

            if (clip == null)
            {
                EditorGUILayout.HelpBox("Pick a clip to pose the character (idle, attack...). Check the grip in several frames, especially the attack.", MessageType.None);
                return;
            }

            float frameRate = clip.frameRate > 0f ? clip.frameRate : 30f;
            EditorGUI.BeginChangeCheck();
            time = EditorGUILayout.Slider($"Time (frame {Mathf.RoundToInt(time * frameRate)})", time, 0f, clip.length);
            if (EditorGUI.EndChangeCheck())
            {
                playing = false;
                AnimationPreview.Sample(animator.gameObject, clip, time);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(playing ? "Pause" : "Play"))
                {
                    playing = !playing;
                    lastTick = EditorApplication.timeSinceStartup;
                }
                if (GUILayout.Button("< Frame")) Step(-1f / frameRate);
                if (GUILayout.Button("Frame >")) Step(1f / frameRate);
                if (GUILayout.Button("Rest pose"))
                {
                    playing = false;
                    AnimationPreview.Stop();
                }
            }
            speed = EditorGUILayout.Slider("Speed", speed, 0.05f, 2f);
        }

        private void SetClip(AnimationClip newClip)
        {
            clip = newClip;
            time = 0f;
            playing = false;
            if (clip != null) AnimationPreview.Sample(animator.gameObject, clip, time);
            else AnimationPreview.Stop();
        }

        private void Step(float delta)
        {
            playing = false;
            time = Mathf.Repeat(time + delta, Mathf.Max(0.0001f, clip.length));
            AnimationPreview.Sample(animator.gameObject, clip, time);
        }

        private void Tick()
        {
            if (!playing || animator == null || clip == null) return;
            double now = EditorApplication.timeSinceStartup;
            time = Mathf.Repeat(time + (float)(now - lastTick) * speed, Mathf.Max(0.0001f, clip.length));
            lastTick = now;
            AnimationPreview.Sample(animator.gameObject, clip, time);
            Repaint();
        }

        // ---------- 6. Save ----------

        private void DrawSave()
        {
            Transform socket = Socket;
            if (socket == null) return;

            Header("6. Save");
            bool isInstance = PrefabUtility.GetOutermostPrefabInstanceRoot(socket.gameObject) != null;
            using (new EditorGUI.DisabledScope(!isInstance))
            {
                if (GUILayout.Button("Save socket to prefab"))
                {
                    playing = false;
                    AnimationPreview.Stop();
                    // Preview weapons must not end up in the prefab: remove, save, show again.
                    bool hadPreview = socket.Cast<Transform>().Any(t => WeaponSocketUtility.IsPreview(t.gameObject));
                    WeaponSocketUtility.RemovePreviews(socket);
                    status = WeaponSocketUtility.ApplyToPrefab(socket);
                    if (hadPreview && weaponPrefab != null) WeaponSocketUtility.AttachWeapon(socket, weaponPrefab, true);
                }
            }
            if (!isInstance)
                EditorGUILayout.HelpBox("The character is not a prefab instance: the socket is saved only in this scene (save the scene).", MessageType.None);
        }

        // ---------- Scene view ----------

        private void OnSceneGUI(SceneView view)
        {
            if (animator == null) return;
            Transform socket = Socket;
            if (socket == null) return;

            // Socket axes: red = X, green = Y, blue = Z (the weapon's forward).
            float size = HandleUtility.GetHandleSize(socket.position) * 0.4f;
            Handles.color = Color.red; Handles.DrawLine(socket.position, socket.position + socket.right * size);
            Handles.color = Color.green; Handles.DrawLine(socket.position, socket.position + socket.up * size);
            Handles.color = Color.blue; Handles.DrawLine(socket.position, socket.position + socket.forward * size);
            Handles.Label(socket.position + Vector3.up * size * 0.3f, socket.name);

            switch (handleMode)
            {
                case HandleMode.Move:
                    EditorGUI.BeginChangeCheck();
                    Vector3 newPosition = Handles.PositionHandle(socket.position, socket.rotation);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(socket, "Move weapon socket");
                        socket.position = newPosition;
                        Repaint();
                    }
                    break;

                case HandleMode.Rotate:
                    EditorGUI.BeginChangeCheck();
                    Quaternion newRotation = Handles.RotationHandle(socket.rotation, socket.position);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(socket, "Rotate weapon socket");
                        socket.rotation = newRotation;
                        Repaint();
                    }
                    break;
            }
        }

        private static void Header(string text)
        {
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField(text, EditorStyles.boldLabel);
        }
    }
}
