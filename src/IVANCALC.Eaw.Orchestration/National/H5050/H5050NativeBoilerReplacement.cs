using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Verified same-scenario generator-only candidate, emitted from committed
/// EN15316-4-1 physical hours. Never authored as a separate user energy input.</summary>
public sealed record H5050NativeBoilerCandidate(
    H5050ScenarioKind Scenario,string SystemId,string GeneratorId,string ZoneId,
    H5050EnergyCarrier Carrier,MonthlyValues<EnergyKWh> GeneratorUsefulKilowattHours,
    MonthlyValues<EnergyKWh> FuelKilowattHours,
    MonthlyValues<EnergyKWh> GenerationAuxiliaryElectricityKilowattHours,string Source);

/// <summary>In-place replacement of ONE native H5056 source-owned boiler component
/// within the existing H5050 carrier ledger. The ordinary H5050 scenario calculator
/// subsequently computes EEB/PEB/CO2; no post-hoc energy metric patching.</summary>
public static class H5050NativeBoilerReplacement
{
    private static bool Close(double a,double b) => double.IsFinite(a) && double.IsFinite(b) &&
        Math.Abs(a-b)<=1e-7*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));

    public static H5050EnergyCarrierLedger Apply(H5050EnergyCarrierLedger ledger,
        IReadOnlyList<H5056ZoneHeatingDhwSystemResult> zones,
        IReadOnlyList<H5050NativeBoilerCandidate>? candidates,H5050ScenarioKind scenario)
    {
        if(candidates is null || candidates.Count==0)return ledger;
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(zones);
        var selected=candidates.Where(c=>c.Scenario==scenario).ToArray();
        if(selected.Length==0)return ledger;
        if(selected.GroupBy(x=>(x.SystemId,x.GeneratorId,x.ZoneId)).Any(g=>g.Count()>1))
            throw new InvalidOperationException("EN4-6A4-300: duplicate native boiler posting claim in scenario");
        var flows=ledger.Flows.ToList();
        var used=new HashSet<int>();
        foreach(var c in selected)
        {
            if(string.IsNullOrWhiteSpace(c.SystemId)||string.IsNullOrWhiteSpace(c.GeneratorId)||
                string.IsNullOrWhiteSpace(c.ZoneId)||!c.Source.StartsWith("EN15316-4-1:PHYSICAL_VERIFIED:",StringComparison.Ordinal)||
                c.Carrier is not (H5050EnergyCarrier.GaseousFossil or H5050EnergyCarrier.LiquidFossil
                    or H5050EnergyCarrier.SolidBiogenic))
                throw new InvalidOperationException("EN4-6A4-301: invalid or unsupported verified physical boiler source");
            foreach(var value in c.GeneratorUsefulKilowattHours.ToArray().Concat(c.FuelKilowattHours.ToArray())
                         .Concat(c.GenerationAuxiliaryElectricityKilowattHours.ToArray()))
                if(!double.IsFinite(value)||value<0)
                    throw new InvalidOperationException("EN4-6A4-302: invalid source-sourced monthly generation amount");
            var sourceZones=zones.Where(z=>z.ZoneId.Value==c.ZoneId).ToArray();
            if(zones.Count(z=>z.NativeGeneratorIdentity is { } owner &&
                    owner.SystemId==c.SystemId && owner.GeneratorId==c.GeneratorId)>1)
                throw new InvalidOperationException("EN4-6A4-309: shared multi-zone generator requires native zone allocations; single-zone replacement forbidden");
            if(sourceZones.Length!=1 || sourceZones[0].NativeGeneratorIdentity is not { } id ||
               id.SystemId!=c.SystemId || id.GeneratorId!=c.GeneratorId ||
               !id.ServesHeating || id.ServesDhw ||
               !sourceZones[0].Readiness.NormativelyClosed ||
               !sourceZones[0].CompleteHeatingEnergyDemandCalculated ||
               sourceZones[0].HeatingGeneration is not { } generation)
                throw new InvalidOperationException("EN4-6A4-303: H5056 source is not an exclusive normatively closed space-heating boiler");
            for(var m=0;m<12;m++)
                if(!Close(generation.RequiredHeatingEnergy[m],c.GeneratorUsefulKilowattHours[m]))
                    throw new InvalidOperationException($"EN4-6A4-304: physical boiler output disagrees with H5056 generation input at month {m+1}");
            var matches=flows.Select((f,i)=>(f,i)).Where(t=>t.f.NativeGeneratorComponents.Any(x=>
                x.SystemId==c.SystemId && x.GeneratorId==c.GeneratorId && x.ZoneId==c.ZoneId &&
                x.Service==H5050EnergyUse.SpaceHeating && x.Carrier==c.Carrier &&
                x.SingleGeneratorTopologyVerified && x.H5056NormativeSourceClosed)).ToArray();
            if(matches.Length!=1 || !used.Add(matches[0].i) || matches[0].f.Use!=H5050EnergyUse.SpaceHeating ||
               matches[0].f.Carrier!=c.Carrier || matches[0].f.IsExport)
                throw new InvalidOperationException("EN4-6A4-305: no unique source-native H5056 generator fuel row");
            var (oldFuel,index)=matches[0];
            flows[index]=oldFuel with {
                EnergyKilowattHours=c.FuelKilowattHours,
                SourceId=oldFuel.SourceId+"; EN15316-4-1:PHYSICAL_VERIFIED:"+c.SystemId+"/"+c.GeneratorId,
                NativeGeneratorComponents=oldFuel.NativeGeneratorComponents.Select(x=>x with {
                    MonthlyKilowattHours=c.FuelKilowattHours,
                    NormativeSource=x.NormativeSource+"; EN15316-4-1 accepted replacement" }).ToArray()
            };
            // H5056 generation-only auxiliary is one source component, NOT the entire
            // heating/distribution/storage auxiliary carrier row. Replace only its share.
            var auxCandidates=flows.Select((f,i)=>(f,i)).Where(t=>t.f.Use==H5050EnergyUse.HeatingAuxiliary &&
                t.f.Carrier==H5050EnergyCarrier.Electricity && !t.f.IsExport &&
                t.f.NativeAuxiliaryComponents.Any(x=>x.SourceComponentPath==
                    $"H5056/{c.ZoneId}/HEATING_GENERATION")).ToArray();
            if(auxCandidates.Length>1)
                throw new InvalidOperationException("EN4-6A4-306: duplicated source-native generation auxiliary component");
            if(auxCandidates.Length==1)
            {
                var (original,i)=auxCandidates[0];
                var sourceComp=original.NativeAuxiliaryComponents.Single(x=>x.SourceComponentPath==
                    $"H5056/{c.ZoneId}/HEATING_GENERATION");
                var values=Enumerable.Range(0,12).Select(m=>original.EnergyKilowattHours[m]
                    -sourceComp.MonthlyKilowattHours[m]+c.GenerationAuxiliaryElectricityKilowattHours[m]).ToArray();
                if(values.Any(x=>x< -1e-7||!double.IsFinite(x)))
                    throw new InvalidOperationException("EN4-6A4-307: replacing auxiliary would violate carrier conservation");
                var newComponents=original.NativeAuxiliaryComponents.Select(x=>x.SourceComponentPath==sourceComp.SourceComponentPath
                    ? x with { MonthlyKilowattHours=c.GenerationAuxiliaryElectricityKilowattHours,
                        NormativeSource=x.NormativeSource+"; EN15316-4-1 verified generator only" }
                    : x).ToArray();
                var parent=new MonthlyValues<EnergyKWh>(values.Select(v=>Math.Max(0,v)));
                H5050NativeAuxiliaryProvenance.Validate(parent,newComponents);
                flows[i]=original with { EnergyKilowattHours=parent,
                    SourceId=original.SourceId+"; EN15316-4-1 generation auxiliary component replaced",
                    NativeAuxiliaryComponents=newComponents };
            }
            else if(c.GenerationAuxiliaryElectricityKilowattHours.AnnualSum>1e-12)
            {
                // No prior source component: do not invent evidence that an existing
                // generic H5056 auxiliary row excludes boiler electrical devices.
                throw new InvalidOperationException("EN4-6A4-308: H5056 boiler auxiliary source component missing; posting blocked");
            }
        }
        return new H5050EnergyCarrierLedger(flows.AsReadOnly()) {
            PhotovoltaicMaximumCoverageFraction=ledger.PhotovoltaicMaximumCoverageFraction,
            PhotovoltaicElectricalStoragePresent=ledger.PhotovoltaicElectricalStoragePresent,
            PhotovoltaicAllocationSourceClosed=ledger.PhotovoltaicAllocationSourceClosed,
            PhotovoltaicAllocationSourceNote=ledger.PhotovoltaicAllocationSourceNote
        };
    }
}
