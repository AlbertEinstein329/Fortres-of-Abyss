using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AbyssTools.AnimationTools
{
    /// <summary>
    /// Reads and writes Animation Events. A .anim keeps its events inside the clip; a clip inside an FBX
    /// keeps them in the model's import settings (they would be lost on reimport if written to the clip).
    /// </summary>
    public static class ClipEventIO
    {
        public static bool IsInsideModel(AnimationClip clip) => AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip)) is ModelImporter;

        public static List<AnimationEvent> Load(AnimationClip clip)
        {
            if (clip == null) return new List<AnimationEvent>();
            if (TryGetModelClip(clip, out ModelImporter _, out ModelImporterClipAnimation[] _, out int index, out ModelImporterClipAnimation[] all))
            {
                float length = clip.length;
                // In import settings, event time is normalized (0..1); here everything is in seconds.
                return all[index].events.Select(e => new AnimationEvent
                {
                    time = e.time * length,
                    functionName = e.functionName,
                    stringParameter = e.stringParameter,
                    floatParameter = e.floatParameter,
                    intParameter = e.intParameter,
                    objectReferenceParameter = e.objectReferenceParameter
                }).ToList();
            }
            return AnimationUtility.GetAnimationEvents(clip).ToList();
        }

        public static void Save(AnimationClip clip, List<AnimationEvent> events)
        {
            var sorted = events.OrderBy(e => e.time).ToArray();
            if (TryGetModelClip(clip, out ModelImporter importer, out ModelImporterClipAnimation[] _, out int index, out ModelImporterClipAnimation[] all))
            {
                float length = Mathf.Max(clip.length, 0.0001f);
                all[index].events = sorted.Select(e => new AnimationEvent
                {
                    time = Mathf.Clamp01(e.time / length),
                    functionName = e.functionName,
                    stringParameter = e.stringParameter,
                    floatParameter = e.floatParameter,
                    intParameter = e.intParameter,
                    objectReferenceParameter = e.objectReferenceParameter
                }).ToArray();
                importer.clipAnimations = all;
                importer.SaveAndReimport();
                return;
            }

            Undo.RecordObject(clip, "Edit animation events");
            AnimationUtility.SetAnimationEvents(clip, sorted);
            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssets();
        }

        private static bool TryGetModelClip(AnimationClip clip, out ModelImporter importer, out ModelImporterClipAnimation[] defaults, out int index, out ModelImporterClipAnimation[] all)
        {
            importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip)) as ModelImporter;
            defaults = null;
            index = -1;
            all = null;
            if (importer == null) return false;

            // If the clips were never customized, start from the default list.
            all = importer.clipAnimations;
            if (all == null || all.Length == 0) all = importer.defaultClipAnimations;
            string name = clip.name;
            index = System.Array.FindIndex(all, c => c.name == name);
            if (index < 0 && all.Length == 1) index = 0;
            return index >= 0;
        }
    }
}
