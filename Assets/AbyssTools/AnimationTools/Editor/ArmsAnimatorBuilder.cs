using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace AbyssTools.AnimationTools
{
    /// <summary>
    /// Builds an Animator Controller for the first-person arms from the organized clip folders.
    /// One sub-state machine per weapon; WeaponType switches between them (through the Equip clip if there is one).
    /// Rebuilding reuses the same asset, so prefabs that reference it keep working.
    /// </summary>
    public static class ArmsAnimatorBuilder
    {
        public sealed class Options
        {
            public float transitionDuration = 0.1f;
            public AvatarMask mask;
        }

        // Order of the phases inside a sequence (e.g. Draw -> Hold -> Release). Lower plays first.
        private static readonly (string key, int rank)[] Phases =
        {
            ("Draw", 0), ("Charge", 0), ("Raise", 0), ("Dodge", 1), ("Fall", 1),
            ("Aim", 2), ("Hold", 2), ("Activate", 3), ("Shove", 3), ("Release", 4), ("Hit", 5)
        };

        private sealed class Context
        {
            public AnimatorController controller;
            public Options options;
            public readonly Dictionary<string, AnimatorControllerParameterType> parameters = new Dictionary<string, AnimatorControllerParameterType>();
            public readonly List<string> report = new List<string>();
            public int states;
        }

        private sealed class WeaponBuild
        {
            public WeaponEntry entry;
            public AnimatorStateMachine machine;
            public AnimatorState idle;
            public AnimatorState equip;
        }

        public static List<string> Build(string controllerPath, IList<WeaponEntry> weapons, Options options)
        {
            var ctx = new Context { options = options };
            ctx.controller = PrepareController(controllerPath);

            AddParam(ctx, ArmsParams.WeaponType, AnimatorControllerParameterType.Int);
            AddParam(ctx, ArmsParams.AttackSpeed, AnimatorControllerParameterType.Float, 1f);

            AnimatorStateMachine root = ctx.controller.layers[0].stateMachine;
            var built = new List<WeaponBuild>();
            int column = 0;

            foreach (WeaponEntry weapon in weapons.Where(w => w.folder != null))
            {
                var wb = new WeaponBuild { entry = weapon };
                wb.machine = root.AddStateMachine(weapon.Name, new Vector3(300 + column * 260, 120, 0));
                column++;
                BuildWeapon(ctx, wb);
                if (wb.idle == null)
                {
                    ctx.report.Add($"{weapon.Name}: no Idle folder/clip, the weapon was skipped.");
                    root.RemoveStateMachine(wb.machine);
                    continue;
                }
                built.Add(wb);
            }

            if (built.Count == 0)
            {
                ctx.report.Add("Nothing was built: no weapon has an Idle clip.");
                return ctx.report;
            }

            root.defaultState = built[0].idle;
            BuildWeaponSwitching(ctx, built);

            // Arms-only mask on the base layer: spine, hips and legs stay still, so a slash from a full-body
            // clip can't turn the torso and swing the arms out of the camera.
            if (options.mask != null)
            {
                AnimatorControllerLayer[] layers = ctx.controller.layers;
                layers[0].avatarMask = options.mask;
                ctx.controller.layers = layers;
            }

            EditorUtility.SetDirty(ctx.controller);
            AssetDatabase.SaveAssets();

            ctx.report.Insert(0, $"Built {controllerPath}: {built.Count} weapon(s), {ctx.states} state(s), {ctx.parameters.Count} parameter(s).");
            ctx.report.Add("Parameters: " + string.Join(", ", ctx.parameters.Select(p => $"{p.Key} ({p.Value})")));
            return ctx.report;
        }

        /// <summary>Creates the controller, or empties an existing one in place (same asset, same references).</summary>
        private static AnimatorController PrepareController(string path)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null) return AnimatorController.CreateAnimatorControllerAtPath(path);

            foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(path))
                if (sub is BlendTree) Object.DestroyImmediate(sub, true);

            while (controller.layers.Length > 0) controller.RemoveLayer(0);
            controller.parameters = new AnimatorControllerParameter[0];
            controller.AddLayer("Base Layer");
            return controller;
        }

        private static void AddParam(Context ctx, string name, AnimatorControllerParameterType type, float defaultFloat = 0f)
        {
            if (string.IsNullOrEmpty(name) || ctx.parameters.ContainsKey(name)) return;
            ctx.parameters[name] = type;
            var p = new AnimatorControllerParameter { name = name, type = type, defaultFloat = defaultFloat };
            ctx.controller.AddParameter(p);
        }

        // ---------- One weapon ----------

        private static void BuildWeapon(Context ctx, WeaponBuild wb)
        {
            List<FolderRule> rules = wb.entry.rules;
            FolderRule idleRule = rules.FirstOrDefault(r => r.role == FolderRole.Idle);
            FolderRule locoRule = rules.FirstOrDefault(r => r.role == FolderRole.Locomotion);
            FolderRule equipRule = rules.FirstOrDefault(r => r.role == FolderRole.Equip);

            int row = 0;
            Vector3 Pos(int col) => new Vector3(250 + col * 230, row * 70, 0);

            // Idle (+ walk/run blend).
            if (idleRule != null)
            {
                List<AnimationClip> idleClips = ArmsRecipeScanner.ClipsIn(idleRule.folderPath);
                AnimationClip idleClip = PickMain(idleClips);
                if (idleClip != null)
                {
                    wb.idle = wb.machine.AddState("Idle", Pos(0));
                    ctx.states++;
                    wb.machine.defaultState = wb.idle;
                    wb.idle.motion = locoRule != null ? BuildLocomotionTree(ctx, wb, idleClip, locoRule) : idleClip;
                    row++;
                    foreach (AnimationClip extra in idleClips.Where(c => c != idleClip)) AddLooseState(ctx, wb, extra, Pos(3), ref row);
                }
            }
            if (wb.idle == null) return;

            if (equipRule != null)
            {
                List<AnimationClip> clips = ArmsRecipeScanner.ClipsIn(equipRule.folderPath);
                AnimationClip equipClip = clips.FirstOrDefault(c => !c.name.ToLowerInvariant().Contains("unequip"));
                if (equipClip != null)
                {
                    wb.equip = AddState(ctx, wb, "Equip", equipClip, Pos(1));
                    ExitTo(ctx, wb.equip, wb.idle);
                    row++;
                }
                foreach (AnimationClip extra in clips.Where(c => c != equipClip)) AddLooseState(ctx, wb, extra, Pos(3), ref row);
            }

            foreach (FolderRule rule in rules)
            {
                switch (rule.role)
                {
                    case FolderRole.OneShot: BuildOneShot(ctx, wb, rule, ref row); break;
                    case FolderRole.Hold: BuildHold(ctx, wb, rule, ref row); break;
                    case FolderRole.Charge: BuildCharge(ctx, wb, rule, ref row); break;
                }
            }
        }

        private static BlendTree BuildLocomotionTree(Context ctx, WeaponBuild wb, AnimationClip idle, FolderRule loco)
        {
            string param = string.IsNullOrEmpty(loco.parameter) ? ArmsParams.MoveSpeed : loco.parameter;
            AddParam(ctx, param, AnimatorControllerParameterType.Float);

            var tree = new BlendTree { name = wb.entry.Name + " Idle-Walk-Run", blendType = BlendTreeType.Simple1D, blendParameter = param, useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(tree, ctx.controller);
            tree.AddChild(idle, 0f);

            // 0 = still, 0.5 = walking, 1 = running.
            foreach (AnimationClip c in ArmsRecipeScanner.ClipsIn(loco.folderPath))
            {
                string n = c.name.ToLowerInvariant();
                if (n.Contains("walk")) tree.AddChild(c, 0.5f);
                else if (n.Contains("run")) tree.AddChild(c, 1f);
            }
            ctx.report.Add($"{wb.entry.Name}: Idle blends into walk/run with the float '{param}' (0 still, 0.5 walk, 1 run).");
            return tree;
        }

        /// <summary>A trigger plays the clip (or a sequence such as Charge -> Release) once, then back to Idle.</summary>
        private static void BuildOneShot(Context ctx, WeaponBuild wb, FolderRule rule, ref int row)
        {
            List<AnimationClip> clips = ArmsRecipeScanner.ClipsIn(rule.folderPath);
            if (clips.Count == 0 || string.IsNullOrEmpty(rule.parameter)) return;
            AddParam(ctx, rule.parameter, AnimatorControllerParameterType.Trigger);

            List<AnimationClip> sequence = Sequence(clips);
            AnimatorState previous = null, first = null;
            int col = 1;
            foreach (AnimationClip clip in sequence)
            {
                AnimatorState s = AddState(ctx, wb, StateName(rule, clip, sequence.Count), clip, new Vector3(250 + col * 230, row * 70, 0));
                if (rule.useAttackSpeed) { s.speedParameterActive = true; s.speedParameter = ArmsParams.AttackSpeed; }
                if (previous == null) first = s; else ExitTo(ctx, previous, s, 1f);
                previous = s;
                col++;
            }

            AnimatorStateTransition enter = wb.idle.AddTransition(first);
            enter.hasExitTime = false;
            enter.duration = ctx.options.transitionDuration;
            enter.AddCondition(AnimatorConditionMode.If, 0, rule.parameter);
            ExitTo(ctx, previous, wb.idle, 0.9f);
            row++;

            foreach (AnimationClip extra in clips.Except(sequence)) AddLooseState(ctx, wb, extra, new Vector3(250 + col * 230, row * 70, 0), ref row);
        }

        /// <summary>Bool true: enter clip -> loop clip. Bool false: exit clip -> Idle. A "Hit" clip plays on a trigger while looping.</summary>
        private static void BuildHold(Context ctx, WeaponBuild wb, FolderRule rule, ref int row)
        {
            List<AnimationClip> clips = ArmsRecipeScanner.ClipsIn(rule.folderPath);
            if (clips.Count == 0 || string.IsNullOrEmpty(rule.parameter)) return;
            AddParam(ctx, rule.parameter, AnimatorControllerParameterType.Bool);

            AnimationClip loop = clips.FirstOrDefault(c => c.isLooping) ?? clips[0];
            AnimationClip hit = clips.FirstOrDefault(c => c != loop && Has(c, "hit"));
            AnimationClip exit = clips.Where(c => c != loop && c != hit && Has(c, "land")).OrderBy(c => c.name.Length).FirstOrDefault();
            AnimationClip enter = clips.FirstOrDefault(c => c != loop && c != hit && c != exit && Rank(c) <= 1 && !Has(c, "land"));

            float y = row * 70;
            AnimatorState loopState = AddState(ctx, wb, rule.displayName + "_Loop", loop, new Vector3(250 + 2 * 230, y, 0));
            AnimatorState start = loopState;
            if (enter != null)
            {
                start = AddState(ctx, wb, rule.displayName + "_Enter", enter, new Vector3(250 + 230, y, 0));
                ExitTo(ctx, start, loopState, 1f);
            }

            AnimatorStateTransition on = wb.idle.AddTransition(start);
            on.hasExitTime = false;
            on.duration = ctx.options.transitionDuration;
            on.AddCondition(AnimatorConditionMode.If, 0, rule.parameter);

            AnimatorState back = wb.idle;
            if (exit != null)
            {
                back = AddState(ctx, wb, rule.displayName + "_Exit", exit, new Vector3(250 + 3 * 230, y, 0));
                ExitTo(ctx, back, wb.idle, 0.9f);
            }
            foreach (AnimatorState s in new[] { start, loopState }.Distinct())
            {
                AnimatorStateTransition off = s.AddTransition(back);
                off.hasExitTime = false;
                off.duration = ctx.options.transitionDuration;
                off.AddCondition(AnimatorConditionMode.IfNot, 0, rule.parameter);
            }

            if (hit != null)
            {
                string hitTrigger = rule.parameter + "Hit";
                AddParam(ctx, hitTrigger, AnimatorControllerParameterType.Trigger);
                AnimatorState hitState = AddState(ctx, wb, rule.displayName + "_Hit", hit, new Vector3(250 + 2 * 230, y + 50, 0));
                AnimatorStateTransition t = loopState.AddTransition(hitState);
                t.hasExitTime = false;
                t.duration = 0.05f;
                t.AddCondition(AnimatorConditionMode.If, 0, hitTrigger);
                ExitTo(ctx, hitState, loopState, 0.9f);
                row++;
            }
            row++;

            foreach (AnimationClip extra in clips.Where(c => c != loop && c != hit && c != exit && c != enter))
                AddLooseState(ctx, wb, extra, new Vector3(250 + 4 * 230, row * 70, 0), ref row);
        }

        /// <summary>
        /// Bow draw, like the game does it: the bool starts the draw, the DrawRatio float (0..1) moves the clip
        /// (so the arms follow the real draw), at full draw it loops the hold clip, and the Release trigger shoots.
        /// </summary>
        private static void BuildCharge(Context ctx, WeaponBuild wb, FolderRule rule, ref int row)
        {
            List<AnimationClip> own = ArmsRecipeScanner.ClipsIn(rule.folderPath);
            string parent = System.IO.Path.GetDirectoryName(rule.folderPath).Replace('\\', '/');

            AnimationClip draw = own.FirstOrDefault(c => Has(c, "draw") || Has(c, "charge")) ?? own.FirstOrDefault();
            AnimationClip hold = own.FirstOrDefault(c => Has(c, "hold") || Has(c, "aim")) ?? ArmsRecipeScanner.ClipsIn(parent + "/AimHold").FirstOrDefault();
            AnimationClip release = own.FirstOrDefault(c => Has(c, "release")) ?? ArmsRecipeScanner.ClipsIn(parent + "/Release").FirstOrDefault();
            if (draw == null || string.IsNullOrEmpty(rule.parameter)) return;

            AddParam(ctx, rule.parameter, AnimatorControllerParameterType.Bool);
            AddParam(ctx, ArmsParams.DrawRatio, AnimatorControllerParameterType.Float);
            AddParam(ctx, ArmsParams.Release, AnimatorControllerParameterType.Trigger);

            float y = row * 70;
            AnimatorState drawState = AddState(ctx, wb, "Draw", draw, new Vector3(250 + 230, y, 0));
            drawState.timeParameterActive = true;
            drawState.timeParameter = ArmsParams.DrawRatio;

            AnimatorStateTransition on = wb.idle.AddTransition(drawState);
            on.hasExitTime = false;
            on.duration = ctx.options.transitionDuration;
            on.AddCondition(AnimatorConditionMode.If, 0, rule.parameter);

            var aiming = new List<AnimatorState> { drawState };
            if (hold != null)
            {
                AnimatorState holdState = AddState(ctx, wb, "AimHold", hold, new Vector3(250 + 2 * 230, y, 0));
                AnimatorStateTransition full = drawState.AddTransition(holdState);
                full.hasExitTime = false;
                full.duration = 0.05f;
                full.AddCondition(AnimatorConditionMode.Greater, 0.99f, ArmsParams.DrawRatio);
                aiming.Add(holdState);
            }

            AnimatorState releaseState = release != null ? AddState(ctx, wb, "Release", release, new Vector3(250 + 3 * 230, y, 0)) : null;
            if (releaseState != null) ExitTo(ctx, releaseState, wb.idle, 0.9f);

            foreach (AnimatorState s in aiming)
            {
                // Release first: the code sets the trigger and drops the bool at the same time.
                if (releaseState != null)
                {
                    AnimatorStateTransition shoot = s.AddTransition(releaseState);
                    shoot.hasExitTime = false;
                    shoot.duration = 0.05f;
                    shoot.AddCondition(AnimatorConditionMode.If, 0, ArmsParams.Release);
                }
                AnimatorStateTransition cancel = s.AddTransition(wb.idle);
                cancel.hasExitTime = false;
                cancel.duration = ctx.options.transitionDuration;
                cancel.AddCondition(AnimatorConditionMode.IfNot, 0, rule.parameter);
            }
            row++;
        }

        /// <summary>WeaponType changes: from every weapon's Idle to the other weapon's Equip clip (or straight to its Idle).</summary>
        private static void BuildWeaponSwitching(Context ctx, List<WeaponBuild> built)
        {
            foreach (WeaponBuild from in built)
            {
                foreach (WeaponBuild to in built)
                {
                    if (to == from) continue;
                    AnimatorState target = to.equip ?? to.idle;
                    AnimatorStateTransition t = from.idle.AddTransition(target);
                    t.hasExitTime = false;
                    t.duration = ctx.options.transitionDuration;
                    t.AddCondition(AnimatorConditionMode.Equals, to.entry.weaponType, ArmsParams.WeaponType);
                }
            }
        }

        // ---------- Helpers ----------

        private static AnimatorState AddState(Context ctx, WeaponBuild wb, string name, Motion motion, Vector3 position)
        {
            AnimatorState s = wb.machine.AddState(UniqueName(wb.machine, name), position);
            s.motion = motion;
            ctx.states++;
            return s;
        }

        /// <summary>Clips that don't fit the chain still get a state (not connected), so they are there to wire by hand.</summary>
        private static void AddLooseState(Context ctx, WeaponBuild wb, AnimationClip clip, Vector3 position, ref int row)
        {
            AddState(ctx, wb, clip.name, clip, position);
            row++;
        }

        private static void ExitTo(Context ctx, AnimatorState from, AnimatorState to, float exitTime = 0.9f)
        {
            AnimatorStateTransition t = from.AddTransition(to);
            t.hasExitTime = true;
            t.exitTime = exitTime;
            t.duration = ctx.options.transitionDuration;
        }

        /// <summary>
        /// Which clips of a folder play in a row. If the clips name two or more phases (Draw, Hold, Release...),
        /// one clip per phase in phase order. Otherwise they are alternatives: only the main one is chained.
        /// </summary>
        private static List<AnimationClip> Sequence(List<AnimationClip> clips)
        {
            var byPhase = clips.Where(c => Rank(c) >= 0).GroupBy(Rank).OrderBy(g => g.Key).Select(g => g.OrderBy(c => c.name).First()).ToList();
            if (byPhase.Count >= 2) return byPhase;
            return new List<AnimationClip> { PickMain(clips) };
        }

        private static AnimationClip PickMain(List<AnimationClip> clips)
        {
            if (clips.Count == 0) return null;
            return clips.FirstOrDefault(c => Has(c, "forward") || Has(c, "front") || c.name.EndsWith("_01"))
                   ?? clips.OrderBy(c => c.name.Length).ThenBy(c => c.name).First();
        }

/// <summary>
        /// The phase of a clip is the LAST phase word in its name: "DodgeShot_Release" is a Release
        /// (the "Dodge" belongs to the skill's name), "PowerShot_Hold" is a Hold.
        /// </summary>
        private static int Rank(AnimationClip clip) => LastPhase(clip.name).rank;

        private static (string key, int rank) LastPhase(string name)
        {
            (string key, int rank) best = (null, -1);
            int bestPos = -1;
            foreach ((string key, int rank) in Phases)
            {
                int pos = name.LastIndexOf(key, System.StringComparison.OrdinalIgnoreCase);
                if (pos > bestPos) { bestPos = pos; best = (key, rank); }
            }
            return best;
        }

        private static bool Has(AnimationClip c, string word) => c.name.IndexOf(word, System.StringComparison.OrdinalIgnoreCase) >= 0;

        private static string StateName(FolderRule rule, AnimationClip clip, int sequenceLength)
        {
            string folder = rule.displayName;
            if (sequenceLength <= 1) return folder;
            string phase = LastPhase(clip.name).key;
            return folder + "_" + (phase ?? clip.name);
        }

        private static string UniqueName(AnimatorStateMachine machine, string name)
        {
            string result = name;
            int i = 2;
            while (machine.states.Any(s => s.state.name == result)) result = name + " " + i++;
            return result;
        }

        /// <summary>An avatar mask with only the arms and fingers on.</summary>
        public static AvatarMask CreateArmsOnlyMask(string path)
        {
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(path);
            bool isNew = mask == null;
            if (isNew) mask = new AvatarMask();

            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
            {
                var part = (AvatarMaskBodyPart)i;
                bool arms = part == AvatarMaskBodyPart.LeftArm || part == AvatarMaskBodyPart.RightArm ||
                            part == AvatarMaskBodyPart.LeftFingers || part == AvatarMaskBodyPart.RightFingers;
                mask.SetHumanoidBodyPartActive(part, arms);
            }

            if (isNew) AssetDatabase.CreateAsset(mask, path);
            else EditorUtility.SetDirty(mask);
            AssetDatabase.SaveAssets();
            return mask;
        }
    }
}
