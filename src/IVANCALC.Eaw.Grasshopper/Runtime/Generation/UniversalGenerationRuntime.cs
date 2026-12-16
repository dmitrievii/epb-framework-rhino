using Dispatch = IVANCALC.Eaw.Core.TechnicalSystems.EawGeneratorDispatch;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Stage-G authoring-only immutable generator topology. No late static derivation in Calculate.</summary>
public static class UniversalGenerationRuntime
{
    public static EawUniversalGenerationPlant Resolve(EawHeatGeneratorData source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var bivalent = source.Secondary is not null;
        var primary = source.Primary ?? source;
        // Persisted machine identities outrank local compatibility slots.
        // A plant identifier never substitutes for either unit in a pair.
        var primaryId=string.IsNullOrWhiteSpace(primary.PhysicalOwnerId)?"G1":primary.PhysicalOwnerId;
        var secondaryId=string.IsNullOrWhiteSpace(source.Secondary?.PhysicalOwnerId)?"G2":source.Secondary!.PhysicalOwnerId!;
        var list = new List<EawUniversalGenerator> { Convert(primaryId, primary) };
        if (bivalent) list.Add(Convert(secondaryId, source.Secondary!));
        var mode = bivalent ? source.OperatingMode ?? "" : "Single";
        var control = new EawUniversalGenerationControl(mode, primaryId, bivalent ? secondaryId : null,
            bivalent ? source.BivalencePointCelsius : null,
            bivalent ? source.HeatPumpCutoutTemperatureCelsius : null); // Never infer a cutout from θbiv.
        var plant = new EawUniversalGenerationPlant(Array.AsReadOnly(list.ToArray()), control,
            "Zone Manager / H5056 resolved generator topology (Repair5)");
        Validate(plant);
        return plant;
    }

    public static void Validate(EawUniversalGenerationPlant plant)
    {
        ArgumentNullException.ThrowIfNull(plant);
        if (plant.Generators.Count is < 1 or > 2)
            throw new InvalidOperationException("REPAIR5-GEN-001: expected one or two distinct generators in this implementation.");
        if (plant.Generators.Select(x => x.Id).Distinct(StringComparer.Ordinal).Count() != plant.Generators.Count)
            throw new InvalidOperationException("REPAIR5-GEN-002: generator IDs must be unique.");
        var c=plant.Control;
        Dispatch.RequireMachineRoster(plant.Generators.Select(g=>g.Id),
            c.SecondaryGeneratorId is {} second ? new[]{c.PrimaryGeneratorId,second} : new[]{c.PrimaryGeneratorId});
        if((c.Mode=="Single")!=(c.SecondaryGeneratorId is null))
            throw new InvalidOperationException("REPAIR5-GEN-003: invalid secondary owner for control mode.");
        if (c.Mode is not ("Single" or "Alternative" or "Parallel" or "PartParallel"))
            throw new InvalidOperationException("REPAIR5-GEN-004: unsupported controller mode.");
        if ((c.Mode=="Single") != (plant.Generators.Count==1))
            throw new InvalidOperationException("REPAIR5-GEN-005: single/dual plant topology and controller mode disagree.");
        if (c.Mode!="Single" && (!c.BivalenceOutdoorTemperatureCelsius.HasValue ||
            !double.IsFinite(c.BivalenceOutdoorTemperatureCelsius.Value)))
            throw new InvalidOperationException("REPAIR5-GEN-006: bivalence point must be supplied at Zone Manager.");
        if (c.Mode=="PartParallel" && (c.HeatPumpCutoutOutdoorTemperatureCelsius is not { } cut ||
            !double.IsFinite(cut) || cut>=c.BivalenceOutdoorTemperatureCelsius!.Value))
            throw new InvalidOperationException("REPAIR5-GEN-007: part-parallel requires a distinct HP cutout temperature below the bivalence point.");
        foreach(var g in plant.Generators)
        {
            CheckPositive(g.RatedThermalPowerKilowatts,"rated",g.Id);
            CheckPositive(g.DeclaredAvailablePowerAtDesignPointKilowatts,"available at design point",g.Id);
            CheckPositive(g.AbsoluteThermalPowerLimitKilowatts,"absolute",g.Id);
            if(g.AbsoluteThermalPowerLimitKilowatts is { } max &&
               g.DeclaredAvailablePowerAtDesignPointKilowatts is { } available && available>max+1e-9)
                throw new InvalidOperationException($"REPAIR5-GEN-008: {g.Id} declared power exceeds absolute limit.");
            if(g.ThermodynamicQualityFactor is { } f0 && (!double.IsFinite(f0)||f0<=0||f0>1))
                throw new InvalidOperationException($"REPAIR5-GEN-009: {g.Id} Gütegrad is not in (0,1].");
            if(g.ConversionEfficiency is { } eta && (!double.IsFinite(eta)||eta<=0||eta>1))
                throw new InvalidOperationException($"REPAIR5-GEN-010: {g.Id} conversion efficiency outside (0,1].");
            if(g.MinimumSourceOperatingTemperatureCelsius is { } low && !double.IsFinite(low))
                throw new InvalidOperationException($"REPAIR5-GEN-014: {g.Id} minimum-source temperature must be finite.");
            if(g.MaximumSinkOperatingTemperatureCelsius is { } high && !double.IsFinite(high))
                throw new InvalidOperationException($"REPAIR5-GEN-015: {g.Id} maximum-sink temperature must be finite.");
            if(g.MinimumModulationFraction is { } min && (!double.IsFinite(min)||min<=0||min>1))
                throw new InvalidOperationException($"REPAIR5-GEN-011: {g.Id} min modulation outside (0,1].");
            En15316Part4BoilerContractRuntime.ValidateFrozen(g);
            En15316Part42HeatPumpContractRuntime.ValidateFrozen(g);
        }
        if(!double.IsFinite(c.TemperatureHysteresisKelvin) || c.TemperatureHysteresisKelvin<0 ||
           !double.IsFinite(c.MinimumOnTimeHours) || c.MinimumOnTimeHours<0 ||
           !double.IsFinite(c.MinimumOffTimeHours) || c.MinimumOffTimeHours<0)
            throw new InvalidOperationException("REPAIR5-GEN-012: negative or nonfinite controller hysteresis or dwell time.");
    }

