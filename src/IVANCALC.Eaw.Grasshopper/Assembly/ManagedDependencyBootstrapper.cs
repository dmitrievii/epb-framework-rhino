using System.Reflection;
using System.Runtime.Loader;

namespace IVANCALC.Eaw.Grasshopper.Assembly;

/// <summary>
/// Resolves IVANCALC managed dependencies embedded into the single-file GHA.
/// RhinoCommon and Grasshopper are deliberately excluded and remain host-provided.
/// </summary>
internal static class ManagedDependencyBootstrapper
{
    private const string ResourcePrefix = "IVANCALC.Eaw.ManagedPayload.";
    private static readonly object Sync = new();
    private static bool _initialized;

    internal static void Initialize()
    {
        lock (Sync)
        {
            if (_initialized)
            {
                return;
            }

            AssemblyLoadContext.Default.Resolving += ResolveEmbeddedDependency;
            _initialized = true;
        }
    }

    private static System.Reflection.Assembly? ResolveEmbeddedDependency(
        AssemblyLoadContext context,
        AssemblyName requestedName)
    {
        var simpleName = requestedName.Name;
        if (string.IsNullOrWhiteSpace(simpleName) ||
            !simpleName.StartsWith("IVANCALC.Eaw.", StringComparison.Ordinal))
        {
            return null;
        }

        if (simpleName.Equals("IVANCALC.Eaw.Grasshopper", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        foreach (var loaded in context.Assemblies)
        {
            if (string.Equals(loaded.GetName().Name, simpleName, StringComparison.OrdinalIgnoreCase))
            {
                return loaded;
            }
        }

        var resourceName = ResourcePrefix + simpleName + ".dll";
        var owner = typeof(ManagedDependencyBootstrapper).Assembly;
        using var stream = owner.GetManifestResourceStream(resourceName);
        if (stream is null)
        {
            return null;
        }

        lock (Sync)
        {
            foreach (var loaded in context.Assemblies)
            {
                if (string.Equals(loaded.GetName().Name, simpleName, StringComparison.OrdinalIgnoreCase))
                {
                    return loaded;
                }
            }

            return context.LoadFromStream(stream);
        }
    }
}
