using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using K=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NormativeEquationKernel;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Materialize the ordinary REF18B default district owner at building scale.
/// Common main/riser dimensions and DHW losses are evaluated once, local branches remain
/// identifiable. This is a component boundary, NOT an admitted shared HEB/H5050 route.
/// In particular a conditioned common pipe requires a thermal destination before posting.
/// </summary>
public static class H5056OrdinarySharedDistrictBoundary
{
    public sealed record Local(ZoneId ZoneId,double GrossArea,double ReferenceArea,
        H5056ResolvedHeatingEquipment.Pipe HeatingBranch,double DhwBranchMetres);
    public sealed record Boundary(string GeneratorId,H5056HeatingDhwDefinition CommonDefinition,
        double GrossArea,double ReferenceArea,H5056ResolvedHeatingEquipment.Pipe HeatingMain,
        H5056ResolvedHeatingEquipment.Pipe HeatingRiser,H5056PhysicalPipeLengths.DhwLengths DhwLengths,
        H5056HeatingGenerationInput Generation,H5056AuxiliaryEnergyInput Auxiliary,IReadOnlyList<Local> Zones);
    public sealed record LocalDhw(ZoneId ZoneId,MonthlyValues<EnergyKWh> Useful,MonthlyValues<EnergyKWh> Emission,
        MonthlyValues<EnergyKWh> Branch,MonthlyValues<EnergyKWh> Recoverable);
    public sealed record DhwReceipt(Boundary Boundary,H5056DhwLossDiagnostics Common,IReadOnlyList<LocalDhw> Local,
        MonthlyValues<EnergyKWh> CommonRecoveryRequiringDestination,
        MonthlyValues<EnergyKWh> CirculationElectricity,MonthlyValues<EnergyKWh> StorageChargingElectricity,
        MonthlyValues<EnergyKWh> ExchangerElectricity)
    {
        public bool ReadyForThermalPosting => CommonRecoveryRequiringDestination.ToArray().All(x=>x==0);
    }
    private static void Need(bool condition,string detail)
    { if(!condition)throw new InvalidOperationException("REF18B-HF1-BOUNDARY: "+detail); }
    private static bool Positive(double x)=>double.IsFinite(x)&&x>0;
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8+1e-12*Math.Max(Math.Abs(a),Math.Abs(b));
    private static MonthlyValues<EnergyKWh> V(Func<int,double> f)=>new(Enumerable.Range(0,12).Select(f));
    private static readonly int[] Days={31,28,31,30,31,30,31,31,30,31,30,31};

