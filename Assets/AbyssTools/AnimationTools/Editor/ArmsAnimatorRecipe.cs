using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AbyssTools.AnimationTools
{
    /// <summary>What the generator does with the clips of one folder.</summary>
    public enum FolderRole
    {
        Ignore,      // not used
        Idle,        // the weapon's resting state (default state)
        Locomotion,  // walk/run, blended into Idle by a float
        OneShot,     // a trigger plays the clip(s) once and returns to Idle
        Hold,        // a bool: enter clip, loop while true, exit clip when false (block, air)
        Charge,      // bow draw: a bool starts it, a float drives the draw, a trigger releases it
        Equip        // played when switching to this weapon
    }

    [Serializable]
    public sealed class FolderRule
    {
        public string folderPath;
        public string displayName;
        public FolderRole role;
        [Tooltip("Trigger (OneShot), bool (Hold, Charge) or float (Locomotion) that drives this folder.")]
        public string parameter;
        [Tooltip("Scale the clip speed with the AttackSpeed float the code already sets.")]
        public bool useAttackSpeed;
    }

    [Serializable]
    public sealed class WeaponEntry
    {
        public DefaultAsset folder;
        [Tooltip("Value of the WeaponType int for this weapon (Sword = 1, Axe = 2, Bow = 4...).")]
        public int weaponType = 1;
        public bool expanded = true;
        public List<FolderRule> rules = new List<FolderRule>();

        public string FolderPath => folder != null ? AssetDatabase.GetAssetPath(folder) : null;
        public string Name => folder != null ? folder.name : "(no folder)";
    }

    /// <summary>Names the generated controller shares with the game code. Change them here if the code changes.</summary>
    public static class ArmsParams
    {
        public const string WeaponType = "WeaponType";
        public const string AttackSpeed = "AttackSpeed";
        public const string MoveSpeed = "MoveSpeed";
        public const string DrawRatio = "DrawRatio";
        public const string Release = "Release";
    }

    /// <summary>Reads a weapon folder and guesses what each subfolder is for, from its name.</summary>
    public static class ArmsRecipeScanner
    {
        public static void Scan(WeaponEntry weapon)
        {
            string root = weapon.FolderPath;
            if (string.IsNullOrEmpty(root) || !AssetDatabase.IsValidFolder(root)) { weapon.rules.Clear(); return; }

            var previous = weapon.rules.ToDictionary(r => r.folderPath, r => r);
            var rules = new List<FolderRule>();

            foreach (string group in new[] { "Actions", "Skills" })
            {
                string groupPath = root + "/" + group;
                if (!AssetDatabase.IsValidFolder(groupPath)) continue;
                foreach (string sub in AssetDatabase.GetSubFolders(groupPath).OrderBy(s => s))
                {
                    // Keep what the user already chose for this folder.
                    if (previous.TryGetValue(sub, out FolderRule kept)) { rules.Add(kept); continue; }
                    rules.Add(Guess(sub, group == "Skills"));
                }
            }
            weapon.rules = rules;
        }

        private static FolderRule Guess(string path, bool isSkill)
        {
            string name = System.IO.Path.GetFileName(path);
            var rule = new FolderRule { folderPath = path, displayName = name, role = FolderRole.OneShot, parameter = name };

            if (isSkill)
            {
                string id = new string(name.TakeWhile(char.IsDigit).ToArray());
                // Skill 17 keeps the trigger the game already uses.
                rule.parameter = id == "17" ? "SpinAttack" : "Skill" + id;
                rule.useAttackSpeed = true;
                return rule;
            }

            switch (name)
            {
                case "Idle": rule.role = FolderRole.Idle; rule.parameter = ""; break;
                case "Locomotion": rule.role = FolderRole.Locomotion; rule.parameter = ArmsParams.MoveSpeed; break;
                case "Equip": rule.role = FolderRole.Equip; rule.parameter = ""; break;
                case "Draw": rule.role = FolderRole.Charge; rule.parameter = "Drawing"; break;
                case "AimHold":
                case "Release": rule.role = FolderRole.Ignore; rule.parameter = ""; rule.displayName = name + " (used by Draw)"; break;
                case "Block": rule.role = FolderRole.Hold; rule.parameter = "Blocking"; break;
                case "Air": rule.role = FolderRole.Hold; rule.parameter = "Airborne"; break;
                case "LightAttack": rule.parameter = "Attack"; rule.useAttackSpeed = true; break;
                case "HeavyAttack": rule.parameter = "HeavyAttack"; rule.useAttackSpeed = true; break;
                case "HitReaction": rule.parameter = "Hit"; break;
                case "Dash": rule.parameter = "Dash"; break;
                case "Jump": rule.parameter = "Jump"; break;
            }
            return rule;
        }

        public static List<AnimationClip> ClipsIn(string folder)
        {
            if (string.IsNullOrEmpty(folder) || !AssetDatabase.IsValidFolder(folder)) return new List<AnimationClip>();
            return AssetDatabase.FindAssets("t:AnimationClip", new[] { folder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => System.IO.Path.GetDirectoryName(p).Replace('\\', '/') == folder) // only this folder, not subfolders
                .SelectMany(p => AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>())
                .Where(c => !c.name.StartsWith("__preview"))
                .OrderBy(c => c.name)
                .ToList();
        }
    }
}
