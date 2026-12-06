using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AbyssTools.WeaponSocketAdjuster
{
    /// <summary>Creating sockets, attaching weapons and saving them to the prefab. No UI here.</summary>
    public static class WeaponSocketUtility
    {
        public const string PreviewSuffix = " [Preview]";

        public static Transform FindSocket(Transform bone, string socketName)
        {
            return bone != null ? bone.Find(socketName) : null;
        }

        /// <summary>
        /// Every socket already in the character: objects whose name contains "socket" (any case).
        /// Preview weapons and their children are skipped.
        /// </summary>
        public static List<Transform> FindSockets(Transform characterRoot)
        {
            var sockets = new List<Transform>();
            if (characterRoot == null) return sockets;
            foreach (Transform t in characterRoot.GetComponentsInChildren<Transform>(true))
            {
                if (t == characterRoot || t.parent == null) continue;
                if (!t.name.ToLowerInvariant().Contains("socket")) continue;
                if (IsInsidePreview(t)) continue;
                sockets.Add(t);
            }
            return sockets;
        }

        // ---------- Grip data (presets and copying) ----------

        /// <summary>Reads where a socket is, relative to its bone, so it can be saved or copied.</summary>
        public static GripData CaptureGrip(Animator animator, Transform socket)
        {
            Transform bone = socket.parent;
            int human = -1;
            if (animator != null && animator.isHuman)
            {
                foreach (HumanBodyBones b in System.Enum.GetValues(typeof(HumanBodyBones)))
                {
                    if (b == HumanBodyBones.LastBone) continue;
                    if (animator.GetBoneTransform(b) == bone) { human = (int)b; break; }
                }
            }
            return new GripData
            {
                humanBone = human,
                boneName = bone != null ? bone.name : "",
                socketName = socket.name,
                offsetMeters = GetOffsetMeters(socket),
                localEuler = socket.localEulerAngles
            };
        }

        /// <summary>The bone of 'grip' inside a character: humanoid bone first, then by name.</summary>
        public static Transform FindBone(GameObject character, GripData grip)
        {
            if (grip.humanBone >= 0)
            {
                Animator animator = character.GetComponentInChildren<Animator>(true);
                if (animator != null && animator.isHuman)
                {
                    Transform t = animator.GetBoneTransform((HumanBodyBones)grip.humanBone);
                    if (t != null) return t;
                }
            }
            if (string.IsNullOrEmpty(grip.boneName)) return null;
            return character.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == grip.boneName);
        }

        /// <summary>
        /// Puts the socket described by 'grip' on a character: reuses the socket if it exists, creates it if not,
        /// then sets its offset and rotation. Returns null if the bone was not found.
        /// </summary>
        public static Transform ApplyGrip(GameObject character, GripData grip, bool useUndo)
        {
            Transform bone = FindBone(character, grip);
            if (bone == null) return null;

            Transform socket = FindSocket(bone, grip.socketName);
            if (socket == null)
            {
                var go = new GameObject(grip.socketName);
                if (useUndo) Undo.RegisterCreatedObjectUndo(go, "Apply weapon grip");
                socket = go.transform;
                socket.SetParent(bone, false);
            }
            else if (useUndo)
            {
                Undo.RecordObject(socket, "Apply weapon grip");
            }

            Vector3 parentScale = bone.lossyScale;
            socket.localScale = new Vector3(SafeInverse(parentScale.x), SafeInverse(parentScale.y), SafeInverse(parentScale.z));
            socket.localEulerAngles = grip.localEuler;
            SetOffsetMeters(socket, grip.offsetMeters);
            return socket;
        }

        /// <summary>
        /// Copies a grip to other characters: scene instances (with Ctrl+Z) or prefab assets from the Project
        /// (saved to disk). Permanent weapons inside the source socket can be copied too. Returns one line per target.
        /// </summary>
        public static List<string> CopyGripTo(IEnumerable<GameObject> targets, GripData grip, GameObject[] weaponsToCopy)
        {
            var report = new List<string>();
            foreach (GameObject target in targets)
            {
                if (target == null) continue;

                if (EditorUtility.IsPersistent(target))
                {
                    string path = AssetDatabase.GetAssetPath(target);
                    if (!path.EndsWith(".prefab")) { report.Add($"{target.name}: not a .prefab, skipped."); continue; }

                    GameObject contents = PrefabUtility.LoadPrefabContents(path);
                    try
                    {
                        Transform socket = ApplyGrip(contents, grip, useUndo: false);
                        if (socket == null) { report.Add($"{target.name}: bone '{grip.BoneLabel}' not found, skipped."); continue; }
                        CopyWeapons(socket, weaponsToCopy, useUndo: false);
                        PrefabUtility.SaveAsPrefabAsset(contents, path);
                        report.Add($"{target.name} (prefab): socket on {socket.parent.name}.");
                    }
                    finally { PrefabUtility.UnloadPrefabContents(contents); }
                }
                else
                {
                    Transform socket = ApplyGrip(target, grip, useUndo: true);
                    if (socket == null) { report.Add($"{target.name}: bone '{grip.BoneLabel}' not found, skipped."); continue; }
                    CopyWeapons(socket, weaponsToCopy, useUndo: true);
                    report.Add($"{target.name} (scene): socket on {socket.parent.name}.");
                }
            }
            return report;
        }

        /// <summary>The prefabs of the permanent (non-preview) weapons inside a socket.</summary>
        public static GameObject[] PermanentWeaponPrefabs(Transform socket)
        {
            var list = new List<GameObject>();
            foreach (Transform child in socket)
            {
                if (IsPreview(child.gameObject)) continue;
                GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(child.gameObject);
                if (source != null) list.Add(source);
            }
            return list.ToArray();
        }

        private static void CopyWeapons(Transform socket, GameObject[] weapons, bool useUndo)
        {
            if (weapons == null) return;
            foreach (GameObject prefab in weapons)
            {
                if (prefab == null) continue;
                // Don't add the same weapon twice when copying again.
                bool already = socket.Cast<Transform>().Any(c => PrefabUtility.GetCorrespondingObjectFromSource(c.gameObject) == prefab);
                if (already) continue;
                var weapon = (GameObject)PrefabUtility.InstantiatePrefab(prefab, socket);
                if (useUndo) Undo.RegisterCreatedObjectUndo(weapon, "Copy weapon");
                weapon.transform.localPosition = Vector3.zero;
                weapon.transform.localRotation = Quaternion.identity;
                weapon.transform.localScale = Vector3.one;
            }
        }

        // ---------- Rotation shortcuts ----------

        /// <summary>Turns the socket around one of its own axes (0 = X, 1 = Y, 2 = Z).</summary>
        public static void RotateLocal(Transform socket, int axis, float degrees)
        {
            Undo.RecordObject(socket, "Rotate weapon socket");
            Vector3 a = axis == 0 ? Vector3.right : axis == 1 ? Vector3.up : Vector3.forward;
            socket.localRotation = socket.localRotation * Quaternion.AngleAxis(degrees, a);
        }

        /// <summary>Rounds the local rotation to the nearest step (e.g. 15°), to clean up hand-made angles.</summary>
        public static void SnapRotation(Transform socket, float step)
        {
            Undo.RecordObject(socket, "Snap weapon socket rotation");
            Vector3 e = socket.localEulerAngles;
            socket.localEulerAngles = new Vector3(Mathf.Round(e.x / step) * step, Mathf.Round(e.y / step) * step, Mathf.Round(e.z / step) * step);
        }

        private static bool IsInsidePreview(Transform t)
        {
            for (Transform p = t; p != null; p = p.parent)
                if (IsPreview(p.gameObject)) return true;
            return false;
        }

        /// <summary>
        /// Creates an empty child of the bone. Its scale cancels the bone's scale, so a weapon
        /// inside it keeps its real size even if the rig was exported with a strange scale.
        /// </summary>
        public static Transform CreateSocket(Transform bone, string socketName)
        {
            var go = new GameObject(socketName);
            Undo.RegisterCreatedObjectUndo(go, "Create weapon socket");
            Transform socket = go.transform;
            socket.SetParent(bone, false);
            socket.localPosition = Vector3.zero;
            socket.localRotation = Quaternion.identity;
            FixScale(socket);
            return socket;
        }

        public static bool HasScaleProblem(Transform socket)
        {
            Vector3 s = socket.lossyScale;
            return Mathf.Abs(s.x - 1f) > 0.01f || Mathf.Abs(s.y - 1f) > 0.01f || Mathf.Abs(s.z - 1f) > 0.01f;
        }

        /// <summary>Sets the socket's local scale so its world scale is (1, 1, 1).</summary>
        public static void FixScale(Transform socket)
        {
            Undo.RecordObject(socket, "Fix socket scale");
            Vector3 parent = socket.parent != null ? socket.parent.lossyScale : Vector3.one;
            socket.localScale = new Vector3(SafeInverse(parent.x), SafeInverse(parent.y), SafeInverse(parent.z));
        }

        /// <summary>
        /// Puts a weapon prefab inside the socket at (0, 0, 0).
        /// Preview: not saved in the scene or the prefab, it is only there to look at.
        /// </summary>
        public static GameObject AttachWeapon(Transform socket, GameObject weaponPrefab, bool previewOnly)
        {
            RemovePreviews(socket);

            GameObject weapon;
            if (previewOnly)
            {
                weapon = Object.Instantiate(weaponPrefab, socket, false);
                weapon.name = weaponPrefab.name + PreviewSuffix;
                SetHideFlagsRecursive(weapon, HideFlags.DontSave);
            }
            else
            {
                weapon = (GameObject)PrefabUtility.InstantiatePrefab(weaponPrefab, socket);
                Undo.RegisterCreatedObjectUndo(weapon, "Attach weapon");
            }

            weapon.transform.localPosition = Vector3.zero;
            weapon.transform.localRotation = Quaternion.identity;
            weapon.transform.localScale = Vector3.one;
            return weapon;
        }

        /// <summary>Deletes preview weapons under the socket (they are never saved anyway).</summary>
        public static void RemovePreviews(Transform socket)
        {
            if (socket == null) return;
            var toDelete = new List<GameObject>();
            foreach (Transform child in socket)
                if (IsPreview(child.gameObject)) toDelete.Add(child.gameObject);
            foreach (GameObject go in toDelete) Object.DestroyImmediate(go);
        }

        public static bool IsPreview(GameObject go) => go.name.EndsWith(PreviewSuffix) && (go.hideFlags & HideFlags.DontSave) != 0;

        /// <summary>
        /// Saves the socket (and any non-preview weapon inside it) into the character's prefab asset.
        /// Returns a message for the user.
        /// </summary>
        public static string ApplyToPrefab(Transform socket)
        {
            GameObject instanceRoot = PrefabUtility.GetOutermostPrefabInstanceRoot(socket.gameObject);
            if (instanceRoot == null)
                return "The character is not a prefab instance. The socket stays only in this scene.";

            string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(instanceRoot);

            if (PrefabUtility.IsAddedGameObjectOverride(socket.gameObject))
            {
                // A new socket: its children (a permanent weapon) go with it.
                PrefabUtility.ApplyAddedGameObject(socket.gameObject, path, InteractionMode.UserAction);
            }
            else
            {
                PrefabUtility.ApplyObjectOverride(socket, path, InteractionMode.UserAction);
                foreach (Transform child in socket)
                {
                    if (PrefabUtility.IsAddedGameObjectOverride(child.gameObject))
                        PrefabUtility.ApplyAddedGameObject(child.gameObject, path, InteractionMode.UserAction);
                }
            }
            return "Saved to " + path;
        }

        /// <summary>Socket offset from its bone in world meters, along the bone's axes (ignores the bone's scale).</summary>
        public static Vector3 GetOffsetMeters(Transform socket)
        {
            Transform bone = socket.parent;
            if (bone == null) return socket.position;
            return Quaternion.Inverse(bone.rotation) * (socket.position - bone.position);
        }

        public static void SetOffsetMeters(Transform socket, Vector3 offset)
        {
            Transform bone = socket.parent;
            socket.position = bone != null ? bone.position + bone.rotation * offset : offset;
        }

        /// <summary>Local position and rotation as text, to paste into a note or a script.</summary>
        public static string Describe(Transform socket)
        {
            Vector3 p = socket.localPosition;
            Vector3 r = socket.localEulerAngles;
            Vector3 m = GetOffsetMeters(socket);
            return $"{socket.name}: localPosition ({p.x:0.#####}f, {p.y:0.#####}f, {p.z:0.#####}f), localEulerAngles ({r.x:0.##}f, {r.y:0.##}f, {r.z:0.##}f) | offset {m.x:0.###} / {m.y:0.###} / {m.z:0.###} m";
        }

        /// <summary>The visual center of a weapon, to see if its pivot is in the grip or somewhere else.</summary>
        public static bool TryGetBounds(GameObject weapon, out Bounds bounds)
        {
            bounds = default;
            Renderer[] renderers = weapon.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return false;
            bounds = renderers[0].bounds;
            foreach (Renderer r in renderers) bounds.Encapsulate(r.bounds);
            return true;
        }

        private static void SetHideFlagsRecursive(GameObject go, HideFlags flags)
        {
            go.hideFlags = flags;
            foreach (Transform child in go.transform) SetHideFlagsRecursive(child.gameObject, flags);
        }

        private static float SafeInverse(float v) => Mathf.Abs(v) < 0.0001f ? 1f : 1f / v;
    }
}