    public static Boundary Resolve(EawProject project,IReadOnlyList<H5056HeatingDhwDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(project);ArgumentNullException.ThrowIfNull(definitions);
        var rows=definitions.OrderBy(d=>d.ZoneId.Value,StringComparer.Ordinal).ToArray();
        Need(rows.Length>=2&&rows.Select(d=>d.ZoneId).Distinct().Count()==rows.Length&&
            rows.Select(d=>d.ZoneId).ToHashSet().SetEquals(project.UseZones.Select(z=>z.Id))&&project.UseZones.Count==rows.Length,
            "exact whole-building zone roster required");
        var first=rows[0];var topology=first.DhwTopology?.Validate()??throw new InvalidOperationException("REF18B-HF1-BOUNDARY: missing DHW topology");
        var id=topology.GeneratorPhysicalId;
        Need(id.StartsWith("ZONE_MANAGER:DISTRICT:DEFAULT:",StringComparison.Ordinal)&&id.Length>"ZONE_MANAGER:DISTRICT:DEFAULT:".Length,"explicit ordinary default building owner required");
        // REF18B identifies the default source, not a physical pipe network. Only identical
        // unmodified topology rows are admitted to this normative-dimension materializer.
        // A repeated override is NOT proof that the override belongs to a common pipe.
        // REF18D HF4: NWG uses the same common length/DHW operators, but its
        // unconditioned main remains outside the recoverable heat boundary.
        Need(first.Preset==H5056HeatingDhwPreset.EfhDistrictHeating70_55 ||
            (first.Preset==H5056HeatingDhwPreset.NwgDistrictHeating60_35 && project.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding),
            "only the existing EFH or NWG secondary district families are supported at this component boundary");
        Need(rows.All(d=>d.Preset==first.Preset&&d.GeneratorClassification is {GeneratorKind:H5056GeneratorKind.DistrictHeating,Fuel:H5056EnergyCarrier.DistrictHeat}&&d.GeneratorClassification==first.GeneratorClassification&&
            d.DhwTopology is {} t&&t.GeneratorPhysicalId==id&&t.GeneratorConnection==H5056DhwGeneratorConnection.SharedHeatingGenerator&&t.LossInput==topology.LossInput&&
            d.NativeGeneratorIdentity is null&&d.DirectEquipmentRows is null&&d.AnnexCProjectPlant is null&&d.StorageTopology.Count==0&&d.HeatingStorageAuthoring is null&&
            d.PhysicalHeatPumpServices is null&&d.SolarStorageLossOwnership is null&&d.PhotovoltaicPeakPowerPartition is null&&d.SurfaceHeatingEnvelopeAssociations.Count==0&&
            d.ActualDhwServiceRating is null&&d.ActualHeatingServiceRating is null&&d.HeatingDistributionAuthoring is null&&d.HeatingEmissionAuthoring is null&&
            (d.Overrides is null||d.Overrides==new H5056SystemOverrides())&&!d.UseOibReferenceBoilerCoefficients&&!d.ReconcilePositiveH5050DemandWithZeroHeatingFraction),
            "competing equipment, source, overrides or nondefault distribution/emitters");
        var w=topology.LossInput;
        Need(w.SystemUnitCount==1&&w.GrossFloorAreaPerSystemSquareMetres is null&&w.LocalStorageUnitCount is null&&
            w.StorageType==H5056DhwStorageType.None&&!w.HasCirculation&&w.DistributionAndRiserApplicable&&
            new[]{w.DistributionLengthMetres,w.RiserLengthMetres,w.BranchLengthMetres,w.CirculationDistributionLengthMetres,w.CirculationRiserLengthMetres,w.StorageVolumeLitres}.All(x=>x is null),
            "only default-sized storage-free noncirculating DHW; explicit pipe overrides require owner binding");
        var h=H5056ResolvedHeatingEquipment.Distribution(first);var g=H5056ResolvedHeatingEquipment.Generation(first);
        Need(h.SystemUnitCount==1&&!h.SharedTwoPipeDistribution&&g.SystemUnitCount==1&&g.Route==H5056HeatingGenerationRoute.CombinedDistrictSecondary&&!g.HasDhwStorage&&
            H5056AnnexD.ResolveEquipmentMultiplicity(first.Preset)==1,"central single-unit generation and separate circuits required");
        Need(project.UseZones.All(z=>z.IsHeated&&Positive(z.ConditionedGrossFloorAreaSquareMetres)),"all zones must be heated with positive area");
        var bgf=project.UseZones.Sum(z=>z.ConditionedGrossFloorAreaSquareMetres);
        var bf=project.UseZones.Sum(z=>H5056HeatingDhwCalculator.ResolveZoneReferenceArea(project,z));
        Need(Near(bgf,project.Building.ConditionedGrossFloorAreaSquareMetres)&&Positive(bf),"inconsistent building and zone areas");
        var local=rows.Select(d=>{
            var z=project.UseZones.Single(x=>x.Id==d.ZoneId);var a=H5056HeatingDhwCalculator.ResolveZoneReferenceArea(project,z);
            Need(Positive(a),"invalid reference area");
            return new Local(z.Id,z.ConditionedGrossFloorAreaSquareMetres,a,
                H5056ResolvedHeatingEquipment.ResolvePipe(d,h,a,z.ConditionedGrossFloorAreaSquareMetres,1,H5056PipeSection.Branch),
                H5056PhysicalPipeLengths.ResolveDhw(w,a).Branch);
        }).ToArray();
        // Existing whole-building length materializer; Annex D is excluded above.
        var common=H5056PhysicalPipeLengths.MaterializeSingleUnit(first with{
            DwellingUnitContext=null,HeatingDistributionAuthoring=new H5056HeatingDistributionAuthoringDefinition(SourceId:"REF18B HF1 common default normative dimensions")},bgf,bf);
        var dl=H5056PhysicalPipeLengths.ResolveDhw(common.DhwTopology!.LossInput,bf);
        Need(Near(local.Sum(l=>l.DhwBranchMetres),dl.Branch)&&Near(local.Sum(l=>l.HeatingBranch.LengthMetres),common.HeatingDistributionAuthoring!.BranchLengthMetres!.Value),"local/aggregate default branch lengths do not reconcile");
        var aux=H5056AuxiliaryEnergyCatalog.Resolve(first.Preset);
        // Existing FullSystemCalculator declared-DHW topology precedence (§13.2.2–3).
        aux=aux with{HasDhwCirculationPump=w.HasCirculation,HasDhwStorageChargingPump=false,
            Source=aux.Source+"; declared DHW topology (Eq.226–228)"};
        return new(id,common,bgf,bf,
            H5056ResolvedHeatingEquipment.ResolvePipe(common,h,bf,bgf,1,H5056PipeSection.Distribution),
            H5056ResolvedHeatingEquipment.ResolvePipe(common,h,bf,bgf,1,H5056PipeSection.Riser),dl,g,aux,Array.AsReadOnly(local));
    }

