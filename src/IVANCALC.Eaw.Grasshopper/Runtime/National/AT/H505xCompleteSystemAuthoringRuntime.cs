using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5057_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Phase 7.23.4: retain the complete typed H505x authoring payload beside canonical topology.</summary>
public static class H505xCompleteSystemAuthoringRuntime
{
    private const string SourceId = "STAGE-G/H505X-COMPLETE-SYSTEM-AUTHORING/7.23.4";

    public static EawH505xCompleteSystemAuthoringModel Resolve(
        EawBuildingSystems systems,
        EawTechnicalSystemProductionResolution canonical)
    {
        ArgumentNullException.ThrowIfNull(systems);
        ArgumentNullException.ThrowIfNull(canonical);

        var heating = systems.Heating.Where(x => !x.IsPlaceholder && x.Data is not null).Select(x => x.Data!).ToArray();
        // Local monthly ventilation retains physical data on Systems, not a second H5057 payload.
        var rlt = systems.Rlt.Where(x => !x.IsPlaceholder && x.Data is not null && !LocalFanOwnership.IsLocal(x.Data)).Select(x => x.Data!).ToArray();
        var cooling = systems.Cooling.Where(x => !x.IsPlaceholder && x.Data is not null).Select(x => x.Data!).ToArray();
        var bindings = new List<EawH505xCanonicalAuthoringBinding>();

        foreach (var data in heating)
            Bind("H5056", data.ZoneIds.Select(x => x.Value), Fingerprint(data), EawTechnicalService.SpaceHeating | EawTechnicalService.DomesticHotWater);
        foreach (var data in cooling)
            Bind("H5058", data.ZoneIds.Select(x => x.Value), Fingerprint(data), EawTechnicalService.SpaceCooling | EawTechnicalService.AirCooling);
        foreach (var data in rlt)
            Bind("H5057", data.ZoneIds.Select(x => x.Value), Fingerprint(data), EawTechnicalService.Ventilation | EawTechnicalService.AirHeating | EawTechnicalService.AirCooling);

        return new EawH505xCompleteSystemAuthoringModel(
            EawH505xCompleteSystemAuthoringModel.CurrentSchemaVersion,
            heating, rlt, BindRltDefinitions(systems), cooling,
            bindings.DistinctBy(x => (x.CanonicalNodeId, x.ProviderFamily, x.PayloadFingerprint)).OrderBy(x => x.CanonicalNodeId, StringComparer.Ordinal).ToArray(),
            SourceId)
        {
            DhwSystems = systems.Dhw.Where(x => !x.IsPlaceholder && x.Data is not null).Select(x => x.Data!).ToArray(),
            LightingDefinitions = systems.Lighting.Where(x => !x.IsPlaceholder && x.Definition is not null).Select(x => x.Definition!).ToArray(),
            H5059BindingAttached = true,
        };

        void Bind(string family, IEnumerable<string> zoneIds, string fingerprint, EawTechnicalService services)
        {
            var zones = zoneIds.Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            var zoneSet = zones.ToHashSet(StringComparer.Ordinal);
            var ownership = canonical.ZoneServices.Where(x => zoneSet.Contains(x.ZoneId.Value) && (x.CanonicalServices & services) != 0).ToArray();
            Add(ownership.SelectMany(x => x.EmissionIds), "Emission");
            Add(ownership.SelectMany(x => x.CircuitIds), "Circuit");
            Add(ownership.SelectMany(x => x.StorageUnitIds), "Storage");
            Add(ownership.SelectMany(x => x.GeneratorUnitIds), "Generator");
            Add(ownership.SelectMany(x => x.PlantIds), "Plant");

            // H5057 7.23.3 ownership can be circuit-only. Bind those canonical air circuits explicitly.
            if (family == "H5057")
            {
                var ventilationIds = systems.Ventilation.Where(x => !x.IsPlaceholder && x.CoreVentilation is not null && x.CoreVentilation.ZoneIds.Any(z => zoneSet.Contains(z.Value)))
                    .Select(x => x.CoreVentilation!.Id.Value).ToHashSet(StringComparer.Ordinal);
                Add(canonical.CanonicalModel.Circuits.Where(x => (x.Services & EawTechnicalService.Ventilation) != 0 && x.ScopeReferenceId is not null && ventilationIds.Contains(x.ScopeReferenceId)).Select(x => x.Id), "Circuit");
            }

            void Add(IEnumerable<string> ids, string role)
            {
                foreach (var id in ids.Distinct(StringComparer.Ordinal))
                    bindings.Add(new EawH505xCanonicalAuthoringBinding(id, role, family, fingerprint, zones, SourceId));
            }
        }
    }

    private static IReadOnlyList<H5057RltDefinition> BindRltDefinitions(EawBuildingSystems systems)
    {
        var ventilation=systems.Ventilation.Where(x=>!x.IsPlaceholder && x.CoreVentilation is not null).Select(x=>x.CoreVentilation!).ToArray();
        return systems.Rlt.Where(x=>!x.IsPlaceholder && x.Data is not null).SelectMany(system =>
        {
            var data=system.Data!;
            return VentilationSourceBinding.Bind(data,ventilation).Where(branch=>!LocalFanOwnership.ExcludesIndependentRlt(data,branch.Ventilation)).Select(branch=>ResidentialFanBinding.Apply(data,branch.Ventilation,new H5057RltDefinition(
                branch.Ventilation.Id,data.SystemKind,data.Conditioning,$"{SourceId}; {data.PresetId}",
                MaximumVolumeFlowCubicMetresPerHour:branch.DesignFlow,
                SupplySpecificFanPowerWattsPerCubicMetrePerSecond:data.SupplySpecificFanPower,
                ExtractSpecificFanPowerWattsPerCubicMetrePerSecond:data.ExtractSpecificFanPower,
                SupplyPressureRisePascal:data.SupplyPressureRisePascal,ExtractPressureRisePascal:data.ExtractPressureRisePascal,
                SupplyFanEfficiency:data.SupplyFanEfficiency,ExtractFanEfficiency:data.ExtractFanEfficiency,
                HeatingSupplyTemperatureLimitCelsius:data.HeatingSupplyTemperatureLimitCelsius ?? 35.0,
                CoolingSupplyTemperatureLimitCelsius:data.CoolingSupplyTemperatureLimitCelsius ?? 17.0,
                SourceInputsClosed:data.SourceInputsClosed,SourceNote:data.SourceNote,Humidifier:data.Humidifier,
                HeatRecoveryKind:data.HeatRecoveryKind,HeatRecoveryFraction:data.HeatRecoveryFraction,MoistureRecoveryFraction:data.MoistureRecoveryFraction,
                GroundHeatExchangerHeatingEfficiency:data.GroundHeatExchangerEfficiencyHeating,GroundHeatExchangerCoolingEfficiency:data.GroundHeatExchangerEfficiencyCooling,
                SfpUsageClass:H5057SfpUsageClass.NonResidentialUpTo15000SquareMetres,UseNormativeDefaultSfp:data.UseNormativeDefaultSfp)
                { AirHeating=data.AirHeating,FrostProtection=data.FrostProtection }));
        }).ToArray();
    }

    private static string Fingerprint(object payload) => EawFingerprint.Of(payload);
}
