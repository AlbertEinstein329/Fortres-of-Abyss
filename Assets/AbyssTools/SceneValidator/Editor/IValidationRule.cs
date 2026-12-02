namespace AbyssTools.SceneValidator
{
    /// <summary>
    /// A single check. To add a new one, create a class that implements this interface
    /// (with a parameterless constructor). The window finds it automatically.
    /// </summary>
    public interface IValidationRule
    {
        string Name { get; }
        string Description { get; }
        void Run(ValidationContext context);
    }
}
