using System;
using UnityEngine;

namespace AbyssTools.WeaponSocketAdjuster
{
    /// <summary>
    /// Where a socket sits on a character: which bone, its name, its offset in meters and its rotation.
    /// It is stored relative to the bone, so it can be applied to any character with the same rig.
    /// </summary>
    [Serializable]
    public struct GripData
    {
        [Tooltip("Humanoid bone (HumanBodyBones as int), or -1 if the bone is found by name.")]
        public int humanBone;
        [Tooltip("Bone name, used when the rig is not humanoid or the bone is not a humanoid one (e.g. DEF-weapon-hand).")]
        public string boneName;
        public string socketName;
        [Tooltip("Offset from the bone in meters, along the bone's axes.")]
        public Vector3 offsetMeters;
        public Vector3 localEuler;

        public string BoneLabel => humanBone >= 0 ? ((HumanBodyBones)humanBone).ToString() : boneName;
    }

    /// <summary>
    /// A saved grip for a kind of weapon ("Spear grip", "Bow grip"...). Apply it to any character
    /// with one click instead of adjusting the socket from scratch.
    /// </summary>
    [CreateAssetMenu(menuName = "Abyss Tools/Weapon Grip Preset", fileName = "GripPreset")]
    public sealed class WeaponGripPreset : ScriptableObject
    {
        public GripData grip = new GripData { humanBone = (int)HumanBodyBones.RightHand, socketName = "WeaponSocket_R" };
        [Tooltip("Optional: the weapon this grip was made for. It is shown as a preview when the preset is applied.")]
        public GameObject weapon;
        [TextArea] public string notes;
    }
}