    public static DhwReceipt PrepareDhw(EawProject project,IReadOnlyList<H5056HeatingDhwDefinition> definitions,
        IUsageProfileService profiles,IReadOnlyList<double> outdoor)
    {
        ArgumentNullException.ThrowIfNull(profiles);ArgumentNullException.ThrowIfNull(outdoor);
        var b=Resolve(project,definitions);
        var p=project.UseZones[0].ResolveUsageProfile(profiles);var days=p.MonthlyUsageDays.ToArray();
        Need(outdoor.Count==12&&outdoor.All(double.IsFinite)&&days.Length==12&&days.Select((d,m)=>double.IsFinite(d)&&d>=0&&d<=Days[m]).All(x=>x)&&Positive(p.DailyHeatingHours)&&p.DailyHeatingHours<=24&&double.IsFinite(p.HeatingSetpointCelsius)&&double.IsFinite(p.DailyDhwHeatDemandWhPerSquareMetre)&&p.DailyDhwHeatDemandWhPerSquareMetre>=0,"invalid common calendar or weather");
        Need(project.UseZones.All(z=>{
            var q=z.ResolveUsageProfile(profiles);return q.Group==p.Group&&q.Group==H5056HeatingDhwCatalog.Metadata(b.CommonDefinition.Preset).IntendedUsageGroup&&q.MonthlyUsageDays.ToArray().SequenceEqual(days)&&
                q.DailyHeatingHours==p.DailyHeatingHours&&q.HeatingSetpointCelsius==p.HeatingSetpointCelsius&&q.DailyDhwHeatDemandWhPerSquareMetre==p.DailyDhwHeatDemandWhPerSquareMetre;
        }),"different usage schedules, temperatures or DHW densities need an independently resolved common calendar");
        var w=b.CommonDefinition.DhwTopology!.LossInput;
        var dd=H5056DhwLossCalculator.Calculate(b.CommonDefinition.Preset,w,b.GrossArea,b.ReferenceArea,days,p.DailyHeatingHours,outdoor,p.HeatingSetpointCelsius);
        var locals=b.Zones.Select(z=>{
            var useful=V(m=>K.Eq8MonthlyUsefulDhw(p.DailyDhwHeatDemandWhPerSquareMetre,z.GrossArea,days[m]));
            var emit=V(m=>K.Eq28MonthlyDhwEmissionLoss(H5056DhwLossCatalog.FittingLossWattsPerSquareMetre(w.FittingType),H5056DhwLossCatalog.AccountingLossWattsPerSquareMetre(w.AccountingType),z.ReferenceArea,days[m],p.DailyHeatingHours));
            var branch=V(m=>K.Eq34MonthlyDhwBranchTemperatureChangeLoss(z.DhwBranchMetres,dd.BranchTemperatureChangeLossWattsPerMetre,days[m],p.DailyHeatingHours));
            return new LocalDhw(z.ZoneId,useful,emit,branch,V(m=>K.Eq21RecoverableDhwLosses(emit[m],branch[m],0,0)));
        }).ToArray();
        var commonRecovery=V(m=>K.Eq21RecoverableDhwLosses(0,dd.ConditionedDistributionLosses[m],0,0));
        for(int m=0;m<12;m++)Need(Near(locals.Sum(z=>z.Emission[m]),dd.EmissionLosses[m])&&Near(locals.Sum(z=>z.Branch[m]),dd.BranchTemperatureChangeLosses[m])&&Near(locals.Sum(z=>z.Recoverable[m])+commonRecovery[m],dd.RecoverableLosses[m]),"DHW component or recovery conservation failed");
        var first=project.UseZones[0];
        // Only a pre-generation aggregate input, not a published zone or B8110 gain allocation.
        var breakdown=new H5056RecoverableDhwBreakdown(b.ReferenceArea,0,0,0,0,0,dd.StorageMeanTemperatureCelsius,p.DailyHeatingHours,w.DistributionInsulation.ToString(),w.BranchMaterial.ToString(),dd.BranchTemperatureChangeLossWattsPerMetre,dd.DistributionPipeHeatEmissionWattsPerMetreKelvin,dd.DistributionEquivalentLengthFactor);
        var pre=new H5056ZonePreBalanceResult(first.Id,p.Id,b.CommonDefinition.Preset,b.GrossArea,b.ReferenceArea,V(m=>locals.Sum(z=>z.Useful[m])),dd.RecoverableLosses,breakdown,b.GeneratorId+"; common auxiliary boundary only");
        var aux=H5056AuxiliaryEnergyCalculator.CalculatePreGenerationDhw(b.Auxiliary,w,pre,p,days);
        return new(b,dd,Array.AsReadOnly(locals),commonRecovery,aux.DhwDistributionAuxiliary,aux.DhwStorageAuxiliary,aux.DhwHeatExchangerAuxiliary);
    }
}
