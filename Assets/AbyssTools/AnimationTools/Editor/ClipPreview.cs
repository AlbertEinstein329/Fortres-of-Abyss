using UnityEditor;
using UnityEngine;

namespace AbyssTools.AnimationTools
{
    /// <summary>
    /// Poses a character with a clip at a given time, in Edit Mode. When it stops, Unity puts the
    /// animated bones back where they were.
    /// </summary>
    internal static class ClipPreview
    {
        public static void Sample(GameObject animatorRoot, AnimationClip clip, float time)
        {
            if (animatorRoot == null || clip == null) return;
            if (!AnimationMode.InAnimationMode()) AnimationMode.StartAnimationMode();
            AnimationMode.BeginSampling();
            AnimationMode.SampleAnimationClip(animatorRoot, clip, Mathf.Clamp(time, 0f, clip.length));
            AnimationMode.EndSampling();
            SceneView.RepaintAll();
        }

        public static void Stop()
        {
            if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
            SceneView.RepaintAll();
        }
    }
}
