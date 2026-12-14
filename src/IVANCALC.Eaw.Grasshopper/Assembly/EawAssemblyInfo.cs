using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Runtime;
using System.Drawing;
using System.Runtime.CompilerServices;

namespace IVANCALC.Eaw.Grasshopper.Assembly;

public sealed class EawAssemblyInfo : GH_AssemblyInfo
{
    public override string Name => "IVANCALC EAW";
    public override Bitmap? Icon => null;
    public override string Description => "AT2025 EAW calculation components — clean canonical Grasshopper runtime.";
    public override Guid Id => new("e1d24cd0-d602-4f75-bfbe-f739c9833441");
    public override string AuthorName => "IVANCALC / TU Graz research contract";
    public override string AuthorContact => string.Empty;
}

public sealed class EawAssemblyPriority : GH_AssemblyPriority
{
    public override GH_LoadingInstruction PriorityLoad()
    {
#if !MONOLITHIC_GHA
        ManagedDependencyBootstrapper.Initialize();
#endif
        return PriorityLoadAfterManagedDependenciesAreAvailable();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static GH_LoadingInstruction PriorityLoadAfterManagedDependenciesAreAvailable()
    {
        var validation = EawContractRuntime.Catalog.Validate();
        return validation.IsValid ? GH_LoadingInstruction.Proceed : GH_LoadingInstruction.Abort;
    }
}
