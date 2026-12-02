using System;
using UnityEditor;
using UnityEngine;

namespace AbyssTools.SceneValidator
{
    [Serializable]
    public sealed class RequiredField
    {
        [Tooltip("Class name of the component, e.g. PlayerRespawn.")]
        public string typeName;
        [Tooltip("Serialized field name, e.g. defaultCheckpoint.")]
        public string fieldName;
    }

    [Serializable]
    public sealed class ComponentCount
    {
        [Tooltip("Class name of the component, e.g. AudioListener.")]
        public string typeName;
        public int min = 1;
        public int max = 1;
    }

    /// <summary>Project-specific values. Without an asset, the defaults below are used.</summary>
    [CreateAssetMenu(menuName = "Abyss Tools/Scene Validator Settings", fileName = "SceneValidatorSettings")]
    public sealed class SceneValidatorSettings : ScriptableObject
    {
        [Header("Your own scripts")]
        [Tooltip("Folders with YOUR scripts. Empty-reference warnings only look at scripts inside these folders, so third-party assets don't flood the list.")]
        public string[] ownScriptFolders = { "Assets/Scripts" };

        [Tooltip("Fields that are allowed to stay empty, as TypeName.fieldName (e.g. EnemyController.bodyRenderer).")]
        public string[] optionalFields = Array.Empty<string>();

        [Header("Fields that must be assigned (error if empty)")]
        public RequiredField[] requiredFields =
        {
            new RequiredField { typeName = "PlayerRespawn", fieldName = "defaultCheckpoint" }
        };

        [Header("How many of each component the scene must have (active only)")]
        public ComponentCount[] componentCounts =
        {
            new ComponentCount { typeName = "AudioListener", min = 1, max = 1 },
            new ComponentCount { typeName = "EventSystem", min = 0, max = 1 },
            new ComponentCount { typeName = "PlayerRespawn", min = 1, max = 1 }
        };

        [Header("NavMesh")]
        [Tooltip("Max distance from an agent to the NavMesh before it counts as 'off the NavMesh'.")]
        public float navMeshSnapDistance = 1f;

        [Header("Fall check (walks the edges of the NavMesh)")]
        [Tooltip("The check only looks at NavMesh connected to these components, so roofs and unreachable islands are ignored.")]
        public string[] reachableFromTypes = { "PlayerRespawn", "CharacterController", "NavMeshAgent" };
        [Tooltip("How far past the NavMesh edge to probe. Must be larger than the agent radius.")]
        public float probeDistance = 0.8f;
        [Tooltip("A drop higher than this is reported as a warning.")]
        public float maxSafeDrop = 6f;
        [Tooltip("If the downward ray finds nothing within this length, it's a hole into the void.")]
        public float voidRayLength = 100f;
        [Tooltip("Spacing between probes along a long edge.")]
        public float probeSpacing = 1f;
        public LayerMask geometryMask = Physics.DefaultRaycastLayers;
        [Tooltip("Stops listing fall issues after this many, to keep the list readable.")]
        public int maxFallIssues = 40;

        /// <summary>The first settings asset in the project, or an in-memory copy with the defaults.</summary>
        public static SceneValidatorSettings LoadOrDefault()
        {
            string[] guids = AssetDatabase.FindAssets("t:" + nameof(SceneValidatorSettings));
            if (guids.Length > 0)
            {
                var asset = AssetDatabase.LoadAssetAtPath<SceneValidatorSettings>(AssetDatabase.GUIDToAssetPath(guids[0]));
                if (asset != null) return asset;
            }

            var defaults = CreateInstance<SceneValidatorSettings>();
            defaults.hideFlags = HideFlags.DontSave;
            return defaults;
        }
    }
}
