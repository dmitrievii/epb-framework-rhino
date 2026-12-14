using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Epb.Core.TechnicalSystems;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Source-exact, non-authorable reporting candidate from the executed full-year
/// ISO52016/EN15316-4-8 hourly chain. It is never a second source of building heat demand.</summary>
public sealed record H5050NativeEn48HeatingCandidate(
    H5050ScenarioKind Scenario, string SystemSetId, string HeaterId, string ZoneId,
    H5050EnergyCarrier FuelCarrier, En48NativeHourlyGenerationLedger Hourly,
    MonthlyValues<EnergyKWh> GeneratorDirectRoomHeat,
    MonthlyValues<EnergyKWh> FuelInput,
    MonthlyValues<EnergyKWh> GeneratorAuxiliaryElectricity,
    string FrozenGeneratorReceipt);

public static class H5050NativeEn48HeatingCoupling
{
    private static void Need(bool ok,string code,string message)
    { if(!ok) throw new InvalidOperationException("EN48-6F3-"+code+": "+message); }
    private static bool Close(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&
        Math.Abs(a-b)<=1e-8*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));
    private static bool Real(H5050ScenarioKind s)=>s is
        H5050ScenarioKind.RealSiteClimate or H5050ScenarioKind.RealReferenceClimate;
    private static string Climate(H5050ScenarioKind s)=>s==H5050ScenarioKind.RealSiteClimate?"SITE":"REFERENCE";
    private static void CheckMonthly(MonthlyValues<EnergyKWh> m)
    { Need(m is not null && m.ToArray().All(x=>double.IsFinite(x)&&x>=0),"INVALID_MONTHLY","nonnegative finite energy required"); }
    private static void CheckCandidate(H5050NativeEn48HeatingCandidate c)
    {
        ArgumentNullException.ThrowIfNull(c);
        Need(Real(c.Scenario) && !string.IsNullOrWhiteSpace(c.ZoneId) &&
             !string.IsNullOrWhiteSpace(c.SystemSetId) && !string.IsNullOrWhiteSpace(c.HeaterId) &&
             c.FrozenGeneratorReceipt.StartsWith("ZONE_MANAGER:",StringComparison.Ordinal),
             "CANDIDATE_ID","source and physical identity required");
        var h=c.Hourly ?? throw new InvalidOperationException("EN48-6F3-NULL_LEDGER");
        Need(h.SourceBoundary==En15316Part48NativeHourlyCoupling.EvidenceBoundary &&
             h.RoomId==c.ZoneId && h.SystemSetId==c.SystemSetId && h.ClimateScenarioId==Climate(c.Scenario) &&
             h.Hours.Count==(DateTime.IsLeapYear(h.Year)?8784:8760),
             "HOURLY_OWNER","validated ISO source, calendar and zone required");
        Need(c.FuelCarrier is H5050EnergyCarrier.GaseousFossil or H5050EnergyCarrier.LiquidFossil or
             H5050EnergyCarrier.SolidBiogenic,"FUEL_CARRIER","nationally recognized fuel classification required");
        Need(h.Hours.All(x=>x.HeaterId==c.HeaterId && x.RoomId==c.ZoneId &&
            x.Iso52016SourceReceipt.StartsWith("ISO52016:",StringComparison.Ordinal)) &&
            h.Hours.Select(x=>x.HourOfYear).Distinct().Count()==h.Hours.Count,
            "DEVICE_HOURS","exclusive single heater, unique calendar receipt required");
        // Audit the complete hourly ledger rather than trusting its precomputed
        // monthly summary. The national H5056 source is never an editable monthly
        // total and hour/month re-ordering must not silently change ownership.
        var actual=new double[6,12];
        var jan1=new DateTime(h.Year,1,1);
        foreach(var hour in h.Hours)
        {
            Need(hour.HourOfYear>=0 && hour.HourOfYear<h.Hours.Count &&
                 hour.Month==jan1.AddHours(hour.HourOfYear).Month,
                 "CALENDAR_MONTH","hour/day/month ownership mismatch");
            var vals=new[]{hour.Iso52016IdealHeatingKwh,hour.ActualDirectRoomHeatKwh,
                hour.AvailableWaterHeatKwh,hour.FuelEnergyKwh,
                hour.OwnedGeneratorAuxiliaryElectricityKwh,hour.UnmetDirectRoomHeatKwh};
            Need(vals.All(v=>double.IsFinite(v)&&v>=-1e-9),
                "NONFINITE_HOUR","hourly physical energy must be finite and nonnegative");
            for(int k=0;k<6;k++) actual[k,hour.Month-1]+=vals[k];
        }
        var listed=new[]{h.MonthlyIsoHeatingKwh,h.MonthlyDirectRoomHeatKwh,
            h.MonthlyWaterHeatAvailableKwh,h.MonthlyFuelInputKwh,
            h.MonthlyGeneratorAuxElectricityKwh,h.MonthlyUnmetRoomHeatKwh};
        Need(listed.All(x=>x is {Count:12}),"MONTHLY_DIMENSION","twelve monthly values required");
        for(int k=0;k<6;k++)
            for(int m=0;m<12;m++)
                Need(Close(actual[k,m],listed[k][m]),"HOURLY_MONTHLY_BALANCE",
                    "no independent national posting of an unaudited monthly summary");
        // No water credit to this building room or a second hydronic generation ledger.
        Need(h.AnnualWaterHeatAvailableKwh<=1e-9,"WATER_HOLD",
            "water-connected stove requires separate storage/H5056 water acceptance and cannot post as direct-room generation");
        Need(h.AnnualUnmetRoomHeatKwh<=1e-7,"UNMET_HOLD",
            "unmet room demand cannot be certified as H5056 fully delivered heat");
        CheckMonthly(c.GeneratorDirectRoomHeat);CheckMonthly(c.FuelInput);CheckMonthly(c.GeneratorAuxiliaryElectricity);
        for(int i=0;i<12;i++)
        {
            Need(Close(c.GeneratorDirectRoomHeat[i],h.MonthlyDirectRoomHeatKwh[i]) &&
                 Close(c.FuelInput[i],h.MonthlyFuelInputKwh[i]) &&
                 Close(c.GeneratorAuxiliaryElectricity[i],h.MonthlyGeneratorAuxElectricityKwh[i]),
                 "MONTHLY_REPLAY","candidate cannot replace independently calculated hourly source totals");
        }
    }
    /// <summary>Both real climates must be independently executed; no copying site kWh
    /// to reference. Physical device, system, zone and carrier identity remains fixed.</summary>
    public static void ValidateClimatePair(IReadOnlyList<H5050NativeEn48HeatingCandidate> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        foreach(var c in candidates)CheckCandidate(c);
        if(candidates.Count==0)return;
        foreach(var g in candidates.GroupBy(c=>(c.SystemSetId,c.HeaterId,c.ZoneId)))
        {
            Need(g.Count()==2 && g.Select(x=>x.Scenario).Distinct().Count()==2 &&
                 g.Any(x=>x.Scenario==H5050ScenarioKind.RealSiteClimate) &&
                 g.Any(x=>x.Scenario==H5050ScenarioKind.RealReferenceClimate) &&
                 g.Select(x=>(x.FuelCarrier,x.FrozenGeneratorReceipt)).Distinct().Count()==1,
                 "CLIMATE_PAIR","both real-climate hourly candidates must use the same physical frozen heater");
        }
        Need(candidates.GroupBy(x=>(x.Scenario,x.ZoneId)).All(g=>g.Count()==1),
            "MULTI_HEATER_HOLD","multi-device H5056 carrier topology requires separate verified source components");
    }

    /// <summary>Strict source-exact H5056/H5050 verification and non-additive evidence annotation.
    /// Absent matching provenance => no posting; never creates extra fuel or auxiliary rows.</summary>
    public static H5050EnergyCarrierLedger Apply(
        H5050EnergyCarrierLedger ledger, IReadOnlyList<H5056ZoneHeatingDhwSystemResult> zones,
        IReadOnlyList<H5050NativeEn48HeatingCandidate> all,H5050ScenarioKind scenario)
    {
        ArgumentNullException.ThrowIfNull(ledger);ArgumentNullException.ThrowIfNull(zones);
        ArgumentNullException.ThrowIfNull(all);
        var selected=all.Where(x=>x.Scenario==scenario).ToArray();
        if(selected.Length==0)return ledger;
        Need(Real(scenario),"SCENARIO","benchmark/reference ventilation is not a physical native generator");
        var flows=ledger.Flows.ToList();
        var usedFuel=new HashSet<int>();var usedAux=new HashSet<int>();
        foreach(var c in selected)
        {
            CheckCandidate(c);
            var matches=zones.Where(z=>z.ZoneId.Value==c.ZoneId).ToArray();
            Need(matches.Length==1,"H5056_ZONE","exact H5056 heating owner required");
            var zone=matches[0];
            var id=zone.NativeGeneratorIdentity;
            Need(id is not null && id.SystemId==c.SystemSetId && id.GeneratorId==c.HeaterId &&
                id.ServesHeating && !id.ServesDhw && zone.Readiness.NormativelyClosed &&
                zone.CompleteHeatingEnergyDemandCalculated &&
                (zone.En48NativeGenerationSource is not null
                    ? zone.En48NativeGenerationSource.GeneratorId==c.HeaterId &&
                      zone.En48NativeGenerationSource.SystemId==c.SystemSetId &&
                      zone.RequiredHeatingGeneratorInletKilowattHours is not null
                    : zone.HeatingGeneration is not null) &&
                zone.PhysicalHeatingGeneration is null,"H5056_IDENTITY",
                "single source-owned heating-only generator lineage required; cannot claim a DHW/hydronic/shared plant");
            // Generator inlet == direct room heat only for a verified loss-free direct-room boundary.
            for(int m=0;m<12;m++)
                Need(Close(zone.En48NativeGenerationSource is not null
                    ? zone.RequiredHeatingGeneratorInletKilowattHours![m]
                    : zone.HeatingGeneration!.RequiredHeatingEnergy[m],
                    c.GeneratorDirectRoomHeat[m]),
                    "H5056_DELIVERY","H5056 inlet and EN48 direct room delivery differ; emitter, duct or distribution losses are unresolved");
            var source=flows.Select((f,i)=>(f,i)).Where(x=>
                !x.f.IsExport && x.f.Use==H5050EnergyUse.SpaceHeating && x.f.Carrier==c.FuelCarrier &&
                x.f.NativeGeneratorComponents.Any(g=>g.SystemId==c.SystemSetId &&
                    g.GeneratorId==c.HeaterId && g.ZoneId==c.ZoneId &&
                    g.Service==H5050EnergyUse.SpaceHeating && g.Carrier==c.FuelCarrier &&
                    g.SingleGeneratorTopologyVerified && g.H5056NormativeSourceClosed)).ToArray();
            Need(source.Length==1 && usedFuel.Add(source[0].i),"FUEL_ROW",
                "H5050 existing source-exact fuel row must be unique");
            // H5056 is the national source of final energy. Stage6F3 may prove and
            // annotate exactly the SAME energy, not silently change H5050 while
            // leaving an inconsistent H5056 HEB/HTEB ledger behind.
            Need(zone.Ledger is not null,"H5056_LEDGER","missing national source energy ledger");
            var nationalFuel=c.FuelCarrier switch {
                H5050EnergyCarrier.GaseousFossil=>zone.Ledger!.GenerationFinalEnergyGaseousHeating,
                H5050EnergyCarrier.LiquidFossil=>zone.Ledger!.GenerationFinalEnergyLiquidFossilHeating,
                H5050EnergyCarrier.SolidBiogenic=>zone.Ledger!.GenerationFinalEnergySolidBiogenicHeating,
                _=>throw new InvalidOperationException("EN48-6F3-NATIONAL_CARRIER_HOLD: carrier has no verified H5056 generation component")
            };
            for(int m=0;m<12;m++)
                Need(Close(nationalFuel[m],c.FuelInput[m]),"H5056_FUEL_REBASE_HOLD",
                    "hourly fuel differs from the authoritative H5056 generator final energy; full H5056 atomic energy rebase is required");
            var (fuel,iFuel)=source[0];
            for(int m=0;m<12;m++)
                Need(Close(fuel.EnergyKilowattHours[m],c.FuelInput[m]),"H5050_FUEL_REBASE_HOLD",
                    "H5050 source row must already conserve H5056's finalized fuel");
            Need(fuel.NativeGeneratorComponents.Count==1,"SHARED_FUEL_HOLD",
                "cannot substitute an aggregate multi-generator carrier row");
            flows[iFuel]=fuel with {
                EnergyKilowattHours=c.FuelInput,
                SourceId=fuel.SourceId+"; EN15316-4-8:HOURLY_VERIFIED:"+c.HeaterId,
                NativeGeneratorComponents=fuel.NativeGeneratorComponents.Select(n=>n with {
                    MonthlyKilowattHours=c.FuelInput,NormativeSource=n.NormativeSource+"; EN15316-4-8 hourly replacement"}).ToArray()
            };
            // Generation auxiliary only; preserve emission, storage and circulation components.
            var path=$"H5056/{c.ZoneId}/HEATING_GENERATION";
            var aux=flows.Select((f,i)=>(f,i)).Where(x=>!x.f.IsExport &&
                x.f.Use==H5050EnergyUse.HeatingAuxiliary && x.f.Carrier==H5050EnergyCarrier.Electricity &&
                x.f.NativeAuxiliaryComponents.Any(n=>n.SourceComponentPath==path)).ToArray();
            Need(aux.Length<=1,"DUPLICATE_AUX_ROW","duplicate H5056 generation auxiliary lineage");
            if(aux.Length==0)
            {
                Need(c.GeneratorAuxiliaryElectricity.AnnualSum<=1e-9,"AUX_OWNER_HOLD",
                    "no source-exact generator auxiliary component available; cannot add another electricity row");
                continue;
            }
            var (a,iAux)=aux[0];
            Need(usedAux.Add(iAux),"SHARED_AUX_ROW_HOLD","multiple generators claim one undivided auxiliary parent row");
            var n=a.NativeAuxiliaryComponents.Single(x=>x.SourceComponentPath==path);
            for(int m=0;m<12;m++)
                Need(Close(n.MonthlyKilowattHours[m],c.GeneratorAuxiliaryElectricity[m]),"H5056_AUX_REBASE_HOLD",
                    "existing H5056 auxiliary component differs from EN48; full atomic H5056 rebase required");
            var newEnergy=new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(m=>
                a.EnergyKilowattHours[m]-n.MonthlyKilowattHours[m]+c.GeneratorAuxiliaryElectricity[m]));
            Need(newEnergy.ToArray().All(x=>double.IsFinite(x)&&x>=-1e-8),"AUX_CONSERVATION",
                "auxiliary replacement would make non-generator consumption negative");
            newEnergy=new MonthlyValues<EnergyKWh>(newEnergy.ToArray().Select(x=>Math.Max(0,x)));
            var comps=a.NativeAuxiliaryComponents.Select(x=>x.SourceComponentPath==path
                ?x with {MonthlyKilowattHours=c.GeneratorAuxiliaryElectricity,
                   NormativeSource=x.NormativeSource+"; EN15316-4-8 hourly generator auxiliary"}:x).ToArray();
            H5050NativeAuxiliaryProvenance.Validate(newEnergy,comps);
            flows[iAux]=a with {EnergyKilowattHours=newEnergy,
                NativeAuxiliaryComponents=comps,SourceId=a.SourceId+"; EN15316-4-8 source-exact auxiliary"};
        }
        return ledger with { Flows=flows.AsReadOnly() };
    }
}
