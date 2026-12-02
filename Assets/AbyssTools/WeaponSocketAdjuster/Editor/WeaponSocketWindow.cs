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

        // Weapon
        [SerializeField] private GameObject weaponPrefab;
        [SerializeField] private bool previewOnly = true;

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
            if (animator == null && Selection.activeGameObject != null)
                animator = Selection.activeGameObject.GetComponentInParent<Animator>();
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
                DrawWeapon();
                DrawAnimation();
                DrawSave();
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
            socketName = EditorGUILayout.TextField("Socket name", socketName);

            Transform bone = Bone;
            if (bone == null) return;

            Transform socket = Socket;
            if (socket == null)
            {
                if (GUILayout.Button("Create socket in " + bone.name))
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

        // ---------- 4. Weapon ----------

        private void DrawWeapon()
        {
            Transform socket = Socket;
            if (socket == null) return;

            Header("4. Weapon");
            weaponPrefab = (GameObject)EditorGUILayout.ObjectField("Weapon prefab", weaponPrefab, typeof(GameObject), false);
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
