using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
namespace IVANCALC.Eaw.Orchestration;

/// <summary>Source-open pre-generator and carrier handoff. No H5050 scenario, no statutory posting.
/// Shared boiler generation is deliberately not calculated once per zone.</summary>
public static class H505xSharedServiceHandoff
{
    public sealed record HeatingBranch(string ZoneId,string VentilationId,H5056AirHeatingCalculation AirHeating);
    public sealed record Receipt(string OwnerId,IReadOnlyList<HeatingBranch> HeatingBranches,
        IReadOnlyList<H5050MonthlyEnergyFlow> CandidateCarrierRows,IReadOnlyList<string> Blockers)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public H5056SharedHeatingGeneration.Receipt? SharedHeating {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public H5056SharedHeatingUpstream.Receipt? UpstreamHeating {get;init;}
        public bool SourceInputsClosed=>false;
        public bool StatutoryAdmission=>false;
    }
    internal static Receipt Build(EawCalculationRequest request,H5057SharedVvsResult vvs,H5057RltResult template,H5058SharedCoolingReceipt? cooling)
    {
        var owner=request.RltDefinitions.First().SharedFanOwner!.OwnerKey;
        var blockers=new List<string>{"H5057_SHARED_SOURCE_OPEN", "H5056_SHARED_HEATING_DHW_GENERATION_NOT_SETTLED", "H5050_INDEPENDENT_SIX_STATE_SOURCE_OPEN"};
        var heat=new List<HeatingBranch>();var rows=new List<H5050MonthlyEnergyFlow>();
        H5056SharedHeatingGeneration.Receipt? sharedHeating=null;
        H5056SharedHeatingUpstream.Receipt? upstreamHeating=null;
        Receipt Finish()=>new(owner,heat.ToArray(),rows.ToArray(),blockers.ToArray()){SharedHeating=sharedHeating,UpstreamHeating=upstreamHeating};
        if(!vvs.Converged||vvs.TreatmentMonths is not {} treatment){blockers.Add("H5057_TREATMENT_UNAVAILABLE");return Finish();}
        if(!vvs.PeriodLoadsCompatible)blockers.Add("H5057_PERIOD_LOAD_CONFLICT");
        if(vvs.PeriodMonths.Any(m=>m.CapacityLimited))blockers.Add("H5057_BRANCH_CAPACITY_LIMITED");
        var months=Enumerable.Range(0,12).ToArray();
        var fan=vvs.CommonFanMonths.OrderBy(x=>x.Month).ToArray();
        if(!fan.Select(x=>x.Month).SequenceEqual(months)||fan.Any(x=>Math.Abs(x.SupplyKwh+x.ExtractKwh-x.Allocations.Sum(a=>a.HeatingKwh+a.CoolingKwh))>1e-8))
            throw new InvalidOperationException("HF2C invalid common fan allocation.");
        MonthlyValues<EnergyKWh> M(Func<int,double> f)=>new(months.Select(f));
        void Add(H5050EnergyUse use,H5050EnergyCarrier carrier,MonthlyValues<EnergyKWh> values,string suffix)
        {
            if(values.ToArray().Any(v=>!double.IsFinite(v)||v<0))throw new InvalidOperationException("HF2C invalid energy for "+suffix);
            if(values.AnnualSum>0)rows.Add(new(use,carrier,values,"HF2C-NONPOSTING:"+owner+":"+suffix));
        }
        var projected=template.Zones.Select(z=>{
            var t=treatment.Where(x=>x.ZoneId==z.ZoneId.Value&&x.VentilationId==z.VentilationId.Value).OrderBy(x=>x.Month).ToArray();
            if(!t.Select(x=>x.Month).SequenceEqual(months))throw new InvalidOperationException("HF2C treatment roster mismatch.");
            return z with{UsefulHeatingConditioning=M(m=>t[m].Treatment.Conditioning.HeatingEnergy),
                AirHeatingDemandCorrection=M(m=>t[m].Treatment.HeatingCorrectionKwh),
                UsefulHumidification=M(m=>t[m].Treatment.Conditioning.SteamEnergy),SourceInputsClosed=false};
        }).ToArray();
        // Pre-generator Eq104 appears inside Eq179 and Eq188. Do not separately add it to fuel.
        try
        {
            foreach(var z in projected)
            {
                var d=request.RltDefinitions.Single(d=>d.VentilationId==z.VentilationId);
                var a=H5056AirHeatingCalculator.ResolveSharedNonPosting(z,d);
                heat.Add(new(z.ZoneId.Value,z.VentilationId.Value,a));
            }
        }
        catch(InvalidOperationException ex){heat.Clear();blockers.Add("H5056_AIR_HEATING_TOPOLOGY_HOLD: "+ex.Message);}
        // A post-local inlet is an upstream calculated receipt, never inferred from B8110
        // useful loads (which may already include RLT and recoverable heat).
        var inletSource=request.SharedHeatingInletSource;
        if(request.SharedHeatingUpstreamSource is not null||request.SharedHeatingPhysicalSource is not null)
        {
            try
            {
                if(inletSource is not null||request.SharedHeatingUpstreamSource is not null&&request.SharedHeatingPhysicalSource is not null)throw new InvalidOperationException("competing upstream and explicit energy inlets");
                if(request.Project.ExternalBalanceTransfers.ZoneTransfers.Any(t=>t.RecoverableDomesticHotWaterLosses.AnnualSum!=0)||request.PreBalanceTransfers.ExternalBalanceTransfers.ZoneTransfers.Any(t=>t.RecoverableDomesticHotWaterLosses.AnnualSum!=0))
                    throw new InvalidOperationException("competing external DHW recovery source");
                if(heat.Count!=projected.Length||vvs.CoupledPeriods is not {ExecutableHeatingPeriodClosed:true} periods)
                    throw new InvalidOperationException("missing source-resolved indirect air topology or coupled periods");
                var profiles=new IVANCALC.Eaw.Normative.At2025.UsageProfiles.At2025UsageProfileService(new IVANCALC.Eaw.Normative.At2025.Climate.At2025ClimateDataRepository());
                var thermal=request.Project.UseZones.Select(z=>{var p=z.ResolveUsageProfile(profiles);return new H5056SharedHeatingUpstream.ZoneInput(periods.Zones.Single(t=>t.ZoneId==z.Id),z.ConditionedGrossFloorAreaSquareMetres,H5056HeatingDhwCalculator.ResolveZoneReferenceArea(request.Project,z),p.HeatingSetpointCelsius,p.DailyHeatingHours);}).ToArray();
                var upstream=request.SharedHeatingUpstreamSource??H5056SharedHeatingUpstream.Bind(request.SharedHeatingPhysicalSource!,thermal);
                if(upstream.Generation.AhuOwnerId!=owner)throw new InvalidOperationException("competing shared AHU owner");
                upstreamHeating=H5056SharedHeatingUpstream.Calculate(upstream,thermal,heat.Select(b=>new H5056SharedHeatingGeneration.AirInlet(b.ZoneId,b.AirHeating)).ToArray());
                inletSource=H5056SharedHeatingUpstream.Materialize(upstream,upstreamHeating);
            }
            catch(InvalidOperationException ex){inletSource=null;blockers.Add("H5056_SHARED_UPSTREAM_HOLD: "+ex.Message);}
            catch(ArgumentException ex){inletSource=null;blockers.Add("H5056_SHARED_UPSTREAM_HOLD: "+ex.Message);}
        }
        if(inletSource is {} inlet)
        {
            try
            {
                if(inlet.AhuOwnerId!=owner||heat.Count!=projected.Length||
                    !inlet.LocalInlets.Select(x=>x.Owner.ZoneId.Value).ToHashSet().SetEquals(projected.Select(z=>z.ZoneId.Value)))
                    throw new InvalidOperationException("HF2C HF1 shared heating owner/topology roster mismatch");
                // Reject inconsistent declared generator classifications rather than substitute the inlet.
                foreach(var d in request.HeatingDhwDefinitions)
                {
                    if(d.NativeGeneratorIdentity is {} id && (id.GeneratorId!=inlet.GeneratorId||!id.ServesHeating||id.ServesDhw) ||
                        d.GeneratorClassification is {} c && c!=inlet.Generator)
                        throw new InvalidOperationException("HF2C HF1 competing generator source");
                }
                sharedHeating=H5056SharedHeatingGeneration.Calculate(inlet,heat.Select(b=>new H5056SharedHeatingGeneration.AirInlet(b.ZoneId,b.AirHeating)).ToArray());
                Add(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.GaseousFossil,sharedHeating.GasFuel,"COMMON_BOILER:"+sharedHeating.GeneratorId);
                Add(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,sharedHeating.BurnerAuxiliary,"COMMON_BURNER:"+sharedHeating.GeneratorId);
                Add(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,sharedHeating.LocalAuxiliary,"LOCAL_HEATING_AUXILIARIES:"+sharedHeating.GeneratorId);
                blockers.Remove("H5056_SHARED_HEATING_DHW_GENERATION_NOT_SETTLED");
                blockers.Add("H5056_SHARED_HEATING_INLET_AND_RECOVERY_SOURCE_OPEN");
            }
            catch(InvalidOperationException ex){blockers.Add("H5056_SHARED_GENERATION_HOLD: "+ex.Message);}
        }
        // Common fan split, exactly once: QLF,h (H5056 Eq244) and QLF,c (H5058 Eq61).
        var heatingFan=M(m=>fan[m].Allocations.Sum(a=>a.HeatingKwh));
        var coolingFan=M(m=>fan[m].Allocations.Sum(a=>a.CoolingKwh));
        Add(H5050EnergyUse.Ventilation,H5050EnergyCarrier.Electricity,heatingFan,"HEATING_PERIOD_AIR_TRANSPORT");
        Add(H5050EnergyUse.Ventilation,H5050EnergyCarrier.Electricity,coolingFan,"COOLING_PERIOD_AIR_TRANSPORT");
        var humidifier=request.RltDefinitions[0].Humidifier;
        if(humidifier is {Kind:H5057HumidifierKind.Steam,SourceInputsClosed:true,SteamTechnology:not null} && request.RltDefinitions.All(d=>d.Humidifier==humidifier))
        {
            var steam=H5056HumidificationCatalog.ResolveTable62(humidifier.SteamTechnology.Value);
            H5050EnergyCarrier? carrier=steam.Carrier switch{H5056HumidificationFinalEnergyCarrier.Electricity=>H5050EnergyCarrier.Electricity,H5056HumidificationFinalEnergyCarrier.GaseousFossil=>H5050EnergyCarrier.GaseousFossil,H5056HumidificationFinalEnergyCarrier.LiquidFossil=>H5050EnergyCarrier.LiquidFossil,_=>null};
            if(carrier is {} k)Add(H5050EnergyUse.Humidification,k,M(m=>H5056NormativeEquationKernel.SteamHumidificationFinalEnergy(projected.Sum(z=>z.UsefulHumidification[m]),steam.EndEnergyFactor)),"STEAM_EQ259");
            else blockers.Add("H5056_STEAM_CARRIER_UNMAPPED");
        }
        else blockers.Add("H5056_HUMIDIFICATION_SOURCE_OPEN");
        if(cooling is not null)
        {
            if(cooling.PeriodChecks.Any(p=>p.PositiveLoadWithoutPeriod))blockers.Add("H5058_PERIOD_LOAD_CONFLICT");
            if(cooling.PeriodChecks.Any(p=>p.UnallocatedKwh>1e-8))blockers.Add("H5058_UNALLOCATED_COOLING");
            if(cooling.CapacityChecks.Any(c=>c.MinimumShortfallKwh>1e-8))blockers.Add("H5058_GENERATOR_CAPACITY_SHORTFALL");
            if(cooling.IndependentPumpSettlement?.Circuits.Any(p=>p.Ledger.MonthlyLoadFactor.ToArray().Any(b=>b>1+1e-8))==true ||
               cooling.Auxiliary?.Pumps.StaticCircuit.MonthlyLoadFactor.ToArray().Any(b=>b>1+1e-8)==true ||
               cooling.Auxiliary?.Pumps.RltCircuit.MonthlyLoadFactor.ToArray().Any(b=>b>1+1e-8)==true)blockers.Add("H5058_PUMP_CAPACITY_LIMITED");
        }
        var final=cooling?.IndependentFinal??cooling?.Auxiliary?.Final;
        if(final is null)blockers.Add("H5058_EQ61_SOURCE_INCOMPLETE");
        else
        {
            // Same component separation as existing ToH5050Transfer. No fake zone or duplicate cooling fan.
            if(final.MonthlyAbsorptionMachineHeat.AnnualSum!=0||final.MonthlyDistrictCoolingEnergy.AnnualSum!=0)
                blockers.Add("H5058_NONCOMPRESSION_CARRIER_NOT_BOUND");
            else
            {
                var auxiliary=H5050EquationKernel.Sum(final.MonthlyHeatRejectionElectricity,final.MonthlyRltPumpElectricity,final.MonthlyStaticPumpElectricity,final.MonthlyRoomFanElectricity);
                if(months.Any(m=>Math.Abs(final.MonthlyAirTransportCoolingElectricity[m]-coolingFan[m])>1e-8||Math.Abs(final.MonthlyCoolingEnergyDemand[m]-final.MonthlyCompressionMachineElectricity[m]-auxiliary[m]-coolingFan[m])>1e-8))
                    throw new InvalidOperationException("HF2C H5058 Eq61 to common carrier boundary does not close.");
                Add(H5050EnergyUse.Cooling,H5050EnergyCarrier.Electricity,final.MonthlyCompressionMachineElectricity,"CHILLER:"+cooling!.GeneratorId);
                Add(H5050EnergyUse.Cooling,H5050EnergyCarrier.Electricity,auxiliary,"COOLING_AUXILIARIES:"+cooling.GeneratorId);
            }
        }
        return Finish();
    }
}
