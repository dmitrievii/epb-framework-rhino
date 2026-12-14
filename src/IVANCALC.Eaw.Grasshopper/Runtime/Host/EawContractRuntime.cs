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

    protected static void RegisterContractInputs(GH_InputParamManager manager, string contractId)
    {
        foreach (var parameter in EawContractRuntime.Component(contractId).Inputs.OrderBy(x => x.Slot))
        {
            var index = RegisterContractInput(manager, parameter);
            manager[index].Optional = !parameter.Required;
        }
    }

    protected static void RegisterContractOutputs(GH_OutputParamManager manager, string contractId)
    {
        foreach (var parameter in EawContractRuntime.Component(contractId).Outputs.OrderBy(x => x.Slot))
            RegisterContractOutput(manager, parameter);
    }

    private static int RegisterContractInput(GH_InputParamManager manager, ParameterContract p)
    {
        var access = EawContractRuntime.Access(p.Access);
        if (p.DataType == "Goo")
        {
            if (p.AcceptedGooTypeIds is { Count: > 1 })
                return manager.AddGenericParameter(p.Name, p.Nickname, p.Description, access);
            var typeId = p.GooTypeId ?? p.AcceptedGooTypeIds?.FirstOrDefault()
                ?? throw new InvalidOperationException($"Goo parameter {p.Name} has no canonical type ID.");
            return manager.AddParameter(EawParameterFactory.Create(typeId), p.Name, p.Nickname, p.Description, access);
        }
        return p.DataType switch
        {
            "Generic" => manager.AddGenericParameter(p.Name, p.Nickname, p.Description, access),
            "Integer" => manager.AddIntegerParameter(p.Name, p.Nickname, p.Description, access),
            "Number" or "NumberTree" => manager.AddNumberParameter(p.Name, p.Nickname, p.Description, access),
            "Boolean" => manager.AddBooleanParameter(p.Name, p.Nickname, p.Description, access),
            "Brep" => manager.AddBrepParameter(p.Name, p.Nickname, p.Description, access),
            "Surface" => manager.AddSurfaceParameter(p.Name, p.Nickname, p.Description, access),
            _ => manager.AddTextParameter(p.Name, p.Nickname, p.Description, access),
        };
    }

    private static int RegisterContractOutput(GH_OutputParamManager manager, ParameterContract p)
    {
        var access = EawContractRuntime.Access(p.Access);
        if (p.DataType == "Goo")
        {
            if (p.AcceptedGooTypeIds is { Count: > 1 })
                return manager.AddGenericParameter(p.Name, p.Nickname, p.Description, access);
            var typeId = p.GooTypeId ?? p.AcceptedGooTypeIds?.FirstOrDefault()
                ?? throw new InvalidOperationException($"Goo parameter {p.Name} has no canonical type ID.");
            return manager.AddParameter(EawParameterFactory.Create(typeId), p.Name, p.Nickname, p.Description, access);
        }
        return p.DataType switch
        {
            "Generic" => manager.AddGenericParameter(p.Name, p.Nickname, p.Description, access),
            "Integer" => manager.AddIntegerParameter(p.Name, p.Nickname, p.Description, access),
            "Number" or "NumberTree" => manager.AddNumberParameter(p.Name, p.Nickname, p.Description, access),
            "Boolean" => manager.AddBooleanParameter(p.Name, p.Nickname, p.Description, access),
            "Brep" => manager.AddBrepParameter(p.Name, p.Nickname, p.Description, access),
            "Surface" => manager.AddSurfaceParameter(p.Name, p.Nickname, p.Description, access),
            _ => manager.AddTextParameter(p.Name, p.Nickname, p.Description, access),
        };
    }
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


    protected static void RegisterContractInputs(GH_InputParamManager manager, string contractId)
    {
        foreach (var parameter in EawContractRuntime.Component(contractId).Inputs.OrderBy(x => x.Slot))
        {
            var index = RegisterContractInput(manager, parameter);
            manager[index].Optional = !parameter.Required;
        }
    }

    protected static void RegisterContractOutputs(GH_OutputParamManager manager, string contractId)
    {
        foreach (var parameter in EawContractRuntime.Component(contractId).Outputs.OrderBy(x => x.Slot))
            RegisterContractOutput(manager, parameter);
    }

    private static int RegisterContractInput(GH_InputParamManager manager, ParameterContract p)
    {
        var access = EawContractRuntime.Access(p.Access);
        if (p.DataType == "Goo")
        {
            if (p.AcceptedGooTypeIds is { Count: > 1 })
                return manager.AddGenericParameter(p.Name, p.Nickname, p.Description, access);
            var typeId = p.GooTypeId ?? p.AcceptedGooTypeIds?.FirstOrDefault()
                ?? throw new InvalidOperationException($"Goo parameter {p.Name} has no canonical type ID.");
            return manager.AddParameter(EawParameterFactory.Create(typeId), p.Name, p.Nickname, p.Description, access);
        }
        return p.DataType switch
        {
            "Generic" => manager.AddGenericParameter(p.Name, p.Nickname, p.Description, access),
            "Integer" => manager.AddIntegerParameter(p.Name, p.Nickname, p.Description, access),
            "Number" or "NumberTree" => manager.AddNumberParameter(p.Name, p.Nickname, p.Description, access),
            "Boolean" => manager.AddBooleanParameter(p.Name, p.Nickname, p.Description, access),
            "Brep" => manager.AddBrepParameter(p.Name, p.Nickname, p.Description, access),
            "Surface" => manager.AddSurfaceParameter(p.Name, p.Nickname, p.Description, access),
            _ => manager.AddTextParameter(p.Name, p.Nickname, p.Description, access),
        };
    }

    private static int RegisterContractOutput(GH_OutputParamManager manager, ParameterContract p)
    {
        var access = EawContractRuntime.Access(p.Access);
        if (p.DataType == "Goo")
        {
            if (p.AcceptedGooTypeIds is { Count: > 1 })
                return manager.AddGenericParameter(p.Name, p.Nickname, p.Description, access);
            var typeId = p.GooTypeId ?? p.AcceptedGooTypeIds?.FirstOrDefault()
                ?? throw new InvalidOperationException($"Goo parameter {p.Name} has no canonical type ID.");
            return manager.AddParameter(EawParameterFactory.Create(typeId), p.Name, p.Nickname, p.Description, access);
        }
        return p.DataType switch
        {
            "Generic" => manager.AddGenericParameter(p.Name, p.Nickname, p.Description, access),
            "Integer" => manager.AddIntegerParameter(p.Name, p.Nickname, p.Description, access),
            "Number" or "NumberTree" => manager.AddNumberParameter(p.Name, p.Nickname, p.Description, access),
            "Boolean" => manager.AddBooleanParameter(p.Name, p.Nickname, p.Description, access),
            "Brep" => manager.AddBrepParameter(p.Name, p.Nickname, p.Description, access),
            "Surface" => manager.AddSurfaceParameter(p.Name, p.Nickname, p.Description, access),
            _ => manager.AddTextParameter(p.Name, p.Nickname, p.Description, access),
        };
    }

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
