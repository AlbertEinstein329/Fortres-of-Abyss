using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AbyssTools.SceneValidator.Rules
{
    /// <summary>Fields that point to an object that no longer exists ("Missing" in the Inspector).</summary>
    public sealed class BrokenReferencesRule : IValidationRule
    {
        public string Name => "Broken references";
        public string Description => "Fields shown as \"Missing\" in the Inspector: they pointed to something that was deleted.";

        public void Run(ValidationContext context)
        {
            foreach (Component component in context.Components<Component>(onlyActive: false))
            {
                var so = new SerializedObject(component);
                SerializedProperty prop = so.GetIterator();
                while (prop.NextVisible(true))
                {
                    if (prop.propertyType != SerializedPropertyType.ObjectReference) continue;
                    if (prop.objectReferenceValue == null && prop.objectReferenceInstanceIDValue != 0)
                    {
                        context.Report(Severity.Error,
                            $"{ValidationContext.PathOf(component)} > {component.GetType().Name}.{prop.propertyPath} is Missing.",
                            component);
                    }
                }
            }
        }
    }

    /// <summary>Empty fields (None) in YOUR scripts. Third-party scripts are skipped.</summary>
    public sealed class EmptyReferencesRule : IValidationRule
    {
        public string Name => "Empty references (own scripts)";
        public string Description => "Fields left as None in scripts inside the 'own script folders' from the settings.";

        public void Run(ValidationContext context)
        {
            string[] folders = context.Settings.ownScriptFolders ?? new string[0];
            string[] optional = context.Settings.optionalFields ?? new string[0];

            foreach (MonoBehaviour behaviour in context.Components<MonoBehaviour>(onlyActive: false))
            {
                MonoScript script = MonoScript.FromMonoBehaviour(behaviour);
                string scriptPath = script != null ? AssetDatabase.GetAssetPath(script) : "";
                if (!folders.Any(f => scriptPath.StartsWith(f))) continue;

                string typeName = behaviour.GetType().Name;
                var so = new SerializedObject(behaviour);
                SerializedProperty prop = so.GetIterator();
                while (prop.NextVisible(true))
                {
                    if (prop.propertyType != SerializedPropertyType.ObjectReference) continue;
                    if (prop.name == "m_Script") continue;
                    if (prop.objectReferenceValue != null || prop.objectReferenceInstanceIDValue != 0) continue;

                    string fieldName = prop.propertyPath.Split('.')[0];
                    if (optional.Contains(typeName + "." + fieldName)) continue;

                    context.Report(Severity.Warning,
                        $"{ValidationContext.PathOf(behaviour)} > {typeName}.{prop.propertyPath} is empty (None).",
                        behaviour);
                }
            }
        }
    }

    /// <summary>Settings-driven: fields that MUST be assigned, e.g. PlayerRespawn.defaultCheckpoint.</summary>
    public sealed class RequiredFieldsRule : IValidationRule
    {
        public string Name => "Required fields";
        public string Description => "Fields listed in the settings that must never be empty.";

        public void Run(ValidationContext context)
        {
            foreach (RequiredField required in context.Settings.requiredFields ?? new RequiredField[0])
            {
                if (string.IsNullOrEmpty(required.typeName) || string.IsNullOrEmpty(required.fieldName)) continue;

                foreach (Component component in context.ComponentsByTypeName(required.typeName, onlyActive: false))
                {
                    var so = new SerializedObject(component);
                    SerializedProperty prop = so.FindProperty(required.fieldName);
                    if (prop == null)
                    {
                        context.Report(Severity.Warning,
                            $"{required.typeName} has no serialized field '{required.fieldName}'. Was it renamed? Update the settings.",
                            component);
                    }
                    else if (prop.propertyType == SerializedPropertyType.ObjectReference && prop.objectReferenceValue == null)
                    {
                        context.Report(Severity.Error,
                            $"{ValidationContext.PathOf(component)} > {required.typeName}.{required.fieldName} must be assigned.",
                            component);
                    }
                }
            }
        }
    }
}