    private static void CheckPositive(double? val,string what,string id)
    {
        if(val.HasValue && (!double.IsFinite(val.Value)||val<=0))
            throw new InvalidOperationException($"REPAIR5-GEN-013: {id} {what} capacity must be finite and positive.");
    }

    private static EawUniversalGenerator Convert(string id,EawHeatGeneratorData source)
    {
        var hp=source.GeneratorKind is H5056GeneratorKind.HeatPump or H5056GeneratorKind.BivalentHeatPump;
        H5056HeatPumpSourceSinkFamily? family=null;
        double? f0=null;
        if(hp)
        {
            if(source.HeatSource is { } text)
            {
                if (text.Contains("OutdoorAir",StringComparison.OrdinalIgnoreCase) || text.Contains("AirToWater",StringComparison.OrdinalIgnoreCase))
                    family=H5056HeatPumpSourceSinkFamily.OutdoorAirToWater;
                else if(text.Contains("Groundwater",StringComparison.OrdinalIgnoreCase) || text.Contains("WaterToWater",StringComparison.OrdinalIgnoreCase))
                    family=H5056HeatPumpSourceSinkFamily.GroundwaterOrSurfaceWaterToWater;
                else if(Enum.TryParse<H5056HeatPumpSourceSinkFamily>(text,true,out var parsed))
                    family=parsed;
            }
            if(source.PresetHint is { } preset && family is null)
            {
                if(preset == H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler ||
                   preset == H5056HeatingDhwPreset.EfhGroundwaterHeatPump)
                    family=H5056HeatPumpTable41.FamilyForPreset(preset);
            }
            f0=source.Overrides.HeatPumpThermodynamicQualityFactor;
            if(f0 is null && family.HasValue && source.YearClassId is { } cls)
            {
                if(Enum.TryParse<H5056HeatPumpConstructionPeriod>(cls,true,out var period))
                    f0=H5056HeatPumpTable41.DefaultThermodynamicQualityFactor(family.Value,period);
                else if(int.TryParse(cls,out var year))
                    f0=H5056HeatPumpTable41.DefaultThermodynamicQualityFactor(family.Value,
                        H5056HeatPumpTable41.PeriodFromConstructionYear(year));
            }
        }
        var eta=source.DeclaredHeatConversionEfficiency;
        if(!hp && eta is null && source.Section18BoilerSelector is { } selector)
            eta=H5056Section18BoilerDefaultCatalog.Resolve(selector).EfficiencyAtFullLoad;
        if(!hp && source.GeneratorKind==H5056GeneratorKind.DirectElectric) eta??=1.0;
        // For a district connection the carrier consumption at the BUILDING IMPORT
        // boundary equals transferred heat; normative exchanger losses live in the
        // H5056 secondary/tertiary subsystem, not in a fabricated generic COP.
        if(!hp && source.GeneratorKind==H5056GeneratorKind.DistrictHeating) eta??=1.0;
        return new(id,source.GeneratorKind,source.EnergyCarrier,
            CanonicalEquipment.GeneratorRating(source),source.MaximumAvailableThermalPowerKilowatts,
            source.AbsoluteThermalPowerLimitKilowatts,source.MinimumContinuousModulationFraction,
            f0,eta,family,source.YearClassId,source.HeatSource,source.HeatSink,
            true,source.CombinedDhw,source.SourceNote)
        {
            MinimumSourceOperatingTemperatureCelsius=source.MinimumSourceOperatingTemperatureCelsius,
            En15316Part4Boiler=source.En15316Part4BoilerAuthoring is null ? null :
                En15316Part4BoilerContractRuntime.Freeze(id,source),
            En15316Part42HeatPump=source.En15316Part42HeatPumpAuthoring is null ? null :
                En15316Part42HeatPumpContractRuntime.Freeze(id,source)
        };
    }
}
