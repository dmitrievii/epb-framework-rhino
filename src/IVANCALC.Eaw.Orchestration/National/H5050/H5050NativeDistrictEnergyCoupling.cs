using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Epb.Core.TechnicalSystems;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Stage 6E.3: an independently sourced meter/indicator receipt tied to ONE frozen
/// supplier, physical delivery meter, building zone and national scenario. These values
/// are evidence, NOT a second district fuel/generator and NOT new H5050 final energy.</summary>
public sealed record H5050NativeDistrictEnergyCandidate(
    H5050ScenarioKind Scenario, string ZoneId,
    En15316Part45FrozenDistrictEnergyContract Frozen,
    IReadOnlyList<En15316Part45DeliveryRequest> MonthlyDeliveries,
    IReadOnlyList<En15316Part45NumericalIndicators> MonthlyIndicators,
    H5050EnergyCarrier? NationalCarrier,
    string? NationalCarrierSelectionReference)
{
    /// <summary>Explicit chronological periods yyyy-MM for 12 separate calculations.
    /// The same period token must occur in its metering or design receipt.</summary>
    public IReadOnlyList<string> MonthPeriodKeys { get; init; } = Array.Empty<string>();
}

/// <summary>Non-additive lineage of twelve building-meter receipts and supplier factors.
/// Primary factor numbers are informative EN 15316-4-5 outputs and never override
/// the separate nationally authorized H5050 conversion factor catalogue.</summary>
/// <summary>
/// Physically conservative boundary reconciliation: H5056 already provides building-side
/// end-use final energy, H5050 already contains the delivered carrier. The external
/// M3-6 generation/distribution losses and CHP fuel shall NEVER be re-posted to the building.
/// A verified national carrier selection may reclassify the EXISTING row, leaving kWh intact.
/// </summary>
public static class H5050NativeDistrictEnergyCoupling
{
    private static void Need(bool condition,string code,string message)
    {
        if(!condition) throw new InvalidOperationException("EN45-6E3-"+code+": "+message);
    }
    private static bool Close(double a,double b) => double.IsFinite(a)&&double.IsFinite(b)
        && Math.Abs(a-b)<=1e-8*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));
    private static bool IsDistrictHeat(H5050EnergyCarrier c) => c is
        H5050EnergyCarrier.DistrictHeatRenewable or H5050EnergyCarrier.DistrictHeatNonRenewable
        or H5050EnergyCarrier.DistrictHeatChp;
    private static bool Real(H5050ScenarioKind s) => s is
        H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate;

    /// <summary>Do not carry site energy to reference scenarios; both need independent
    /// metered/design climate receipts with the SAME physically frozen supplier and meter.</summary>
    public static void ValidateClimatePair(IReadOnlyList<H5050NativeDistrictEnergyCandidate> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        if(candidates.Count==0)return;
        // Stage 6E.4: independent real-site/reference pairs per physical zone and meter.
        // We never copy site consumption to the reference climate or between zones.
        if(candidates.Count==2 && candidates.Select(x=>x.Scenario).Distinct().Count()==2 &&
           candidates.Any(x=>x.Scenario==H5050ScenarioKind.RealSiteClimate) &&
           candidates.Any(x=>x.Scenario==H5050ScenarioKind.RealReferenceClimate))
            Need(candidates[0].ZoneId==candidates[1].ZoneId,"ZONE_PAIR","site/reference physical zone must match");
        var perZone=candidates.GroupBy(c=>c.ZoneId,StringComparer.Ordinal).ToArray();
        foreach(var group in perZone)
        {
            Need(group.Key is {Length: >0} && group.Count()==2 &&
                 group.Select(x=>x.Scenario).Distinct().Count()==2 &&
                 group.Any(x=>x.Scenario==H5050ScenarioKind.RealSiteClimate) &&
                 group.Any(x=>x.Scenario==H5050ScenarioKind.RealReferenceClimate),
                 "CLIMATE_PAIR","each district-heated zone requires its own site/reference evidence pair");
            var first=group.First();
            foreach(var other in group.Skip(1))
            {
                Need(ReferenceEquals(other.Frozen,first.Frozen) ||
                     (other.Frozen.Authoring==first.Frozen.Authoring && other.Frozen.Boundary==first.Frozen.Boundary),
                    "FROZEN_PAIR","the same zone must use one frozen supplier in site and reference scenarios");
                Need(other.NationalCarrier==first.NationalCarrier &&
                     other.NationalCarrierSelectionReference==first.NationalCarrierSelectionReference,
                    "ZONE_PAIR","national carrier must remain identical across climates for the same physical zone");
            }
        }
        Need(perZone.Select(x=>x.First().Frozen.Authoring.BuildingDeliveryMeterId).Distinct(StringComparer.Ordinal).Count()==perZone.Length,
            "METER_COLLISION","one physical building meter cannot be counted in two zones; provide verified individual meters/submeters");
    }

    /// <summary>Only previously existing national H5056/H5050 carrier energy is classified.
    /// District cooling is retained as explicit HOLD until H5050 provides a validated
    /// district-cooling legal carrier and H5058 carrier-source closure.</summary>
    public static H5050EnergyCarrierLedger Apply(
        H5050EnergyCarrierLedger ledger,
        H5056HeatingDhwResult? h5056,
        IReadOnlyList<H5050NativeDistrictEnergyCandidate> candidates,
        H5050ScenarioKind scenario)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(candidates);
        var selected=candidates.Where(x=>x.Scenario==scenario).ToArray();
        if(selected.Length==0)return ledger;
        Need(Real(scenario),"SCENARIO","district network cannot post to reference-ventilation or allowable scenarios");
        if(selected.Length>1)
            return ApplyMultiZone(ledger,h5056,selected,scenario);
        Need(selected.Length==1,"MULTI_OWNER","aggregate national ledger cannot identify multiple supplier-zone claims");
        var c=selected[0] ?? throw new InvalidOperationException("EN45-6E3-NULL: source selection missing");
        ArgumentNullException.ThrowIfNull(c.Frozen);
        En15316Part45FrozenDistrictEnergyValidator.Validate(c.Frozen);
        var a=c.Frozen.Authoring;
        Need(a.TimeStep==En15316Part45TimeStep.Monthly,"TIME_STEP","national H5050 needs twelve independently computed monthly network indicators");
        Need(a.DeliveredCarrier==En15316Part45DistrictCarrier.DistrictHeating,"COOLING_CARRIER_HOLD",
            "H5050 contains no independently validated district cooling factor/carrier; cannot relabel as electricity or district heat");
        Need(c.NationalCarrier is { } legalCarrier && IsDistrictHeat(legalCarrier) &&
             c.NationalCarrierSelectionReference?.StartsWith("NATIONAL:",StringComparison.Ordinal)==true &&
             c.NationalCarrierSelectionReference.StartsWith(a.NationalChoiceSheetReference,StringComparison.Ordinal),
            "NATIONAL_SOURCE","explicit national category selection is mandatory; RER and CHP share do not classify legal AT factors");
        ArgumentNullException.ThrowIfNull(c.MonthlyDeliveries);
        ArgumentNullException.ThrowIfNull(c.MonthlyIndicators);
        Need(!string.IsNullOrWhiteSpace(c.ZoneId) && c.MonthlyDeliveries.Count==12 &&
             c.MonthlyIndicators.Count==12 && c.MonthPeriodKeys?.Count==12,
            "MONTHS","zone and 12 indexed monthly receipts / 12 monthly results required");
        var periods=c.MonthPeriodKeys!;
        Need(periods.All(k=>k is not null && System.Text.RegularExpressions.Regex.IsMatch(k,@"^\d{4}-(0[1-9]|1[0-2])$")) &&
             periods.Select(k=>k.Substring(0,4)).Distinct(StringComparer.Ordinal).Count()==1 &&
             Enumerable.Range(1,12).All(i=>periods[i-1].EndsWith("-"+i.ToString("D2"),StringComparison.Ordinal)),
             "MONTH_KEYS","12 unique ordered yyyy-MM period identifiers, January through December, required");
        Need(h5056 is not null && h5056.Zones.Count(z=>z.ZoneId.Value==c.ZoneId)==1,
            "H5056_OWNER","one unique H5056 district-heating zone is required");
        var zones=h5056!.Zones.Where(z=>H5056HeatingDhwCatalog.Metadata(z.Preset).EnergyCarrier==H5056EnergyCarrier.DistrictHeat).ToArray();
        Need(zones.Length==1 && zones[0].ZoneId.Value==c.ZoneId,"AGGREGATE_OWNER",
            "H5050 row without zone-specific lineage cannot allocate multiple district-heating zones");
        var zone=zones[0];
        Need(zone.CompleteHeatingEnergyDemandCalculated && zone.FinalBalance is not null &&
             zone.Readiness.NormativelyClosed,"H5056_SOURCE","H5056 service-separated final-energy balance is not source closed");
        Need(zone.NativeGeneratorIdentity is null && zone.PhysicalHeatingGeneration is null,
            "ONSITE_DUP","an on-site generator candidate cannot simultaneously own the external district supply");
        var values=new double[12];
        for(int m=0;m<12;m++)
        {
            var d=c.MonthlyDeliveries[m] ?? throw new InvalidOperationException("EN45-6E3-NULL_MONTH: delivery missing");
            var p=c.MonthlyIndicators[m] ?? throw new InvalidOperationException("EN45-6E3-NULL_MONTH: indicator missing");
            En15316Part45FrozenDistrictEnergyValidator.ValidateDelivery(c.Frozen,d);
            Need(d.MeterOrDesignDataReceipt.Contains(periods[m],StringComparison.Ordinal),
                "MONTH_RECEIPT","monthly meter/design evidence must identify the declared accounting month");
            Need(d.ClimateScenarioId==scenario.ToString() &&
                 p.ClimateScenarioId==d.ClimateScenarioId && p.TimeStep==d.TimeStep &&
                 p.DistrictEnergySystemId==a.DistrictEnergySystemId &&
                 p.BuildingDeliveryMeterId==a.BuildingDeliveryMeterId,
                 "RECEIPT_ID","meter, district, month time-step and scenario indicator must match the frozen identity");
            Need(d.BuildingServiceOwnerId==c.ZoneId,"RECEIPT_OWNER","service energy may only enter the declared H5056 zone");
            Need(Close(p.DeliveredKilowattHours,d.DeliveredKilowattHours) &&
                 p.GenerationOutputKilowattHours is { } generated && double.IsFinite(generated) &&
                 generated+1e-8>=d.DeliveredKilowattHours,
                 "NETWORK_BALANCE","supplier indicator must close physical M3-6 output >= delivered building energy");
            Need(new[]{p.NonRenewablePrimaryFactor,p.RenewablePrimaryFactor,p.TotalPrimaryFactor,p.KgCo2PerKilowattHour}
                 .All(double.IsFinite) && (p.RenewableEnergyRatio is null ||
                    double.IsFinite(p.RenewableEnergyRatio.Value) && p.RenewableEnergyRatio.Value is >=0 and <=1) &&
                 (p.WasteHeatRatio is null || double.IsFinite(p.WasteHeatRatio.Value) &&
                    p.WasteHeatRatio.Value is >=0 and <=1) &&
                 (p.CogeneratedHeatRatio is null || double.IsFinite(p.CogeneratedHeatRatio.Value) &&
                    p.CogeneratedHeatRatio.Value is >=0 and <=1) &&
                 (p.CalculationBoundary.StartsWith("CLAUSE_6_1/",StringComparison.Ordinal) ||
                  p.CalculationBoundary.StartsWith("CLAUSE_6_2/",StringComparison.Ordinal)),
                 "INDICATORS","supplier weights must be traceable finite numerical calculations");
            double national=zone.FinalBalance!.HeatingComponentKilowattHours[m]+
                            zone.FinalBalance.DhwComponentKilowattHours[m];
            Need(Close(d.DeliveredKilowattHours,national),"H5056_METER",
                $"month {m+1}: external delivery at the building meter disagrees with H5056 delivered carrier energy");
            values[m]=d.DeliveredKilowattHours;
        }
        // H5050 rows are building-side only; external generation fuel, network losses and
        // district pumping electricity are all outside this national final-energy ledger.
        var indices=ledger.Flows.Select((f,i)=>(f,i)).Where(x=>!x.f.IsExport &&
            x.f.Use is H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater &&
            IsDistrictHeat(x.f.Carrier)).ToArray();
        Need(indices.Length>0 && indices.GroupBy(x=>x.f.Use).All(g=>g.Count()==1),
            "H5050_LINES","missing/duplicated native H5050 district carrier rows");
        var h=indices.Where(x=>x.f.Use==H5050EnergyUse.SpaceHeating).Sum(x=>x.f.EnergyKilowattHours.AnnualSum);
        var w=indices.Where(x=>x.f.Use==H5050EnergyUse.DomesticHotWater).Sum(x=>x.f.EnergyKilowattHours.AnnualSum);
        Need(Close(h,zone.FinalBalance!.HeatingComponentKilowattHours.AnnualSum) &&
             Close(w,zone.FinalBalance.DhwComponentKilowattHours.AnnualSum),
             "H5050_SERVICE","native H5050 split must agree with H5056, no imported energy re-posting");
        for(int m=0;m<12;m++)
        {
            Need(Close(indices.Sum(x=>x.f.EnergyKilowattHours[m]),values[m]),
                "H5050_METER","monthly national carrier amount must equal physically metered delivery");
        }
        Need(ledger.DistrictEnergyBoundaryEvidence.Count==0,"DOUBLE_BOUNDARY",
            "supplier evidence already attached to ledger");
        var updated=ledger.Flows.ToArray();
        foreach(var (flow,i) in indices)
            updated[i]=flow with {
                Carrier=c.NationalCarrier!.Value,
                SourceId=flow.SourceId+"; EN15316-4-5:2017/6E3/NATIONAL_CARRIER_VERIFIED/"+a.DistrictEnergySystemId
            };
        var proof=new H5050DistrictEnergyBoundaryEvidence(a.DistrictEnergySystemId,a.SupplierId,
            a.DistrictNetworkBoundaryId,a.BuildingDeliveryMeterId,a.SystemSetId,c.ZoneId,scenario,
            a.DeliveredCarrier.ToString(),Array.AsReadOnly(c.MonthlyIndicators.Select(p=>new H5050DistrictEnergySupplierIndicator(
                p.NonRenewablePrimaryFactor,p.RenewablePrimaryFactor,p.TotalPrimaryFactor,p.KgCo2PerKilowattHour,
                p.RenewableEnergyRatio,p.WasteHeatRatio,p.CogeneratedHeatRatio,p.CalculationBoundary)).ToArray()),
            new MonthlyValues<EnergyKWh>(values),
            c.NationalCarrierSelectionReference!,"H5056_METER_12_OF_12_AND_H5050_CARRIER_RECONCILED;NO_EXTERNAL_NETWORK_POSTING")
        { MonthPeriodKeys=Array.AsReadOnly(periods.ToArray()) };
        return ledger with {
            Flows=Array.AsReadOnly(updated),
            DistrictEnergyBoundaryEvidence=Array.AsReadOnly(new[]{proof})
        };
    }
    /// <summary>Stage 6E.4 physical multi-zone closure. Individual zone balances are
    /// independently validated through the existing single-zone source validator.
    /// Only a homogeneous national carrier can be classified in the aggregate H5050
    /// ledger, because the legacy thermal carrier rows lack per-zone lineage.
    /// These temporary per-zone ledgers are validation views, NEVER energy postings.</summary>
    private static H5050EnergyCarrierLedger ApplyMultiZone(
        H5050EnergyCarrierLedger ledger,H5056HeatingDhwResult? h5056,
        IReadOnlyList<H5050NativeDistrictEnergyCandidate> selected,H5050ScenarioKind scenario)
    {
        Need(Real(scenario),"SCENARIO","district network only applies to real scenarios");
        Need(h5056 is not null,"H5056_OWNER","source-closed H5056 monthly zone balances required");
        Need(ledger.DistrictEnergyBoundaryEvidence.Count==0,"DOUBLE_BOUNDARY","district supplier evidence already attached");
        Need(selected.All(x=>x is not null && x.Scenario==scenario),"RECEIPT_ID","scenario mismatch");
        Need(selected.Select(x=>x.ZoneId).Distinct(StringComparer.Ordinal).Count()==selected.Count,
            "MULTI_OWNER","each physical zone has one and only one external district energy owner");
        Need(selected.Select(x=>x.Frozen.Authoring.BuildingDeliveryMeterId).Distinct(StringComparer.Ordinal).Count()==selected.Count,
            "METER_COLLISION","duplicate meter across zones is not admissible without uniquely evidenced submeter receipts");
        Need(selected.All(x=>x.Frozen.Authoring.DeliveredCarrier==En15316Part45DistrictCarrier.DistrictHeating),
            "COOLING_CARRIER_HOLD","district cooling has no independently normative-verified H5050 carrier and H5058 handoff");
        Need(selected.All(c=>c.MonthlyIndicators is {Count:12} && c.MonthlyIndicators.All(x=>x is not null)),
            "MONTHS","all network receipts must contain twelve complete supplier indicator records");
        // Annex 5.3 time-series closure: one national monthly ledger is one accounting period.
        var periodKey=selected[0].MonthPeriodKeys;
        Need(periodKey is not null && periodKey.Count==12 &&
             selected.All(c=>c.MonthPeriodKeys is not null &&
                 c.MonthPeriodKeys.SequenceEqual(periodKey,StringComparer.Ordinal)),
             "PERIOD_MISMATCH","all building meters in one aggregated H5050 ledger must share the same twelve accounting months");
        Need(selected.Select(c=>c.Frozen.Authoring.NationalChoiceSheetReference).Distinct(StringComparer.Ordinal).Count()==1,
             "NATIONAL_SHEET_HOLD","one aggregate national carrier requires the same national method and choice sheet");
        // Indicators for the SAME physical network boundary describe that network, not
        // each tenant meter. Duplicate receipt calculations must not manufacture
        // contradictory supplier factors or competing network generation owners.
        foreach(var network in selected.GroupBy(x=>x.Frozen.Authoring.DistrictNetworkBoundaryId,StringComparer.Ordinal))
        {
            var master=network.First();
            foreach(var candidate in network.Skip(1))
            {
                Need(master.Frozen.Authoring.DeliveredCarrier==candidate.Frozen.Authoring.DeliveredCarrier &&
                     master.Frozen.Authoring.Method==candidate.Frozen.Authoring.Method &&
                     master.Frozen.Authoring.PrimaryEnergyProcedureReference==candidate.Frozen.Authoring.PrimaryEnergyProcedureReference,
                     "NETWORK_POLICY","one physical network boundary cannot have conflicting indicator methods");
                Need(Enumerable.Range(0,12).All(m=>
                     Close(master.MonthlyIndicators[m].NonRenewablePrimaryFactor,candidate.MonthlyIndicators[m].NonRenewablePrimaryFactor) &&
                     Close(master.MonthlyIndicators[m].RenewablePrimaryFactor,candidate.MonthlyIndicators[m].RenewablePrimaryFactor) &&
                     Close(master.MonthlyIndicators[m].TotalPrimaryFactor,candidate.MonthlyIndicators[m].TotalPrimaryFactor) &&
                     Close(master.MonthlyIndicators[m].KgCo2PerKilowattHour,candidate.MonthlyIndicators[m].KgCo2PerKilowattHour)),
                     "NETWORK_FACTOR","one external network and month cannot have contradictory supplier conversion factors");
            }
        }
        var classifications=selected.Select(x=>x.NationalCarrier).Distinct().ToArray();
        Need(classifications.Length==1 && classifications[0] is not null,
            "MIXED_CLASS_HOLD","aggregate H5050 thermal carrier has no per-zone ownership: different national classes cannot be combined");
        var legal=classifications[0]!.Value;
        Need(IsDistrictHeat(legal),"NATIONAL_SOURCE","explicit independent national district-heating carrier required");
        var districtZones=h5056!.Zones.Where(z=>H5056HeatingDhwCatalog.Metadata(z.Preset).EnergyCarrier==H5056EnergyCarrier.DistrictHeat).ToArray();
        var expected=districtZones.Select(z=>z.ZoneId.Value).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        var reported=selected.Select(x=>x.ZoneId).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        Need(expected.SequenceEqual(reported,StringComparer.Ordinal),"AGGREGATE_OWNER",
            "every district-heated H5056 zone must have exactly one independently metered supplier receipt");
        var indices=ledger.Flows.Select((flow,index)=>(flow,index)).Where(x=>!x.flow.IsExport &&
            x.flow.Use is H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater &&
            IsDistrictHeat(x.flow.Carrier)).ToArray();
        Need(indices.Length==2 && indices.Select(x=>x.flow.Use).Distinct().Count()==2,
            "H5050_LINES","combined district heat must have one aggregate heating and one aggregate DHW line");
        var perZoneProof=new List<H5050DistrictEnergyBoundaryEvidence>();
        var hValues=new double[12];var wValues=new double[12];
        foreach(var candidate in selected.OrderBy(x=>x.ZoneId,StringComparer.Ordinal))
        {
            // The legacy single-zone routine performs the full normative, identity, meter,
            // provenance, CHP exclusion and source-closure verification for EACH zone.
            var zone=districtZones.Single(z=>z.ZoneId.Value==candidate.ZoneId);
            Need(zone.FinalBalance is not null,"H5056_SOURCE","zone must have closed service-separated H5056 balance");
            var ownLedger=new H5050EnergyCarrierLedger(new [] {
                new H5050MonthlyEnergyFlow(H5050EnergyUse.SpaceHeating,indices.Single(x=>x.flow.Use==H5050EnergyUse.SpaceHeating).flow.Carrier,
                    zone.FinalBalance!.HeatingComponentKilowattHours,"H5056_VERIFIED_ZONE:"+candidate.ZoneId),
                new H5050MonthlyEnergyFlow(H5050EnergyUse.DomesticHotWater,indices.Single(x=>x.flow.Use==H5050EnergyUse.DomesticHotWater).flow.Carrier,
                    zone.FinalBalance.DhwComponentKilowattHours,"H5056_VERIFIED_ZONE:"+candidate.ZoneId)
            });
            var ownH5056=h5056 with{Zones=Array.AsReadOnly(new[]{zone})};
            var verified=Apply(ownLedger,ownH5056,new[]{candidate},scenario);
            perZoneProof.AddRange(verified.DistrictEnergyBoundaryEvidence);
            for(var m=0;m<12;m++)
            {
                hValues[m]+=zone.FinalBalance.HeatingComponentKilowattHours[m];
                wValues[m]+=zone.FinalBalance.DhwComponentKilowattHours[m];
            }
        }
        foreach(var month in Enumerable.Range(0,12))
        {
            Need(Close(indices.Single(x=>x.flow.Use==H5050EnergyUse.SpaceHeating).flow.EnergyKilowattHours[month],hValues[month]) &&
                 Close(indices.Single(x=>x.flow.Use==H5050EnergyUse.DomesticHotWater).flow.EnergyKilowattHours[month],wValues[month]),
                 "H5050_METER","sum of exact, zone-meter-verified monthly services differs from aggregate H5050 district rows");
        }
        // No external plant energy, pumping, primary factors or CHP electricity is entered
        // into this building-side ledger, and other non-district rows are byte-for-byte unchanged.
        var flows=ledger.Flows.ToArray();
        foreach(var (flow,index) in indices)
            flows[index]=flow with{Carrier=legal,
                SourceId=flow.SourceId+"; EN15316-4-5:2017/6E4/MULTIZONE_NATIONAL_VERIFIED/"+
                    string.Join(",",selected.Select(x=>x.ZoneId).OrderBy(x=>x,StringComparer.Ordinal))};
        return ledger with{Flows=Array.AsReadOnly(flows),
            DistrictEnergyBoundaryEvidence=Array.AsReadOnly(perZoneProof.ToArray())};
    }

}
