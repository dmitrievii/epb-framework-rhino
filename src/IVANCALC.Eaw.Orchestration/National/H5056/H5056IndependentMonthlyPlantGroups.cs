using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using B=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedMonthlyBuildingBalance;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Independent, disjoint residential heating+DHW plant groups. One full-building
/// B8110 demand solve, then the existing common-plant operator per group. No independent
/// thermal subprojects, no cross-group recovery, shared circuits, or capacity dispatch.
/// Comparative Actual and independently evaluated reference ventilation; no statutory admission.</summary>
public sealed record H5056IndependentMonthlyPlantGroups(IReadOnlyList<H5056SharedMonthlyPlan> Groups)
{
    public sealed record GroupResult(string PlantId, H5056EnergyCarrier Carrier, B.Result Balance);
    public sealed record Receipt(IReadOnlyList<GroupResult> Groups,H5050ScenarioResult Actual)
    {
        public bool StatutoryAdmission=>false;
        // Historical serialized name Actual is retained; the scenario enum is the authority.
        [System.Text.Json.Serialization.JsonIgnore]
        public H5050ScenarioResult Energy=>Actual;
    }
    private static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException("REF14B5-HOLD: "+message);}
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-7+1e-12*Math.Max(Math.Abs(a),Math.Abs(b));
    private static MonthlyValues<EnergyKWh> V(Func<int,double> f)=>new(Enumerable.Range(0,12).Select(f));
    public H5056IndependentMonthlyPlantGroups Freeze()=>new(Array.AsReadOnly(Groups.Select(g=>g.Freeze()).ToArray()));
    public void ValidateTopology(IEnumerable<ZoneId> zoneRoster)
    {
        var groups=Groups;
        Require(groups.Count>=2,"at least two independent plants required");
        var zones=zoneRoster.ToArray();
        Require(zones.Length>0&&zones.Distinct().Count()==zones.Length,"unique full-building zone roster required");
        var assigned=groups.SelectMany(g=>g.Emissions.Select(e=>e.Id)).ToArray();
        Require(assigned.Length==zones.Length&&assigned.Distinct().Count()==assigned.Length&&assigned.ToHashSet().SetEquals(zones),"each heated zone must belong to exactly one complete heating+DHW group");
        Require(groups.All(g=>g.BuildingId==groups[0].BuildingId&&g.FuelCarrier is H5056EnergyCarrier.NaturalGas or H5056EnergyCarrier.Biomass),"one building and explicit gas/biomass carrier per group required");
        var ids=groups.SelectMany(g=>g.Owner.BuildingEquipment.Select(e=>e.Id).Concat(g.Owner.ZoneEmitters.Select(e=>e.EmissionId))).ToArray();
        Require(ids.All(s=>!string.IsNullOrWhiteSpace(s))&&ids.Distinct(StringComparer.Ordinal).Count()==ids.Length,"duplicate physical asset or emitter across groups");
        foreach(var g in groups)
        {
            var roster=g.Emissions.Select(e=>e.Id).ToHashSet();
            Require(roster.Count>=2&&g.Owner.BuildingEquipment.All(e=>e.BuildingId==g.BuildingId),"each group needs at least two zones and building-owned assets");
            Require(!g.Auxiliary.HasHydronicHeatingDistributionPump||g.HeatingPumpRating is not null,"paired climates require independently rated hydronic heating service");
            Require(!g.CalculateBothActualClimates&&!g.IncludeReferenceVentilation&&g.IncludeAllowableDesign!=true&&!g.UseZoneBasedReferenceTopology&&g.ReferencePipeAllocation is null,"group-level paired/reference generation is not admitted");
            var t=B.ResolveTopology(g.Owner,g.BuildingId,roster.ToArray());
            Require(g.Owner.Circuits.All(c=>c.Id==t.HeatingCircuit.Id||c.Id==t.DhwCircuit.Id)&&g.Owner.Circuits.Select(c=>c.Id).Distinct().Count()==g.Owner.Circuits.Count,"orphan or duplicate circuit view");
            foreach(var c in g.Owner.Circuits)
            {
                var isHeating=c.Id==t.HeatingCircuit.Id;
                Require(c.Services==(isHeating?t.HeatingCircuit.Services:t.DhwCircuit.Services)&&c.ServedZoneIds.Count==roster.Count&&c.ServedZoneIds.ToHashSet().SetEquals(roster.Select(z=>z.Value))&&c.GeneratorIds.SequenceEqual(new[]{t.Generator.Id})&&c.PlantIds.SequenceEqual(new[]{t.Plant.Id})&&c.StorageIds.SequenceEqual(isHeating?Array.Empty<string>():new[]{t.Storage.Id}),"inconsistent circuit ownership mirror");
                if(isHeating)Require(c.DesignSupplyCelsius==g.Physical.HeatingNetwork.DesignFlowTemperatureCelsius&&c.DesignReturnCelsius==g.Physical.HeatingNetwork.DesignReturnTemperatureCelsius,"inconsistent circuit temperature mirror");
            }
            Require(g.Owner.ZoneEmitters.All(e=>roster.Any(z=>z.Value==e.ZoneId)),"foreign emitter");
            foreach(var b in new[]{g.Physical.HeatingCircuit,g.Physical.DhwCircuit,g.Physical.DhwStorage})
                Require(b.Shares.All(s=>roster.Contains(s.ZoneId))&&(b.HeatRecipient is null||roster.Contains(b.HeatRecipient.Value)),"cross-group loss allocation or thermal host requires coupled dispatch");
        }
    }
    internal static IReadOnlyList<H5056SharedMonthlyPlan.Prepared> Prepare(EawCalculationRequest request,IUsageProfileService profiles,ClimateResult climate)
    {
        var source=request.IndependentMonthlyPlantGroups!.Freeze();
        source.ValidateTopology(request.Project.UseZones.Select(z=>z.Id));
        Require(!request.ApNaturalReferenceVentilation&&!request.CatalogActualServicesOnly&&request.CoupledNightCalendar==H5057NightCalendarMode.Disabled&&!request.EnableApEquivalentRltCoolingComparison&&!request.EnableApEquivalentH5050Settlement&&request.ComparativeReferencePlant is null&&request.ComparativeAllowablePlant is null,"competing comparison authority");
        var groups=source.Groups;
        // Prepare only equipment/usage for each subset, with unchanged full project geometry.
        return Array.AsReadOnly(groups.Select(g=>H5056SharedMonthlyPlan.Prepare(request with{SharedMonthlyPlan=g,IndependentMonthlyPlantGroups=null},profiles,climate,g.Emissions.Select(e=>e.Id).ToHashSet())).ToArray());
    }
    public static IReadOnlyList<EawOrchestrationResult> CalculateActualPair(EawCalculationRequest request,CancellationToken token=default,IProgress<EawCalculationProgress>? progress=null)
    {
        Require(request.IndependentMonthlyPlantGroups is not null,"group owner required");
        var frozen=request.IndependentMonthlyPlantGroups!.Freeze();
        var batch=new H5050MonthlyStateSchedule.Batch();
        return H5050MonthlyStateSchedule.EvaluatePair(ClimateBasis.Reference,token,climate=>{
            var kind=H5050MonthlyStateSchedule.Identity(EawReferenceCompatibleState.Actual,climate);
            batch.Claim(kind,token);
            var run=new At2025EawCalculationOrchestrator().Calculate(request with{ClimateBasis=climate,IndependentMonthlyPlantGroups=frozen,ComparisonReferenceVentilation=false},token,progress);
            if(run.Exception is not null||run.IndependentMonthlyPlantSettlement is null)throw new InvalidOperationException("REF14B5-HOLD: "+climate+": "+(run.Exception?.Message??"incomplete settlement"),run.Exception);
            H5050MonthlyStateSchedule.Batch.Verify(kind,run.IndependentMonthlyPlantSettlement.Actual.Scenario,token);
            return run;
        });
    }
    public static H5050SixStateProductionReceipt Report(IEnumerable<Receipt> receipts)
    {
        var energies=receipts.Select(r=>r.Actual).ToDictionary(e=>e.Scenario);
        Require(energies.Count>0&&energies.Values.All(e=>!e.IsComplete&&e.Scenario is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate),"invalid Actual receipt");
        return H5050SixStateProductionReceipt.FromComparativeStates("IndependentMonthlyGroups",energies,
            (kind,energy)=>energy is null?null:"Independent physical groups",
            (kind,energy)=>energy is null?"Independent state not calculated or not admitted.":"Comparative Actual only; no statutory admission.",
            "Invalid independent Actual state identity or admission.");
    }
    internal static Receipt Complete(IReadOnlyList<H5056SharedMonthlyPlan.Prepared> groups,EawOrchestrationResult run,IUsageProfileService profiles)
    {
        var period=run.H5056HeatingPeriods!;
        Require(period.ExecutableHeatingPeriodClosed,"full-building heating period required");
        var results=groups.Select(g=>{
            var roster=g.Plan.Emissions.Select(e=>e.Id).ToHashSet();
            var p=period with{Zones=Array.AsReadOnly(period.Zones.Where(z=>roster.Contains(z.ZoneId)).ToArray())};
            var balance=H5056SharedMonthlyPlan.Complete(g,p);
            return new GroupResult(balance.Boundary.PlantId,g.Plan.FuelCarrier!.Value,balance);
        }).ToArray();
        var household=new H5050HouseholdElectricityCalculator().Calculate(run.EffectiveProject,profiles);
        var flows=new List<H5050MonthlyEnergyFlow>();
        foreach(var g in results)
        {
            var h=g.Balance;
            var carrier=g.Carrier==H5056EnergyCarrier.NaturalGas?H5050EnergyCarrier.GaseousFossil:H5050EnergyCarrier.SolidBiogenic;
            for(int m=0;m<12;m++)Require(new[]{h.HeatingFuel[m],h.DhwFuel[m],h.Auxiliary[m],h.Heb[m]}.All(x=>double.IsFinite(x)&&x>=0)&&Near(h.Heb[m],h.HeatingFuel[m]+h.DhwFuel[m]+h.Auxiliary[m]),"group HEB/carrier closure");
            flows.Add(new(H5050EnergyUse.SpaceHeating,carrier,h.HeatingFuel,h.Boundary.GeneratorId+"/space heating"));
            flows.Add(new(H5050EnergyUse.DomesticHotWater,carrier,h.DhwFuel,h.Boundary.GeneratorId+"/DHW"));
            flows.Add(new(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,h.Auxiliary,g.PlantId+"/shared auxiliary"));
        }
        flows.Add(new(H5050EnergyUse.HouseholdElectricity,H5050EnergyCarrier.Electricity,household,groups[0].Plan.BuildingId+"/HHSB"));
        var heb=V(m=>results.Sum(g=>g.Balance.Heb[m]));
        var scenario=run.Request.ComparisonReferenceVentilation
            ? (run.Request.ClimateBasis==ClimateBasis.Reference?H5050ScenarioKind.ReferenceVentilationReferenceClimate:H5050ScenarioKind.ReferenceVentilationSiteClimate)
            : (run.Request.ClimateBasis==ClimateBasis.Reference?H5050ScenarioKind.RealReferenceClimate:H5050ScenarioKind.RealSiteClimate);
        var s=new H5050ScenarioCalculator().Calculate(new(scenario,new H5050EnergyCarrierLedger(flows),heb,MonthlyValues<EnergyKWh>.Zero,MonthlyValues<EnergyKWh>.Zero,household,run.EffectiveProject.Building.ConditionedGrossFloorAreaSquareMetres,false,run.Request.ComparisonReferenceVentilation?"Independent residential plant groups; reference ventilation; installed plants retained.":"Independent residential plant groups; comparative Actual only.")) with{ExecutionProfileId="REF14B5-IndependentMonthlyGroups-v1"};
        Require(!s.IsComplete,"statutory admission prohibited");
        for(int m=0;m<12;m++)
        {
            Require(Near(s.HeatingEnergyDemand[m],heb[m])&&Near(s.FinalEnergyDemand[m],heb[m]+household[m])&&Near(s.PrimaryEnergyDemand[m],s.PrimaryEnergyNonRenewable[m]+s.PrimaryEnergyRenewable[m]),"whole-building carrier closure");
            Require(Near(s.CarbonDioxideEquivalentKilograms[m],flows.Sum(f=>f.EnergyKilowattHours[m]*H5050ConversionFactorCatalog.Resolve(f.Carrier).CarbonDioxideEquivalentGramsPerKilowattHour)/1000d),"whole-building carbon closure");
        }
        return new(Array.AsReadOnly(results),s);
    }
}
