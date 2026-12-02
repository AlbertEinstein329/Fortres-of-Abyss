using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AbyssTools.ColliderFitter
{
    /// <summary>Creates, replaces and removes the generated colliders. No UI here.</summary>
    public static class ColliderApplier
    {
        /// <summary>Generated colliders live in a child with this name, so they can be found and regenerated.</summary>
        public const string ContainerName = "_GeneratedColliders";

        /// <summary>The meshes that will get colliders: every MeshFilter under the roots, except tiny ones and skinned meshes.</summary>
        public static List<MeshFilter> FindTargets(IEnumerable<GameObject> roots, FitSettings settings)
        {
            var result = new List<MeshFilter>();
            foreach (GameObject root in roots)
            {
                foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) continue;
                    if (mf.GetComponent<SkinnedMeshRenderer>() != null) continue;
                    if (mf.transform.parent != null && mf.transform.parent.name == ContainerName) continue;

                    Vector3 worldSize = Vector3.Scale(mf.sharedMesh.bounds.size, Abs(mf.transform.lossyScale));
                    if (Mathf.Max(worldSize.x, worldSize.y, worldSize.z) < settings.skipSmallerThan) continue;

                    if (!result.Contains(mf)) result.Add(mf);
                }
            }
            return result;
        }

        /// <summary>Replaces the colliders of one mesh. Returns how many colliders were created.</summary>
        public static int Apply(MeshFilter mf, FitResult fit, bool removeMeshColliders, bool useUndo)
        {
            GameObject owner = mf.gameObject;

            // The physics material and trigger setting of the old MeshCollider are kept.
            MeshCollider old = owner.GetComponent<MeshCollider>();
            PhysicsMaterial material = old != null ? old.sharedMaterial : null;
            bool isTrigger = old != null && old.isTrigger;

            RemoveGenerated(owner.transform, useUndo);

            if (removeMeshColliders)
            {
                foreach (MeshCollider mc in owner.GetComponents<MeshCollider>())
                {
                    if (useUndo) Undo.DestroyObjectImmediate(mc);
                    else Object.DestroyImmediate(mc, true);
                }
            }

            if (fit.Shapes.Count == 0) return 0;

            var container = new GameObject(ContainerName);
            if (useUndo) Undo.RegisterCreatedObjectUndo(container, "Generate colliders");
            container.transform.SetParent(owner.transform, false);
            container.layer = owner.layer;
            container.tag = owner.tag;
            GameObjectUtility.SetStaticEditorFlags(container, GameObjectUtility.GetStaticEditorFlags(owner));

            foreach (FitShape s in fit.Shapes)
            {
                Collider created;
                switch (s.Kind)
                {
                    case ShapeKind.Capsule:
                        var capsule = container.AddComponent<CapsuleCollider>();
                        capsule.center = s.Center;
                        capsule.radius = s.Radius;
                        capsule.height = s.Height;
                        capsule.direction = s.Direction;
                        created = capsule;
                        break;
                    case ShapeKind.Sphere:
                        var sphere = container.AddComponent<SphereCollider>();
                        sphere.center = s.Center;
                        sphere.radius = s.Radius;
                        created = sphere;
                        break;
                    default:
                        var box = container.AddComponent<BoxCollider>();
                        box.center = s.Center;
                        box.size = s.Size;
                        created = box;
                        break;
                }
                created.sharedMaterial = material;
                created.isTrigger = isTrigger;
            }
            return fit.Shapes.Count;
        }

        /// <summary>Deletes the generated colliders under this object (only the ones this tool made).</summary>
        public static int RemoveGenerated(Transform root, bool useUndo)
        {
            var containers = root.GetComponentsInChildren<Transform>(true).Where(t => t.name == ContainerName).ToList();
            foreach (Transform t in containers)
            {
                if (t == null) continue;
                if (useUndo) Undo.DestroyObjectImmediate(t.gameObject);
                else Object.DestroyImmediate(t.gameObject, true);
            }
            return containers.Count;
        }

        /// <summary>
        /// Processes a prefab asset from the Project window, so every copy of it in every scene gets the colliders.
        /// Model files (.fbx) can't be edited this way; make a prefab from them first.
        /// </summary>
        public static string ProcessPrefabAsset(string path, FitSettings settings, bool removeMeshColliders, bool removeOnly)
        {
            if (!path.EndsWith(".prefab")) return $"{path}: not a .prefab (models must be turned into a prefab first). Skipped.";

            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                int meshes = 0, colliders = 0;
                if (removeOnly)
                {
                    colliders = RemoveGenerated(contents.transform, useUndo: false);
                }
                else
                {
                    foreach (MeshFilter mf in FindTargets(new[] { contents }, settings))
                    {
                        FitResult fit = ColliderFitCore.Fit(mf.sharedMesh, settings, mf.transform.lossyScale);
                        colliders += Apply(mf, fit, removeMeshColliders, useUndo: false);
                        meshes++;
                    }
                }
                PrefabUtility.SaveAsPrefabAsset(contents, path);
                return removeOnly
                    ? $"{System.IO.Path.GetFileName(path)}: removed {colliders} generated group(s)."
                    : $"{System.IO.Path.GetFileName(path)}: {meshes} mesh(es) → {colliders} collider(s).";
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
    }
}
