using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace AbyssTools.SceneValidator.Rules
{
    /// <summary>Settings-driven: "exactly 1 AudioListener", "at most 1 EventSystem", etc.</summary>
    public sealed class ComponentCountRule : IValidationRule
    {
        public string Name => "Component counts";
        public string Description => "How many active copies of a component the scene must have (from the settings).";

        public void Run(ValidationContext context)
        {
            foreach (ComponentCount rule in context.Settings.componentCounts ?? new ComponentCount[0])
            {
                if (string.IsNullOrEmpty(rule.typeName)) continue;

                var found = context.ComponentsByTypeName(rule.typeName, onlyActive: true).ToList();
                if (found.Count < rule.min)
                {
                    context.Report(Severity.Error, $"Expected at least {rule.min} active {rule.typeName}, found {found.Count}.");
                }
                else if (found.Count > rule.max)
                {
                    foreach (Component c in found)
                        context.Report(Severity.Warning, $"Expected at most {rule.max} active {rule.typeName}, found {found.Count}: {ValidationContext.PathOf(c)}.", c);
                }
            }
        }
    }

    /// <summary>Prefab instances whose prefab asset was deleted.</summary>
    public sealed class MissingPrefabRule : IValidationRule
    {
        public string Name => "Missing prefabs";
        public string Description => "Prefab instances whose source prefab no longer exists.";

        public void Run(ValidationContext context)
        {
            foreach (GameObject go in context.AllGameObjects)
            {
                if (PrefabUtility.IsPrefabAssetMissing(go) && PrefabUtility.IsOutermostPrefabInstanceRoot(go))
                    context.Report(Severity.Error, $"{ValidationContext.PathOf(go)}: its prefab asset is missing.", go);
            }
        }
    }

    /// <summary>Renderers that will show pink or nothing.</summary>
    public sealed class MaterialsRule : IValidationRule
    {
        public string Name => "Materials";
        public string Description => "Empty material slots, broken shaders, and Built-in shaders used in a URP/HDRP project (they render pink).";

        public void Run(ValidationContext context)
        {
            bool usesSrp = GraphicsSettings.currentRenderPipeline != null;

            foreach (Renderer renderer in context.Components<Renderer>(onlyActive: false))
            {
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material m = materials[i];
                    string where = $"{ValidationContext.PathOf(renderer)} (slot {i})";

                    if (m == null)
                    {
                        context.Report(Severity.Warning, $"{where}: empty material slot.", renderer);
                        continue;
                    }

                    string shader = m.shader != null ? m.shader.name : "";
                    if (m.shader == null || shader == "Hidden/InternalErrorShader")
                        context.Report(Severity.Error, $"{where}: material '{m.name}' has a broken shader (pink).", renderer);
                    else if (usesSrp && (shader == "Standard" || shader == "Standard (Specular setup)" || shader.StartsWith("Legacy Shaders/")))
                        context.Report(Severity.Warning, $"{where}: material '{m.name}' uses '{shader}', a Built-in shader. It renders pink in URP/HDRP.", renderer);
                }
            }
        }
    }
}
