using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Contracts;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Parameters;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

public static class EawContractRuntime
{
    public static readonly GrasshopperContractCatalog Catalog = GrasshopperContractCatalog.LoadFrozenV1();
    private static readonly IReadOnlyDictionary<string, ComponentContract> Components = Catalog.Components.Components.ToDictionary(x => x.ContractId, StringComparer.Ordinal);
    public static ComponentContract Component(string contractId) => Components.TryGetValue(contractId, out var value)
        ? value
        : throw new ArgumentOutOfRangeException(nameof(contractId), contractId, "Unknown canonical component contract.");

    public static GH_ParamAccess Access(string access) => access switch
    {
        "Item" => GH_ParamAccess.item,
        "List" => GH_ParamAccess.list,
        "Tree" => GH_ParamAccess.tree,
        _ => throw new ArgumentOutOfRangeException(nameof(access), access, "Unsupported Grasshopper access mode."),
    };

    public static GH_Exposure Exposure(string exposure) => exposure switch
    {
        "Primary" => GH_Exposure.primary,
        "Secondary" => GH_Exposure.secondary,
        _ => GH_Exposure.hidden,
    };

    // Grasshopper's manager types are protected SDK members. Only the derived
    // components can access them. Keep the SDK calls at that boundary and share
    // all contract selection, ordering and registration policy through delegates.
    internal static void RegisterContractParameters(
        string contractId, bool inputs,
        Func<IGH_Param, string, string, string, GH_ParamAccess, int> addTyped,
        Func<string, string, string, GH_ParamAccess, int> addGeneric,
        Func<string, string, string, GH_ParamAccess, int> addInteger,
        Func<string, string, string, GH_ParamAccess, int> addNumber,
        Func<string, string, string, GH_ParamAccess, int> addBoolean,
        Func<string, string, string, GH_ParamAccess, int> addBrep,
        Func<string, string, string, GH_ParamAccess, int> addSurface,
        Func<string, string, string, GH_ParamAccess, int> addText,
        Action<int, bool>? setOptional = null)
    {
        var contract = Component(contractId);
        foreach (var p in (inputs ? contract.Inputs : contract.Outputs).OrderBy(x => x.Slot))
        {
            var access = Access(p.Access);
            int index;
            if (p.DataType == "Goo")
            {
                if (p.AcceptedGooTypeIds is { Count: > 1 })
                    index = addGeneric(p.Name, p.Nickname, p.Description, access);
                else
                {
                    var typeId = p.GooTypeId ?? p.AcceptedGooTypeIds?.FirstOrDefault()
                        ?? throw new InvalidOperationException($"Goo parameter {p.Name} has no canonical type ID.");
                    index = addTyped(EawParameterFactory.Create(typeId), p.Name, p.Nickname, p.Description, access);
                }
            }
            else
            {
                var add = p.DataType switch
                {
                    "Generic" => addGeneric,
                    "Integer" => addInteger,
                    "Number" or "NumberTree" => addNumber,
                    "Boolean" => addBoolean,
                    "Brep" => addBrep,
                    "Surface" => addSurface,
                    _ => addText,
                };
                index = add(p.Name, p.Nickname, p.Description, access);
            }
            if (inputs) setOptional!(index, !p.Required);
        }
    }
}

public abstract class EawTaskContractComponent<TResult> : GH_TaskCapableComponent<TResult>
{
    protected EawTaskContractComponent(string contractId)
        : base(
            EawContractRuntime.Component(contractId).Name,
            EawContractRuntime.Component(contractId).Nickname,
            EawContractRuntime.Component(contractId).Description,
            EawContractRuntime.Component(contractId).Category,
            UiNormalization.NormalizeContractSubcategory(contractId, EawContractRuntime.Component(contractId).Subcategory))
    {
        ContractId = contractId;
    }

    public string ContractId { get; }
    public override GH_Exposure Exposure => UiNormalization.NormalizeContractExposure(
        ContractId,
        EawContractRuntime.Exposure(EawContractRuntime.Component(ContractId).Exposure));

    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleForComponent(document, this, ContractId);
    }

    protected static void RegisterContractInputs(GH_InputParamManager manager, string contractId) =>
        EawContractRuntime.RegisterContractParameters(contractId, true,
            (p, n, nn, d, access) => manager.AddParameter(p, n, nn, d, access),
            (n, nn, d, access) => manager.AddGenericParameter(n, nn, d, access),
            (n, nn, d, access) => manager.AddIntegerParameter(n, nn, d, access),
            (n, nn, d, access) => manager.AddNumberParameter(n, nn, d, access),
            (n, nn, d, access) => manager.AddBooleanParameter(n, nn, d, access),
            (n, nn, d, access) => manager.AddBrepParameter(n, nn, d, access),
            (n, nn, d, access) => manager.AddSurfaceParameter(n, nn, d, access),
            (n, nn, d, access) => manager.AddTextParameter(n, nn, d, access),
            (index, optional) => manager[index].Optional = optional);

    protected static void RegisterContractOutputs(GH_OutputParamManager manager, string contractId) =>
        EawContractRuntime.RegisterContractParameters(contractId, false,
            (p, n, nn, d, access) => manager.AddParameter(p, n, nn, d, access),
            (n, nn, d, access) => manager.AddGenericParameter(n, nn, d, access),
            (n, nn, d, access) => manager.AddIntegerParameter(n, nn, d, access),
            (n, nn, d, access) => manager.AddNumberParameter(n, nn, d, access),
            (n, nn, d, access) => manager.AddBooleanParameter(n, nn, d, access),
            (n, nn, d, access) => manager.AddBrepParameter(n, nn, d, access),
            (n, nn, d, access) => manager.AddSurfaceParameter(n, nn, d, access),
            (n, nn, d, access) => manager.AddTextParameter(n, nn, d, access));
}

