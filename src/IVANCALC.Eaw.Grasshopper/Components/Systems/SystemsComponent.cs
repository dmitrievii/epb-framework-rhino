using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;

using IVANCALC.Eaw.Grasshopper.Runtime.Diagnostics;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>
/// Phase 7.22 Stage-D canonical production technical-systems collector.
/// Preset references and manually assembled subsystem objects converge to the same typed
/// EawBuildingSystems contract; zone/use binding is deliberately deferred to EPB Model.
/// </summary>
public sealed class SystemsComponent : GH_Component
{
    public SystemsComponent() : base(
        "Systems", "Systems",
        "Canonical Stage-D systems collector. Each main subsystem is either an explicit Not Installed state, a source-registered preset reference, or a manually assembled typed subsystem. Preset binding to zones/use occurs in EPB Model; ventilation demand is owned by Indoor Conditions, not by Systems.",
        "EAW", UiNormalization.SystemsPanel) { }

    public override Guid ComponentGuid => new("46e822b0-b052-59c6-9c10-948f44e4dc6d");
    public override GH_Exposure Exposure => GH_Exposure.quarternary; // Expert systems assembler; standard task authoring is Zone Manager.

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("Heating", "Heating", "Heating preset reference, EawHeatingSystem, or explicit NOT_INSTALLED.", GH_ParamAccess.item);
        p.AddGenericParameter("Cooling", "Cooling", "Cooling preset reference, EawCoolingSystem, or explicit NOT_INSTALLED.", GH_ParamAccess.item);
        p.AddGenericParameter("Ventilation", "Ventilation", "Ventilation preset reference, EawRltSystem/EawVentilation, or explicit NOT_INSTALLED. Required airflow remains an Indoor Conditions property.", GH_ParamAccess.item);
        p.AddGenericParameter("DHW", "DHW", "DHW preset reference, EawDhwSystem, or explicit NOT_INSTALLED. SHARED_HEATING_GENERATOR reuses the explicitly resolved Heating generator; no standalone DHW generator is inferred.", GH_ParamAccess.item);
        p.AddGenericParameter("Solar Thermal", "Solar Thermal", "Optional typed Solar Thermal subsystem(s).", GH_ParamAccess.list);
        p.AddGenericParameter("Photovoltaic", "Photovoltaic", "Optional typed Photovoltaic subsystem(s).", GH_ParamAccess.list);
        for (var i = 0; i < 6; i++) p[i].Optional = true;
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Systems", "Systems", "Canonical EawBuildingSystems contract.", GH_ParamAccess.item);
        p.AddGenericParameter("Diagnostics", "Diagnostics", "Stage-D system authoring diagnostics and provenance.", GH_ParamAccess.item);
    }

    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document, this, 0, "Heating", new[]
        {
            V("Not installed", "NOT_INSTALLED", false),
            V(SystemPresetCatalog.DisplayName("DISTRICT_HEATING"), "DISTRICT_HEATING", true),
            V(SystemPresetCatalog.DisplayName("DIRECT_ELECTRIC"), "DIRECT_ELECTRIC"),
            V(SystemPresetCatalog.DisplayName("AIR_WATER_HEAT_PUMP"), "AIR_WATER_HEAT_PUMP"),
            V(SystemPresetCatalog.DisplayName("GROUNDWATER_HEAT_PUMP"), "GROUNDWATER_HEAT_PUMP"),
            V(SystemPresetCatalog.DisplayName("GAS_HEAT_PUMP"), "GAS_HEAT_PUMP"),
            V("Gas condensing boiler", "GAS_CONDENSING_BOILER"),
            V("Gas standard boiler", "GAS_STANDARD_BOILER"),
            V("Gas low-temperature boiler", "GAS_LOW_TEMPERATURE_BOILER"),
            V("Gas combination boiler", "GAS_COMBINATION_BOILER"),
            V("Oil condensing boiler", "OIL_CONDENSING_BOILER"),
            V("Oil standard boiler", "OIL_STANDARD_BOILER"),
            V("Oil low-temperature boiler", "OIL_LOW_TEMPERATURE_BOILER"),
            V("Log-wood boiler", "LOG_WOOD_BOILER"),
            V("Pellet boiler", "PELLET_BOILER"),
            V("Pellet condensing boiler", "PELLET_CONDENSING_BOILER"),
            V("Wood-chip boiler", "WOOD_CHIP_BOILER"),
        });
        EawCanvasControlFactory.ScheduleValueList(document, this, 1, "Cooling", new[]
        {
            V("Not installed", "NOT_INSTALLED", false),
            V(SystemPresetCatalog.DisplayName("AIR_COOLED_ROOM_COMPRESSION"), "AIR_COOLED_ROOM_COMPRESSION"),
            V(SystemPresetCatalog.DisplayName("WATER_COOLED_CENTRAL_COMPRESSION"), "WATER_COOLED_CENTRAL_COMPRESSION", true),
            V(SystemPresetCatalog.DisplayName("RLT_PLUS_FANCOIL_COMPRESSION"), "RLT_PLUS_FANCOIL_COMPRESSION"),
            V(SystemPresetCatalog.DisplayName("ABSORPTION_ACTIVATED_SLAB"), "ABSORPTION_ACTIVATED_SLAB"),
            V(SystemPresetCatalog.DisplayName("DISTRICT_COOLING"), "DISTRICT_COOLING"),
        });
        EawCanvasControlFactory.ScheduleValueList(document, this, 2, "Ventilation", new[]
        {
            V("Not installed", "NOT_INSTALLED", false),
            V(SystemPresetCatalog.DisplayName("NATURAL"), "NATURAL", true),
            V(SystemPresetCatalog.DisplayName("MECHANICAL_AIR_RENEWAL"), "MECHANICAL_AIR_RENEWAL"),
            V(SystemPresetCatalog.DisplayName("MECHANICAL_AIR_RENEWAL_NO_HR"), "MECHANICAL_AIR_RENEWAL_NO_HR"),
        });
        EawCanvasControlFactory.ScheduleValueList(document, this, 3, "DHW", new[]
        {
            V("Not installed", "NOT_INSTALLED", false),
            V(SystemPresetCatalog.DisplayName("SHARED_HEATING_GENERATOR"), "SHARED_HEATING_GENERATOR", true),
        });
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();

        var heating = ResolveHeating(Unwrap(EawDataAccess.Object(da, 0)), diagnostics);
        var cooling = ResolveCooling(Unwrap(EawDataAccess.Object(da, 1)), diagnostics);
        var ventilation = ResolveVentilation(Unwrap(EawDataAccess.Object(da, 2)), diagnostics);
        var dhw = ResolveDhw(Unwrap(EawDataAccess.Object(da, 3)), diagnostics);
        var solar = EawDataAccess.ContractList<EawSolarThermalSystem>(da, 4);
        var pv = EawDataAccess.ContractList<EawPhotovoltaicSystem>(da, 5);

        foreach (var item in solar.Cast<EawContractValue>().Concat(pv))
            if (item.IsPlaceholder)
                diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.SystemAuthoringRenewablePlaceholder, $"Connected renewable object '{item.ContractTypeId}' is a placeholder."));

        if (heating.Custom?.Data?.Dhw is not null)
            diagnostics.Add(EawDiagnosticsFactory.Error(
                DiagnosticCodes.EmbeddedDhwRejected,
                "The connected custom Heating object still embeds a legacy DHW subsystem. Stage D requires Heating and DHW to be independently owned; use the legacy collector for old files or rebuild DHW as a separate subsystem."));

        var selections = new EawSystemsSelectionSet(heating.Selection, cooling.Selection, ventilation.Selection, dhw.Selection);
        diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.SystemAuthoringServicesResolved, $"Heating={Describe(heating.Selection)}; Cooling={Describe(cooling.Selection)}; Ventilation={Describe(ventilation.Selection)}; DHW={Describe(dhw.Selection)}."));
        diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.SystemAuthoringAirflowOwnedByUse, "Ventilation requirement/required airflow is not authored by Systems. Preset mechanical airflow is materialized later from the assigned Indoor Conditions/use profile and Building Model volume."));
        diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.SystemAuthoringCarrierOwnedByGenerator, "Energy carrier is owned by the selected/custom generator technology; the canonical Systems component exposes no independent carrier input."));
        if (dhw.Selection.Mode == EawSubsystemAuthoringMode.NotInstalled)
            diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.SystemAuthoringDhwNotInstalled, "Independent DHW is explicitly NOT_INSTALLED. No null/empty value is interpreted as an installed service."));

        var invalid = diagnostics.Any(x => string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase));
        var output = new EawBuildingSystems(
            $"Stage D Systems: H={Describe(heating.Selection)}; C={Describe(cooling.Selection)}; V={Describe(ventilation.Selection)}; DHW={Describe(dhw.Selection)}; SolarThermal={solar.Count}; PV={pv.Count}",
            EawFingerprint.Of(new
            {
                selections,
                Heating = heating.Custom?.ValueFingerprint,
                Cooling = cooling.Custom?.ValueFingerprint,
                VentilationRlt = ventilation.Rlt?.ValueFingerprint,
                VentilationCore = ventilation.Core?.ValueFingerprint,
                Dhw = dhw.Custom?.ValueFingerprint,
                Solar = solar.Select(x => x.ValueFingerprint).ToArray(),
                Pv = pv.Select(x => x.ValueFingerprint).ToArray(),
            }),
            invalid)
        {
            Heating = heating.Custom is null ? Array.Empty<EawHeatingSystem>() : new[] { heating.Custom },
            Cooling = cooling.Custom is null ? Array.Empty<EawCoolingSystem>() : new[] { cooling.Custom },
            Ventilation = ventilation.Core is null ? Array.Empty<EawVentilation>() : new[] { ventilation.Core },
            Rlt = ventilation.Rlt is null ? Array.Empty<EawRltSystem>() : new[] { ventilation.Rlt },
            Dhw = dhw.Custom is null ? Array.Empty<EawDhwSystem>() : new[] { dhw.Custom },
            SolarThermal = solar,
            Photovoltaic = pv,
            TechnicalSystemSelections = selections,
        };

        da.SetData(0, new EawBuildingSystemsGoo(output));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("Systems", diagnostics)));
        if (invalid)
            AddRuntimeMessage(GH_RuntimeMessageLevel.Error, "Systems is fail-closed. Inspect Diagnostics.");
    }

    private static (EawSubsystemSelection Selection, EawHeatingSystem? Custom) ResolveHeating(object? raw, List<EawDiagnosticEntry> diagnostics)
    {
        if (raw is null) return (new EawSubsystemSelection("Heating", EawSubsystemAuthoringMode.PresetReference, "DISTRICT_HEATING", null, null, "UNCONNECTED_DEFAULT_PRESET"), null);
        if (raw is EawHeatingSystem custom)
        {
            ValidateCustom(custom, "Heating", diagnostics);
            return (Custom("Heating", custom), custom);
        }
        return (PresetOrNotInstalled("Heating", raw, SystemPresetCatalog.HeatingIds, diagnostics), null);
    }

    private static (EawSubsystemSelection Selection, EawCoolingSystem? Custom) ResolveCooling(object? raw, List<EawDiagnosticEntry> diagnostics)
    {
        if (raw is null) return (new EawSubsystemSelection("Cooling", EawSubsystemAuthoringMode.PresetReference, "WATER_COOLED_CENTRAL_COMPRESSION", null, null, "UNCONNECTED_DEFAULT_PRESET"), null);
        if (raw is EawCoolingSystem custom)
        {
            ValidateCustom(custom, "Cooling", diagnostics);
            return (Custom("Cooling", custom), custom);
        }
        return (PresetOrNotInstalled("Cooling", raw, SystemPresetCatalog.CoolingIds, diagnostics), null);
    }

    private static (EawSubsystemSelection Selection, EawRltSystem? Rlt, EawVentilation? Core) ResolveVentilation(object? raw, List<EawDiagnosticEntry> diagnostics)
    {
        if (raw is null) return (new EawSubsystemSelection("Ventilation", EawSubsystemAuthoringMode.PresetReference, "NATURAL", null, null, "UNCONNECTED_DEFAULT_PRESET"), null, null);
        if (raw is EawRltSystem rlt)
        {
            ValidateCustom(rlt, "Ventilation", diagnostics);
            return (Custom("Ventilation", rlt), rlt, null);
        }
        if (raw is EawVentilation core)
        {
            ValidateCustom(core, "Ventilation", diagnostics);
            return (Custom("Ventilation", core), null, core);
        }
        return (PresetOrNotInstalled("Ventilation", raw, SystemPresetCatalog.VentilationIds, diagnostics), null, null);
    }

    private static (EawSubsystemSelection Selection, EawDhwSystem? Custom) ResolveDhw(object? raw, List<EawDiagnosticEntry> diagnostics)
    {
        if (raw is null) return (new EawSubsystemSelection("DHW", EawSubsystemAuthoringMode.PresetReference, "SHARED_HEATING_GENERATOR", null, null, "UNCONNECTED_DEFAULT_PRESET"), null);
        if (raw is EawDhwSystem custom)
        {
            ValidateCustom(custom, "DHW", diagnostics);
            return (Custom("DHW", custom), custom);
        }
        var token = Token(raw);
        if (SystemPresetCatalog.IsNotInstalled(token)) return (NotInstalled("DHW", "EXPLICIT_NOT_INSTALLED"), null);
        if (SystemPresetCatalog.DhwIds.Contains(token))
            return (new EawSubsystemSelection("DHW", EawSubsystemAuthoringMode.PresetReference, token, null, null, "STAGE_D_SOURCE_REGISTERED_PRESET_REFERENCE"), null);
        diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.SystemAuthoringDhwPresetUnknown, $"Unknown DHW preset/reference '{token}'. Use SHARED_HEATING_GENERATOR, a typed custom EawDhwSystem, or NOT_INSTALLED."));
        return (NotInstalled("DHW", "INVALID_PRESET_FAIL_CLOSED"), null);
    }

    private static EawSubsystemSelection PresetOrNotInstalled(string service, object raw, IReadOnlySet<string> allowed, List<EawDiagnosticEntry> diagnostics)
    {
        var token = Token(raw);
        if (SystemPresetCatalog.IsNotInstalled(token)) return NotInstalled(service, "EXPLICIT_NOT_INSTALLED");
        if (allowed.Contains(token))
            return new EawSubsystemSelection(service, EawSubsystemAuthoringMode.PresetReference, token, null, null, "STAGE_D_SOURCE_REGISTERED_PRESET_REFERENCE");
        diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.SystemAuthoringPresetUnknown, $"Unknown {service} preset/reference '{token}'. Use a listed preset, a typed custom subsystem, or NOT_INSTALLED."));
        return NotInstalled(service, "INVALID_REFERENCE_FAIL_CLOSED");
    }

    private static void ValidateCustom(EawContractValue value, string service, List<EawDiagnosticEntry> diagnostics)
    {
        if (value.IsPlaceholder)
            diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.SystemAuthoringCustomPlaceholder, $"Custom {service} object '{value.ContractTypeId}' is a placeholder."));
        else
            diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.SystemAuthoringCustomAccepted, $"Custom {service} subsystem accepted as typed contract '{value.ContractTypeId}', fingerprint={value.ValueFingerprint}."));
    }

    private static EawSubsystemSelection Custom(string service, EawContractValue value) =>
        new(service, EawSubsystemAuthoringMode.Custom, null, value.ContractTypeId, value.ValueFingerprint, "STAGE_D_CUSTOM_TYPED_SUBSYSTEM");

    private static EawSubsystemSelection NotInstalled(string service, string source) =>
        new(service, EawSubsystemAuthoringMode.NotInstalled, null, null, null, source);

    private static string Token(object raw)
    {
        if (raw is string text) return SystemPresetCatalog.Normalize(text);
        throw new ArgumentException($"Subsystem input must be a preset text reference or typed EAW subsystem, not '{raw.GetType().FullName}'.");
    }

    private static string Describe(EawSubsystemSelection x) => x.Mode switch
    {
        EawSubsystemAuthoringMode.NotInstalled => "NOT_INSTALLED",
        EawSubsystemAuthoringMode.PresetReference => $"PRESET:{x.PresetId}",
        EawSubsystemAuthoringMode.Custom => $"CUSTOM:{x.CustomContractTypeId}",
        _ => x.Mode.ToString(),
    };

    private static object? Unwrap(object? value)
    {
        object? current = value;
        for (var i = 0; i < 5 && current is not null; i++)
        {
            if (current is IEawContractGoo contractGoo) return contractGoo.ContractValue;
            if (current is IGH_Goo goo)
            {
                var next = goo.ScriptVariable();
                if (next is not null && !ReferenceEquals(next, current)) { current = next; continue; }
            }
            break;
        }
        return current;
    }

    private static EawValueListItemSpec V(string label, string token, bool selected = false) =>
        new(label, $"\"{token}\"", selected);
}
