using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Calculation.Ventilation;
using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Normative.At2025;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Canonical outer MONTHLY transaction source/ledger binding for the scoped HF2
/// common district operator. Actual and reference ventilation states use the installed
/// physical plant. No allowable plant is inferred or copied, and no energy input is accepted.</summary>
public static class H5050OrdinaryDistrictProduction
{
    public const string ProfileId="REF18B-HF3-OrdinaryDistrictComparative-v1";
    public sealed record Evidence(H5056OrdinarySharedDistrictSettlement.PhysicalEvidence Physical,H5050EnergyCarrier Carrier)
    {
        public Evidence Freeze()=>this with{Physical=Physical with{Destinations=Array.AsReadOnly(Physical.Destinations.ToArray())}};
    }
    public sealed record StateReceipt(H5050ScenarioKind Scenario,H5056OrdinarySharedDistrictSettlement.Receipt Settlement,H5050ScenarioResult Energy)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public H5058SharedCoolingReceipt? SharedCooling {get;init;}
    }
    private static void Need(bool ok,string detail){if(!ok)throw new InvalidOperationException("REF18B-HF3-HOLD: "+detail);}
    // Existing ordinary shared dispatcher: no new equipment owner, no persisted evidence,
    // and no new solver. Only an unmodified symmetric EFH default can be materialized.
    internal static Evidence? TryMaterializeDefault(EawCalculationRequest r,out string? rejection)
    {
        rejection=null;
        if(r.OrdinaryDistrictEvidence is not null||r.GroupedNwgNetworkEvidence is not null||r.InstalledAirServiceSelection is not null||r.InstalledPhysicalSelection is not null||r.SharedMonthlyPlan is not null||r.IndependentMonthlyPlantGroups is not null||r.InstalledCatalogInputs is not null||r.InstalledT59ApSelection is not null||r.InstalledChpSelection is not null)
        {
            rejection="A separate installed-plant authority is present.";
            return null;
        }
        var p=H5056OrdinarySharedDistrictSettlement.PhysicalEvidence.MaterializeDefault(r.Project,r.HeatingDhwDefinitions,out rejection);
        if(p is null)return null;
        var e=new Evidence(p,H5050EnergyFlowFactory.MapCarrier(H5056EnergyCarrier.DistrictHeat,H5056HeatingDhwPreset.EfhDistrictHeating70_55));
        try{Validate(r with{OrdinaryDistrictEvidence=e});}
        catch(Exception ex) when(ex is InvalidOperationException or ArgumentException){rejection=ex.Message;return null;}
        return e;
    }

    internal static Diagnostic AdmissionDiagnostic(EawCalculationRequest request,string? rejection)
    {
        var receipt=new
        {
            Reason=rejection??"Automatic materialization was not attempted on this calculation route.",
            request.ClimateBasis,
            Category=request.Project.RegulatoryContext.BuildingCategory,
            Assessment=request.Project.RegulatoryContext.AssessmentType,
            Zones=request.Project.UseZones.Select(z=>new
            {
                z.Id, z.UsageProfileId, z.IsHeated, z.IsCooled, z.ConditionedGrossFloorAreaSquareMetres,
                z.ConditionedGrossVolumeCubicMetres, z.ConstructionMassClass, z.ProfileOverrides
            }),
            Heating=request.HeatingDhwDefinitions.Select(d=>new
            {
                d.ZoneId, d.Preset, d.DhwTopology, d.GeneratorClassification,
                d.NativeGeneratorIdentity, d.HeatingDistributionAuthoring, d.HeatingEmissionAuthoring
            }),
            Cooling=request.CoolingDefinitions.Select(d=>new{d.ZoneIds,d.SystemKind,d.CoolingTopology,d.CapacityResolutionMode}),
            request.StopAfterBuildingDemandStage
        };
        return new("EAW-H5056-DISTRICT-ADMISSION",DiagnosticSeverity.Error,
            System.Text.Json.JsonSerializer.Serialize(receipt),PropertyPath:"ordinaryDistrictEvidence");
    }
    internal static void Validate(EawCalculationRequest r)
    {
        var e=r.OrdinaryDistrictEvidence??throw new InvalidOperationException("REF18B-HF3-HOLD: missing physical evidence");
        Need(e.Carrier is H5050EnergyCarrier.DistrictHeatNonRenewable or H5050EnergyCarrier.DistrictHeatRenewable or H5050EnergyCarrier.DistrictHeatChp,"explicit supported district conversion carrier required");
        // Limit to the carrier convention already supported by the audited final ledger check.
        Need(e.Carrier==H5050EnergyCarrier.DistrictHeatNonRenewable,"other district carrier classes not yet qualified in this lane");
        bool residential=r.Project.RegulatoryContext.BuildingCategory==BuildingCategory.SingleFamilyHouse&&r.Project.UseZones.Count>1&&r.Project.UseZones.All(z=>z.IsHeated&&!z.IsCooled)&&r.Project.VentilationDefinitions.All(x=>x.Mode==VentilationMode.Natural)&&r.LightingDefinitions.Count==0&&r.RltDefinitions.Count==0&&r.CoolingDefinitions.Count==0&&r.PhotovoltaicDefinitions.Count==0;
        Need(residential||IsDefaultNwgDx(r)||IsSharedDistrictCooling(r),
            r.Project.VentilationDefinitions.Any(x=>x.Mode!=VentilationMode.Natural)||r.RltDefinitions.Count!=0
                ? "shared district final-energy settlement has no mechanical air-service and fan ledger"
                : "shared district settlement requires a supported heating/DHW and cooling topology");
        Need(r.StopAfterBuildingDemandStage==12&&r.ClimateOverride is null&&r.SiteDesignTemperature is null&&r.MonthlyEnergyNeedOverride is null&&r.SharedMonthlyPlan is null&&r.IndependentMonthlyPlantGroups is null&&r.InstalledCatalogInputs is null&&r.InstalledPhysicalSelection is null&&r.InstalledAirServiceSelection is null&&r.InstalledT59ApSelection is null&&r.InstalledChpSelection is null&&r.ActualReferenceMethod is null&&r.ReferenceComparisonMethod is null&&r.ComparativeAllowablePlant is null&&r.ComparativeReferencePlant is null&&r.SharedHeatingPhysicalSource is null&&r.SharedHeatingInletSource is null&&r.SharedHeatingUpstreamSource is null&&r.GroupedNwgNetworkEvidence is null&&!r.EnableApEquivalentH5050Settlement&&!r.EnableApEquivalentRltCoolingComparison&&r.CoupledNightCalendar==H5057NightCalendarMode.Disabled&&!r.ApNaturalReferenceVentilation&&!r.CatalogActualServicesOnly,"exclusive complete native monthly owner required");
        Need(r.ExternalSystemEnergy==new H5050ExternalSystemEnergy()&&r.ExternalMonthlyConversionFactors.Count==0&&!r.UseOibReferenceBoilerCoefficientsInAllowableScenarios&&r.DistrictCoolingConversionApproval is null&&r.NativeSolarThermalPostingsByClimate.Count==0&&!r.ActivateNativeEn48InNationalCalculate&&r.NativeBoilerCandidates.Count==0&&r.NativeHeatPumpCandidates.Count==0&&r.NativeAcceptedHydronicPumpCandidates.Count==0&&r.NativeAcceptedLuminaireCandidates.Count==0&&r.NativeSharedHeatPumpPlantEvidence.Count==0&&r.NativeEn48HeatingCandidates.Count==0&&r.NativeChpCandidates.Count==0&&r.NativeDistrictEnergyCandidates.Count==0&&r.NativeSharedThermalServicePlansByClimate.Count==0&&r.NativeR13HvacGraph is null&&r.NativeR13HvacSourceYears.Count==0&&r.NativeR14DirectGenerationStatus is null&&r.NativeR15SharedStorageDispatchStatus is null,"competing native or external energy authority");
        Need(r.NativeFrozenPumps.Count==0&&r.NativePumpHourlySources.Count==0&&r.NativeWindElectricalCandidates.Count==0&&r.NativeElectricalBusEvidence.Count==0&&r.NativeHourlyElectricalBusEvidence.Count==0&&r.NativeAhuElectricalPostings.Count==0&&r.NativeHourlyCircuitSourceYears.Count==0&&r.NativeHourlyPumpThermalRoutings.Count==0&&r.NativeHourlyPumpOperatingPoints.Count==0&&r.NativePumpHydraulicControls.Count==0&&r.NativeCircuitHydraulicControls.Count==0&&r.NativePumpH5050Bindings.Count==0&&r.NativeElectricDeviceBindings.Count==0&&r.NativeUnifiedStorageEvidenceByClimate.Count==0&&r.NativeUnifiedStorageAtomicBindingsByClimate.Count==0&&r.NativeUnifiedSharedPlantBindingsByClimate.Count==0&&r.UnifiedVentilationPostings.Count==0,"competing pump, storage or ventilation authorities");
        static bool Empty(ExternalBalanceTransfers x)=>x.ZoneTransfers.All(z=>z.RecoverableDomesticHotWaterLosses.ToArray().All(v=>v==0)&&z.LightingHeatGains.ToArray().All(v=>v==0));
        Need(Empty(r.Project.ExternalBalanceTransfers)&&Empty(r.PreBalanceTransfers.ExternalBalanceTransfers)&&r.PreBalanceTransfers.RltAirChangeTransfers.Count==0&&r.PreBalanceTransfers.LightingInputs.Count==0,"competing heat gain authority");
        var boundary=H5056OrdinarySharedDistrictBoundary.Resolve(r.Project,r.HeatingDhwDefinitions);
        Need(boundary.GeneratorId==e.Physical.GeneratorId,"declared evidence does not belong to the resolved common generator");
    }
    // Exact default definition, not an inferred technology selection. Explicit authoring
    // changes stay on their original production routes until independently qualified.
    private static bool IsSharedDistrictCooling(EawCalculationRequest r) =>
        r.OrdinaryDistrictEvidence?.Physical.AutomaticSymmetricDefault==true &&
        r.Project.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding &&
        r.Project.UseZones.All(z=>z.IsHeated && z.IsCooled) && r.PhotovoltaicDefinitions.Count==0 &&
        r.CoolingDefinitions is [{SystemKind:H5058CoolingSystemKind.DistrictCooling,
            CoolingTopology:H5058CoolingTopology.StaticOrDecentralOnly,
            CapacityResolutionMode:H5058CoolingCapacityResolutionMode.Declared} cooling] &&
        cooling.ZoneIds.ToHashSet().SetEquals(r.Project.UseZones.Select(z=>z.Id));

    public static bool IsDefaultNwgDistrictPvCandidate(EawCalculationRequest r) =>
        r.Project.RegulatoryContext is {BuildingCategory:BuildingCategory.NonResidentialBuilding,AssessmentType:AssessmentType.NewBuilding} &&
        r.Project.UseZones.Count>1 && r.Project.UseZones.All(z=>z.IsHeated&&z.IsCooled) &&
        r.PhotovoltaicDefinitions.Count>0 && r.PhotovoltaicDefinitions.All(p=>p.SourceInputsClosed) &&
        r.HeatingDhwDefinitions.Select(d=>d.DhwTopology?.GeneratorPhysicalId).Distinct(StringComparer.Ordinal).ToArray()
            is [string owner] && r.HeatingDhwDefinitions.All(d=>
                d.GeneratorClassification?.GeneratorKind==H5056GeneratorKind.DistrictHeating &&
                string.Equals(d.DhwTopology?.GeneratorPhysicalId,owner,StringComparison.Ordinal));

    internal static bool IsDefaultNwgDx(EawCalculationRequest r)
    {
        if(r.OrdinaryDistrictEvidence?.Physical.AutomaticSymmetricDefault!=true||
            r.Project.RegulatoryContext.BuildingCategory!=BuildingCategory.NonResidentialBuilding||r.Project.UseZones.Count<2||
            r.Project.UseZones.Any(z=>!z.IsHeated||!z.IsCooled)||
            r.Project.VentilationDefinitions.Any(x=>x.Mode!=VentilationMode.Natural)||r.RltDefinitions.Count!=0||
            (r.PhotovoltaicDefinitions.Count!=0&&!IsDefaultNwgDistrictPvCandidate(r))||
            r.CoolingDefinitions.Count!=1||r.LightingDefinitions.Count!=r.Project.UseZones.Count)return false;
        var c=r.CoolingDefinitions.Single();
        var ids=r.Project.UseZones.Select(x=>x.Id).ToHashSet();
        if(c.ZoneIds.Count!=ids.Count||!c.ZoneIds.ToHashSet().SetEquals(ids)||
            !r.LightingDefinitions.Select(x=>x.H5059.ZoneId).ToHashSet().SetEquals(ids))return false;
        var expected=new H5058CoolingDefinition(c.ZoneIds,H5058CoolingSystemKind.AirCooledRoomCompression,c.SourceId,
            SourceInputsClosed:true,SourceNote:c.SourceNote,UseNormativeGenerationDefaults:true,RoomUnitKind:H5058RoomUnitKind.MultiSplit,
            PartLoadControlKind:H5058PartLoadControlKind.OnOffSingleZoneD,RoomFanKind:H5058RoomFanKind.ChilledWaterFanCoil6C,
            CoolingTopology:H5058CoolingTopology.StaticOrDecentralOnly,StaticCoolingSystem:H5058StaticCoolingSystemKind.DirectExpansion,
            BuildingUse:c.BuildingUse){CapacityResolutionMode=H5058CoolingCapacityResolutionMode.AnnexAAuto,CapacityResolutionSource=c.CapacityResolutionSource};
        return c==expected;
    }

    public sealed record DistrictInlets(H5050ScenarioKind Scenario,H5056OrdinarySharedDistrictSettlement.Receipt Heat,
        H5058SharedCoolingReceipt Cooling);
    internal static StateReceipt? Complete(EawOrchestrationResult run,H5056OrdinarySharedDistrictSettlement.Prepared prepared,IUsageProfileService profiles,VentilationConductanceResult? installedVentilation=null,IVANCALC.Eaw.Core.Calculation.ThermalStorage.ThermalStorageResult? installedStorage=null)
    {
        var e=run.Request.OrdinaryDistrictEvidence!;
        var inputs=run.Transmission!.Zones.Select(z=>new H5056OrdinarySharedDistrictSettlement.ThermalInput(z.ZoneId,z.TotalTransmissionConductanceHeatingWattsPerKelvin,run.Ventilation!.Zones.Single(v=>v.ZoneId==z.ZoneId).TotalConductanceHeating)).ToArray();
        var s=H5056OrdinarySharedDistrictSettlement.Complete(prepared,run.H5056HeatingPeriods!,inputs);
        var scenario=run.Request.ComparisonReferenceVentilation?(run.Request.ClimateBasis==ClimateBasis.Reference?H5050ScenarioKind.ReferenceVentilationReferenceClimate:H5050ScenarioKind.ReferenceVentilationSiteClimate):(run.Request.ClimateBasis==ClimateBasis.Reference?H5050ScenarioKind.RealReferenceClimate:H5050ScenarioKind.RealSiteClimate);
        MonthlyValues<EnergyKWh> V(Func<H5056OrdinarySharedDistrictSettlement.Month,double> f)=>new(s.Months.Select(f));
        if(IsSharedDistrictCooling(run.Request))
        {
            var c=run.Request.CoolingDefinitions.Single();
            var owner=H505xTechnicalSystemBootstrap.Materialize(cooling:run.Request.CoolingDefinitions).Model.GeneratorUnits.Single();
            Need(owner.Id!=s.GeneratorId && c.GeneratorMachines is null or {Count:0},"independent district cooling machine required");
            var cold=new H5058CoolingCalculator().CalculateSharedDistrictInlet(run.EffectiveProject,
                c with {GeneratorMachines=[new(owner.Id,c.NominalCoolingCapacityKilowatts,c.SystemKind)]},
                run.MonthlyDemand!,prepared.Transfer);
            var g=cold.Generation;
            Need(Enumerable.Range(0,12).All(m=>Math.Abs(g.MonthlyGenerationFinalEnergy[m]-
                1.04*g.Machines.Single().MonthlyAllocatedGeneratorUsefulCooling[m])<1e-8),
                "district cooling Eq25 balance");
            run.DistrictInlet=new(scenario,s,cold);
            var hold=cold.Auxiliary is {} aux
                ? FormattableString.Invariant($"Building-side Eq61 static pump={aux.Final.MonthlyStaticPumpElectricity.AnnualSum:R} kWh. Conversion requires independent authority.")
                : "Cooling calendar, auxiliary settlement and conversion require independent authority.";
            run.Diagnostics.Add(new("DISTRICT-COOLING-UNRATED",DiagnosticSeverity.Warning,FormattableString.Invariant(
                $"{scenario} shared HEB={s.Months.Sum(m=>m.Heb):R} kWh, separate Eq25 purchases={g.AnnualGenerationFinalEnergyKilowattHours:R} kWh, unallocated={cold.PeriodChecks.Sum(x=>x.UnallocatedKwh):R} kWh. {hold}")));
            return null;
        }
        if(IsDefaultNwgDx(run.Request))return CompleteNwg(run,prepared,profiles,s,scenario,installedVentilation,installedStorage);
        var household=new H5050HouseholdElectricityCalculator().Calculate(run.EffectiveProject,profiles);
        var ledger=new H5050MonthlyServiceSettlement(new H5050MonthlyEnergyFlow[]{
            new(H5050EnergyUse.SpaceHeating,e.Carrier,V(m=>m.HeatingEnergy),s.GeneratorId+"/space heating"),
            new(H5050EnergyUse.DomesticHotWater,e.Carrier,V(m=>m.DhwEnergy),s.GeneratorId+"/DHW"),
            new(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,V(m=>m.HeatingPumpElectricity+m.DhwExchangerElectricity),s.GeneratorId+"/auxiliaries"),
            new(H5050EnergyUse.HouseholdElectricity,H5050EnergyCarrier.Electricity,household,s.GeneratorId+"/HHSB")}).Freeze();
        var energy=H5050PhysicalBoilerComparisonEnergy.Check(H5050MonthlyServiceSettlement.Calculate(new H5050ScenarioInput(scenario,ledger,V(m=>m.Heb),MonthlyValues<EnergyKWh>.Zero,MonthlyValues<EnergyKWh>.Zero,household,prepared.Dhw.Boundary.GrossArea,false,e.Physical.AutomaticSymmetricDefault?"REF18D HF3 symmetric default equivalent pipe model; inherited design-equivalent pump sizing, not physical nameplate or as-built network; comparative only.":"REF18B HF3 explicit district physical evidence; no statutory claim.")),e.Carrier) with{ExecutionProfileId=ProfileId};
        if(e.Physical.AutomaticSymmetricDefault)energy=energy with{CompletenessNote="REF18D HF3 comparative symmetric equivalent pipe model; Eq76 design-equivalent pump sizing; no as-built destination or nameplate claim; no statutory certificate.",ExecutionProfileId="REF18D-HF3-SymmetricDefaultComparative-v1"};
        return new(scenario,s,energy);
    }

    private static StateReceipt CompleteNwg(EawOrchestrationResult run,H5056OrdinarySharedDistrictSettlement.Prepared prepared,
        IUsageProfileService profiles,H5056OrdinarySharedDistrictSettlement.Receipt s,H5050ScenarioKind scenario,
        VentilationConductanceResult? installedVentilation,IVANCALC.Eaw.Core.Calculation.ThermalStorage.ThermalStorageResult? installedStorage)
    {
        var r=run.Request;
        var e=r.OrdinaryDistrictEvidence!;
        Need(installedVentilation is not null&&installedStorage is not null&&run.H5059Lighting is {IsCalculated:true},"HF5 installed DX sizing and lighting inputs required");
        var cap=new H5058AnnexACapacityResolver().Resolve(run.EffectiveProject,r.CoolingDefinitions,run.Transmission!,installedVentilation!,installedStorage!,run.H5059Lighting,profiles);
        Need(cap.IsResolved&&cap.ResolvedDefinitions.Count==1,"HF5 common Annex A sizing did not close");
        var owner=H505xTechnicalSystemBootstrap.Materialize(cooling:r.CoolingDefinitions).Model.GeneratorUnits.Single();
        var c=cap.ResolvedDefinitions.Single();
        var declared=c with{CapacityResolutionMode=H5058CoolingCapacityResolutionMode.Declared,
            GeneratorMachines=new[]{new H5058GeneratorMachineDefinition(owner.Id,c.NominalCoolingCapacityKilowatts,c.SystemKind)}};
        var dx=new H5058CoolingCalculator().CalculateSharedDxComparison(run.EffectiveProject,declared,run.MonthlyDemand!,prepared.Transfer);
        Need(dx.GeneratorId==owner.Id&&dx.Generation.Machines.Count==1&&dx.Branches.Count==r.Project.UseZones.Count&&
            dx.PeriodChecks.All(x=>Math.Abs(x.UnallocatedKwh)<1e-7)&&dx.CapacityChecks.All(x=>x.MinimumShortfallKwh<1e-7)&&dx.Auxiliary is not null&&
            dx.Diagnostics.All(x=>x.Severity!=DiagnosticSeverity.Error),"HF5 common DX allocation, generation, capacity or auxiliaries not closed");
        var f=dx.Auxiliary!.Final;
        MonthlyValues<EnergyKWh> V(Func<H5056OrdinarySharedDistrictSettlement.Month,double> g)=>new(s.Months.Select(g));
        var lighting=new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(i=>run.H5059Lighting!.Zones.Sum(z=>z.MonthlyLightingEnergyKilowattHours[i])));
        var bsb=new H5050OperationalElectricityCalculator().Calculate(run.EffectiveProject,profiles);
        var ledger=new H5050MonthlyServiceSettlement(new H5050MonthlyEnergyFlow[]{
            new(H5050EnergyUse.SpaceHeating,e.Carrier,V(m=>m.HeatingEnergy),s.GeneratorId+"/space heating"),
            new(H5050EnergyUse.DomesticHotWater,e.Carrier,V(m=>m.DhwEnergy),s.GeneratorId+"/DHW"),
            new(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,V(m=>m.HeatingPumpElectricity+m.DhwExchangerElectricity),s.GeneratorId+"/auxiliaries"),
            new(H5050EnergyUse.Cooling,H5050EnergyCarrier.Electricity,f.MonthlyCoolingEnergyDemand,owner.Id+"/shared DX"),
            new(H5050EnergyUse.Lighting,H5050EnergyCarrier.Electricity,lighting,"H5059/lighting"),
            new(H5050EnergyUse.OperationalElectricity,H5050EnergyCarrier.Electricity,bsb,"H5050/BSB")}).Freeze();
        const string note="HF5 symmetric NWG equivalent network, existing REF11F/REF12H12 AP comparative positive-demand DX period and loss treatment, one Annex A machine and native H5059/BSB. No statutory claim; independent Zul heating/DHW and comparative cooling settled separately.";
        ledger=H5050ScenarioMaterializer.AppendIndependentPhotovoltaic(r,run.Climate!,ledger,run.Diagnostics);
        var energy=H5050MonthlyServiceSettlement.Calculate(new H5050ScenarioInput(scenario,ledger,V(m=>m.Heb),f.MonthlyCoolingEnergyDemand,lighting,bsb,prepared.Dhw.Boundary.GrossArea,false,note)) with{ExecutionProfileId="REF18D-HF5-NwgDxComparative-v1",CompletenessNote=note};
        static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<1e-6;
        for(int i=0;i<12;i++){
            Need(Near(f.MonthlyCoolingEnergyDemand[i],f.MonthlyCompressionMachineElectricity[i]+f.MonthlyRoomFanElectricity[i])&&Near(f.MonthlyRoomFanElectricity[i],dx.Auxiliary.RoomFans.Sum(x=>x.Electricity[i])),"HF5 DX final energy conservation");
            Need(Near(s.Months[i].Heb,energy.HeatingEnergyDemand[i])&&Near(energy.FinalEnergyDemand[i],energy.HeatingEnergyDemand[i]+energy.CoolingEnergyDemand[i]+energy.LightingEnergyDemand[i]+energy.HouseholdOrOperationalElectricity[i])&&Near(energy.FinalEnergyDemand[i],ledger.Flows.Where(x=>!x.IsExport).Sum(x=>x.EnergyKilowattHours[i])),"HF5 complete service/carrier conservation");
            Need(Near(energy.PrimaryEnergyDemand[i],ledger.Flows.Where(x=>!x.IsExport).Sum(x=>x.EnergyKilowattHours[i]*H5050ConversionFactorCatalog.Resolve(x.Carrier).PrimaryTotal)),"HF5 primary carrier conversion");
        }
        return new(scenario,s,energy){SharedCooling=dx};
    }
}