public abstract class EawContractComponent : GH_Component
{
    protected EawContractComponent(string contractId)
        : base(
            EawContractRuntime.Component(contractId).Name,
            EawContractRuntime.Component(contractId).Nickname,
            EawContractRuntime.Component(contractId).Description,
            EawContractRuntime.Component(contractId).Category,
            UiNormalization.NormalizeContractSubcategory(contractId, EawContractRuntime.Component(contractId).Subcategory))
    {
        ContractId = contractId;
    }

    public string ContractId { get; }
    public override GH_Exposure Exposure => UiNormalization.NormalizeContractExposure(
        ContractId,
        EawContractRuntime.Exposure(EawContractRuntime.Component(ContractId).Exposure));

    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleForComponent(document, this, ContractId);
    }


    protected static void RegisterContractInputs(GH_InputParamManager manager, string contractId) =>
        EawContractRuntime.RegisterContractParameters(contractId, true,
            (p, n, nn, d, access) => manager.AddParameter(p, n, nn, d, access),
            (n, nn, d, access) => manager.AddGenericParameter(n, nn, d, access),
            (n, nn, d, access) => manager.AddIntegerParameter(n, nn, d, access),
            (n, nn, d, access) => manager.AddNumberParameter(n, nn, d, access),
            (n, nn, d, access) => manager.AddBooleanParameter(n, nn, d, access),
            (n, nn, d, access) => manager.AddBrepParameter(n, nn, d, access),
            (n, nn, d, access) => manager.AddSurfaceParameter(n, nn, d, access),
            (n, nn, d, access) => manager.AddTextParameter(n, nn, d, access),
            (index, optional) => manager[index].Optional = optional);

    protected static void RegisterContractOutputs(GH_OutputParamManager manager, string contractId) =>
        EawContractRuntime.RegisterContractParameters(contractId, false,
            (p, n, nn, d, access) => manager.AddParameter(p, n, nn, d, access),
            (n, nn, d, access) => manager.AddGenericParameter(n, nn, d, access),
            (n, nn, d, access) => manager.AddIntegerParameter(n, nn, d, access),
            (n, nn, d, access) => manager.AddNumberParameter(n, nn, d, access),
            (n, nn, d, access) => manager.AddBooleanParameter(n, nn, d, access),
            (n, nn, d, access) => manager.AddBrepParameter(n, nn, d, access),
            (n, nn, d, access) => manager.AddSurfaceParameter(n, nn, d, access),
            (n, nn, d, access) => manager.AddTextParameter(n, nn, d, access));

    protected void SolveShell(IGH_DataAccess da)
    {
        if (Exposure == GH_Exposure.hidden)
            AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, ReportHarmonization.DeprecationMessage(Name, ReportHarmonization.CanonicalReplacement(ContractId)));
        if (ConstructionComponentRuntime.TrySolve(ContractId, da) ||
            BuildingModelComponentRuntime.TrySolve(ContractId, da) ||
            AustrianEnergyAssessmentCoordinator.TrySolve(ContractId, da) ||
            AuditEvidenceComponentRuntime.TrySolve(ContractId, da) ||
            ResultPresentationComponentRuntime.TrySolve(ContractId, da))
            return;
        var contract = EawContractRuntime.Component(ContractId);
        var diagnosticIndex = contract.Outputs.ToList().FindIndex(x => x.GooTypeId == "eaw.gh.diagnostics");
        var message = $"{EawGrasshopperRuntimeInfo.Release}: canonical shell '{ContractId}' is registered. Functional completion target: {FunctionalTarget(contract)}.";
        if (diagnosticIndex >= 0)
            da.SetData(diagnosticIndex, new EawDiagnosticsGoo(new EawDiagnostics(message, EawGrasshopperRuntimeInfo.CoreContractFingerprint, false)));
        AddRuntimeMessage(GH_RuntimeMessageLevel.Remark, message);
    }

    private static string FunctionalTarget(ComponentContract contract) => contract.PanelId switch
    {
        "01" or "02" or "03" => "Phase4.2",
        "04" or "05" => "Phase4.3",
        "06" or "07" => "Phase4.4",
        "08" => "Phase4.5",
        _ => "Unassigned",
    };
}
