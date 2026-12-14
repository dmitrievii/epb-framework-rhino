using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
namespace IVANCALC.Eaw.Orchestration;
/// <summary>Comparison policies only. Inheritance uses the explicitly installed common thermal rating at its declared rating point; equivalent cross-family rating-point authority remains open.</summary>
public enum H5050HeatPumpRatingPolicy { ComparativeBuildingSizing, InheritDeclaredNominalThermalRating }
/// <summary>Explicit air/water reference rating at the Table 43 nominal point; comparative only.
/// Never selected from validation outputs or increased automatically on an interval failure.</summary>
public sealed record H5050DeclaredReferenceHeatPumpRating(double NominalThermalKilowatts,string SourceId)
{
    public H5050DeclaredReferenceHeatPumpRating Validate()
    {
        if(!double.IsFinite(NominalThermalKilowatts)||NominalThermalKilowatts<=0||NominalThermalKilowatts>400||string.IsNullOrWhiteSpace(SourceId))
            throw new InvalidOperationException("REF11N: positive declared reference HP rating <=400 kW and rating-point provenance required.");
        return this;
    }
}
/// <summary>Explicit comparison benchmark. Independently materializes the allowable plant; not a statutory result.</summary>
public sealed record H5050ReferenceComparisonMethod(H5050AllowableHwbDiagnostic.DesignBenchmark Benchmark,string SourceId,H5056ComparisonClimateClasses? ClimateClasses=null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public H5050HeatPumpRatingPolicy HeatPumpRatingPolicy {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public bool RetainPrintedReferenceHeatingFraction {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050DeclaredReferenceHeatPumpRating? DeclaredReferenceHeatPumpRating {get;init;}
    public static bool IsMixed(H5056HeatingDhwPreset preset) => H5056ActualReferenceMethod.IsRoom(preset);
    public static bool IsHeatPumpReference(H5056HeatingDhwPreset preset) => H5056ActualReferenceMethod.IsElectricalHeatPump(preset) || H5056ActualReferenceMethod.IsInfrared(preset);
    public static bool NeedsClimateClasses(H5056HeatingDhwPreset preset) => IsMixed(preset) || IsHeatPumpReference(preset);
    public static H5056HeatingDhwPreset Seed(H5056HeatingDhwPreset preset) => IsHeatPumpReference(preset)?H5056HeatingDhwPreset.EfhGroundwaterHeatPump: H5056ActualReferenceMethod.IsTertiary(preset)?H5056HeatingDhwPreset.MfhDistrictHeating:
        H5056HeatingDhwCatalog.Metadata(preset).Features.HasFlag(H5056SystemFeature.SolarThermal)?H5056HeatingDhwPreset.EfhPelletLowTemperature70_55:preset;
    public static bool Supports(H5056HeatingDhwPreset preset) => NeedsClimateClasses(preset) || H5056ActualReferenceMethod.IsGasAbsorption(preset) || H5056ActualReferenceMethod.IsTertiary(preset) ||
        H5056HeatingDhwCatalog.Metadata(preset).Features.HasFlag(H5056SystemFeature.SolarThermal) || H5056HeatingGenerationCatalog.SupportsOibReferenceCoefficients(preset) ||
        (H5056HeatingGenerationCatalog.TryResolve(preset,out var row) && row.Route==H5056HeatingGenerationRoute.CombinedDistrictSecondary);
    public static bool NeedsClimateClasses(H5056HeatingDhwDefinition d) => d.GeneratorClassification is null && NeedsClimateClasses(d.Preset);
    internal void Validate(EawCalculationRequest request)
    {
        if(string.IsNullOrWhiteSpace(SourceId) || !Enum.IsDefined(Benchmark) || request.ActualReferenceMethod is not null || request.ClimateBasis!=ClimateBasis.Reference ||
           request.Project.UseZones.Count!=1 || request.HeatingDhwDefinitions.Count!=1 || !(H5056ActualReferenceMethod.IsPhysicalActualPlant(request.HeatingDhwDefinitions.Single()) || Supports(request.HeatingDhwDefinitions.Single().Preset)) ||
           request.MonthlyEnergyNeedOverride is not null || request.ActivateNativeEn48InNationalCalculate || request.PhotovoltaicDefinitions.Count!=0 || request.CoolingDefinitions.Count!=0 ||
           request.HeatingDhwDefinitions.Any(d=>!H5056ActualReferenceMethod.IsPhysicalActualPlant(d) && (d.GeneratorClassification is not null || d.NativeGeneratorIdentity is not null || d.Overrides is not null || (d.DhwTopology is not null && d.Preset!=H5056HeatingDhwPreset.NwgDistrictHeating60_35) || d.ActualDhwServiceRating is not null || d.StorageTopology.Count!=0 || d.SurfaceHeatingEnvelopeAssociations.Count!=0 || (d.HeatingDistributionAuthoring is not null && d.Preset!=H5056HeatingDhwPreset.NwgDistrictHeating60_35) || d.HeatingEmissionAuthoring is not null || d.HeatingStorageAuthoring is not null)))
            throw new InvalidOperationException("REF7B: independent reference comparison requires a supported single-zone catalog plant and explicit benchmark.");
        if(H5056ActualReferenceMethod.IsPhysicalHeatPump(request.HeatingDhwDefinitions.Single()) && (!RetainPrintedReferenceHeatingFraction || request.RltDefinitions.Count!=0 || request.Project.VentilationDefinitions.Any(x=>x.Mode!=VentilationMode.Natural))) throw new InvalidOperationException("REF7L allowable heat pump candidate requires explicit printed heating fraction policy and natural ventilation.");
        if(request.HeatingDhwDefinitions.Single().PhysicalHeatPumpServices?.EffectiveBackup is {CompareAgainstMonovalentReference:false})
            throw new InvalidOperationException("REF7O: bivalent reference authority unresolved; explicit monovalent comparative reference choice required.");
        if(RetainPrintedReferenceHeatingFraction && !H5056ActualReferenceMethod.IsPhysicalActualPlant(request.HeatingDhwDefinitions.Single())) throw new InvalidOperationException("Printed reference fraction option requires a physical comparison plant.");
        if(NeedsClimateClasses(request.HeatingDhwDefinitions.Single())!=(ClimateClasses is not null)) throw new InvalidOperationException("REF7C: explicit reference climate input required only on HP or mixed benchmark routes.");
        if(H5056ActualReferenceMethod.IsPhysicalActualPlant(request.HeatingDhwDefinitions.Single()) &&
            request.Project.RegulatoryContext.BuildingCategory!=BuildingCategory.SingleFamilyHouse)
            throw new InvalidOperationException("REF7G: physical boiler allowable comparison is currently EFH only.");
        if(!Enum.IsDefined(HeatPumpRatingPolicy) || HeatPumpRatingPolicy!=H5050HeatPumpRatingPolicy.ComparativeBuildingSizing && !H5056ActualReferenceMethod.IsPhysicalHeatPump(request.HeatingDhwDefinitions.Single()))
            throw new InvalidOperationException("REF7N: installed-rating inheritance requires a declared physical HP.");
        if(DeclaredReferenceHeatPumpRating is {} declared)
        {
            declared.Validate();
            if(!IsHeatPumpReference(request.HeatingDhwDefinitions.Single().Preset)||H5056ActualReferenceMethod.IsPhysicalActualPlant(request.HeatingDhwDefinitions.Single())||HeatPumpRatingPolicy!=H5050HeatPumpRatingPolicy.ComparativeBuildingSizing)
                throw new InvalidOperationException("REF11N: explicit reference rating is exclusive to the catalog reference HP route.");
        }
        ClimateClasses?.RequireBasis(ClimateBasis.Reference);
        ClimateClasses?.CopyHours();
    }
    internal H5050MaximumReferenceDiagnostic.Receipt Calculate(EawOrchestrationResult run)
    {
        var installed=run.Request.HeatingDhwDefinitions.Single();
        var preset=installed.Preset;
        if(H5056ActualReferenceMethod.IsPhysicalHeatPump(installed))
            throw new InvalidOperationException("REF7L: HP allowable calculation requires independent building basis, not installed plant.");
        if(H5056ActualReferenceMethod.IsPhysicalActualPlant(installed))
        {
            var physical=H5050MaximumReferenceDiagnostic.Calculate(run,"b9a-stop-01-ledger",true,Benchmark,RetainPrintedReferenceHeatingFraction);
            if(physical.StatutoryAdmission || physical.Scenario.IsComplete) throw new InvalidOperationException("REF7G physical reference admission leak.");
            return physical;
        }
        if(IsMixed(preset))
        {
            var conventional=H5050MaximumReferenceDiagnostic.Calculate(run,"b12k-room-conventional",true,Benchmark,false);
            var hp=H5050MaximumReferenceDiagnostic.Calculate(run,"b12k-room-hp",true,Benchmark,true,null,H5056GeneratorSinkPolicy.LegacyMonthlyCircuit,true);
            var cz=conventional.Heating.Zones.Single();
            var intervals=MixedReference.Calculate(hp,ClimateClasses!);
            var heat=Enumerable.Range(0,12).Select(i=>cz.FinalBalance!.HeatingComponentKilowattHours[i]+cz.Ledger.AuxiliaryEnergyHeating[i]).ToArray();
            var water=Enumerable.Range(0,12).Select(i=>intervals.Months[i].Drive+cz.Ledger.AuxiliaryEnergyDhw[i]).ToArray();
            if(conventional.StatutoryAdmission || hp.StatutoryAdmission || conventional.Scenario.IsComplete || hp.Scenario.IsComplete) throw new InvalidOperationException("Mixed comparison admission leak.");
            return conventional with {ComparisonClimateSourceId=ClimateClasses!.SourceId,MixedServiceComparison=new H5050MixedServiceComparison(hp,intervals,heat,water)};
        }
        if(IsHeatPumpReference(preset))
        {
            var hp=H5050MaximumReferenceDiagnostic.Calculate(run,"b11e-air-water-cross-class",true,Benchmark,true,null,H5056GeneratorSinkPolicy.LegacyMonthlyCircuit,true,comparisonClasses:ClimateClasses,declaredReferenceRating:DeclaredReferenceHeatPumpRating);
            if(hp.StatutoryAdmission || hp.Scenario.IsComplete) throw new InvalidOperationException("HP comparison admission leak.");
            return hp;
        }
        var gas=H5056ActualReferenceMethod.IsGasAbsorption(preset);
        var office=run.EffectiveProject.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding;
        var mode=gas?"b12i-gas-reference-direct":office?"b9a-stop-01-nwg-real-gamma":"b9a-stop-01-ledger";
        var result=H5050MaximumReferenceDiagnostic.Calculate(run,mode,true,Benchmark,gas,declaredSharedGasRating:gas,declaredActualOfficeVentilation:office);
        if(result.StatutoryAdmission || result.Scenario.IsComplete) throw new InvalidOperationException("REF7B reference comparison admission leak.");
        return result;
    }
}
