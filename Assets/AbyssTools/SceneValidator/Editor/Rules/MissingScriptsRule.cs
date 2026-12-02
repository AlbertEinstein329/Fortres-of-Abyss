using UnityEditor;
using UnityEngine;

namespace AbyssTools.SceneValidator.Rules
{
    public sealed class MissingScriptsRule : IValidationRule
    {
        public string Name => "Missing scripts";
        public string Description => "Components whose script was deleted or renamed (\"The referenced script is missing\").";

        public void Run(ValidationContext context)
        {
            foreach (GameObject go in context.AllGameObjects)
            {
                int count = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
                if (count > 0)
                    context.Report(Severity.Error, $"{ValidationContext.PathOf(go)}: {count} missing script(s).", go);
            }
        }
    }
}
