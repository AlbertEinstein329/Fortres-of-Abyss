using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AbyssTools.SceneValidator
{
    /// <summary>Finds every rule and runs the enabled ones on a scene.</summary>
    public static class SceneValidator
    {
        private const string DisabledPrefKey = "AbyssTools.SceneValidator.Disabled.";

        private static List<IValidationRule> rules;

        /// <summary>All classes that implement IValidationRule, sorted by name.</summary>
        public static IReadOnlyList<IValidationRule> Rules
        {
            get
            {
                if (rules == null)
                {
                    rules = TypeCache.GetTypesDerivedFrom<IValidationRule>()
                        .Where(t => !t.IsAbstract && !t.IsInterface && t.GetConstructor(Type.EmptyTypes) != null)
                        .Select(t => (IValidationRule)Activator.CreateInstance(t))
                        .OrderBy(r => r.Name)
                        .ToList();
                }
                return rules;
            }
        }

        public static bool IsEnabled(IValidationRule rule) => !EditorPrefs.GetBool(DisabledPrefKey + rule.GetType().FullName, false);

        public static void SetEnabled(IValidationRule rule, bool enabled) => EditorPrefs.SetBool(DisabledPrefKey + rule.GetType().FullName, !enabled);

        public static List<ValidationIssue> Run(Scene scene, SceneValidatorSettings settings)
        {
            var issues = new List<ValidationIssue>();
            var context = new ValidationContext(scene, settings, issues);

            foreach (IValidationRule rule in Rules)
            {
                if (!IsEnabled(rule)) continue;
                context.BeginRule(rule);
                try
                {
                    rule.Run(context);
                }
                catch (Exception e)
                {
                    // A broken rule must not stop the others.
                    context.Report(Severity.Error, "The rule itself failed: " + e.Message);
                    Debug.LogException(e);
                }
            }

            return issues
                .OrderByDescending(i => i.Severity)
                .ThenBy(i => i.RuleName)
                .ToList();
        }
    }
}
