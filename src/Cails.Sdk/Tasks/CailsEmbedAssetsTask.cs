using Microsoft.Build.Framework;

namespace Cails.Sdk.Tasks;

/// <summary>
/// MSBuild task scaffold for compile-time Brotli asset embedding (implemented in Phase 7).
/// </summary>
public sealed class CailsEmbedAssetsTask : ITask
{
    public IBuildEngine? BuildEngine { get; set; }

    public ITaskHost? HostObject { get; set; }

    public bool Execute() => true;
}
