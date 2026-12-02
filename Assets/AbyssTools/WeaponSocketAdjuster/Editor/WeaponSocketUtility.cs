using System.Collections.Generic;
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
