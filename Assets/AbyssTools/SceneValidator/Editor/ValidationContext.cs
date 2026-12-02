using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace AbyssTools.SceneValidator
{
    /// <summary>What a rule receives: the scene, the settings, every GameObject, and a way to report issues.</summary>
    public sealed class ValidationContext
    {
        private readonly List<ValidationIssue> issues;
        private string currentRule = "";

        public Scene Scene { get; }
        public SceneValidatorSettings Settings { get; }

        /// <summary>Every GameObject in the scene, including inactive ones.</summary>
        public IReadOnlyList<GameObject> AllGameObjects { get; }

        public ValidationContext(Scene scene, SceneValidatorSettings settings, List<ValidationIssue> issues)
        {
            Scene = scene;
            Settings = settings;
            this.issues = issues;

            var all = new List<GameObject>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    all.Add(t.gameObject);
            }
            AllGameObjects = all;
        }

        internal void BeginRule(IValidationRule rule) => currentRule = rule.Name;

        public void Report(Severity severity, string message, Object target = null, Vector3? worldPosition = null)
        {
            issues.Add(new ValidationIssue(severity, currentRule, message, target, worldPosition));
        }

        /// <summary>Every component of type T in the scene. Missing scripts are skipped.</summary>
        public IEnumerable<T> Components<T>(bool onlyActive) where T : Component
        {
            foreach (GameObject go in AllGameObjects)
            {
                if (onlyActive && !go.activeInHierarchy) continue;
                foreach (T c in go.GetComponents<T>())
                {
                    if (c == null) continue;
                    if (onlyActive && c is Behaviour b && !b.enabled) continue;
                    yield return c;
                }
            }
        }

        /// <summary>Components whose class name (short or full) matches. Lets rules check game scripts without referencing them.</summary>
        public IEnumerable<Component> ComponentsByTypeName(string typeName, bool onlyActive)
        {
            foreach (Component c in Components<Component>(onlyActive))
            {
                Type type = c.GetType();
                if (type.Name == typeName || type.FullName == typeName)
                    yield return c;
            }
        }

        /// <summary>Hierarchy path, for readable messages: "Root/Child/Object".</summary>
        public static string PathOf(Object obj)
        {
            Transform t = obj switch
            {
                GameObject go => go.transform,
                Component c => c.transform,
                _ => null
            };
            if (t == null) return obj != null ? obj.name : "(none)";

            string path = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }
            return path;
        }
    }
}
