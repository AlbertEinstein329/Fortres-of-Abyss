using UnityEngine;

namespace AbyssTools.SceneValidator
{
    public enum Severity
    {
        Info,
        Warning,
        Error
    }

    /// <summary>One problem found by a rule. It points to an object, a world position, or both.</summary>
    public sealed class ValidationIssue
    {
        public Severity Severity { get; }
        public string RuleName { get; }
        public string Message { get; }
        public Object Target { get; }
        public Vector3? WorldPosition { get; }

        public ValidationIssue(Severity severity, string ruleName, string message, Object target, Vector3? worldPosition)
        {
            Severity = severity;
            RuleName = ruleName;
            Message = message;
            Target = target;
            WorldPosition = worldPosition;
        }
    }
}
