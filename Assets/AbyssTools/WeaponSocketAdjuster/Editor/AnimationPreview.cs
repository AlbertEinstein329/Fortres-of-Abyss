using UnityEditor;
using UnityEngine;

namespace AbyssTools.WeaponSocketAdjuster
{
    /// <summary>
    /// Poses a character with a clip at a given time, in Edit Mode, using AnimationMode.
    /// When the preview stops, Unity puts the animated bones back where they were,
    /// but objects the clip doesn't animate (like the socket) keep your changes.
    /// </summary>
    public static class AnimationPreview
    {
        public static bool IsActive => AnimationMode.InAnimationMode();

        public static void Sample(GameObject animatorRoot, AnimationClip clip, float time)
        {
            if (animatorRoot == null || clip == null) return;
            if (!AnimationMode.InAnimationMode()) AnimationMode.StartAnimationMode();

            AnimationMode.BeginSampling();
            AnimationMode.SampleAnimationClip(animatorRoot, clip, Mathf.Clamp(time, 0f, clip.length));
            AnimationMode.EndSampling();
            SceneView.RepaintAll();
        }

        /// <summary>Back to the rest pose.</summary>
        public static void Stop()
        {
            if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
            SceneView.RepaintAll();
        }
    }
}
