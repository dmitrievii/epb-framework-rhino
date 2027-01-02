using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;

namespace IVANCALC.Eaw.Normative.At2025.H5058_1;

/// <summary>
/// Internal H 5058 cooling-system stage. Published H 5058-2 target vectors are validation-only.
/// Phase 3.24 materializes the source-exact H 5058-1:2025-10 Eq. (1)-(64) route as typed monthly/annual ledgers.
/// H 5058-2 target vectors remain validation-only and are never used by production calculations.
/// </summary>
public sealed partial class H5058CoolingCalculator
{
    public const string Eq1To18InterpretationProfile = "AT2025-H5058-EQ1-18-SOURCE-EXACT-v2";
    public const string Eq19To25InterpretationProfile = "AT2025-H5058-EQ19-25-SOURCE-EXACT-v1";
    public const string Eq26To31InterpretationProfile = "AT2025-H5058-EQ26-31-SOURCE-EXACT-v1";
    public const string Eq32To60InterpretationProfile = "AT2025-H5058-EQ32-60-SOURCE-EXACT-v1";
    public const string Eq61To64InterpretationProfile = "AT2025-H5058-EQ61-64-SOURCE-EXACT-v1";
    public const string Eq26MonthlyAllocationProfile = "AT2025-H5058-EQ26-MONTHLY-QCSTAR-SHARE-v1";

    public H5058CoolingResult Calculate(
        EawProject project,
        IReadOnlyList<H5058CoolingDefinition>? definitions,
        MonthlyDemandResult monthlyDemand,
        H5057RltResult? rlt,
        H5056HeatingDhwResult? heatingDhw = null,
        H5058ExecutionProfileKind executionProfile = H5058ExecutionProfileKind.ReconciledProduction,
        bool validationOnlyContext = false, bool allowConditionalCalendar=false)
        => CalculateCore(project, definitions, monthlyDemand, rlt, heatingDhw, executionProfile, validationOnlyContext, null,
            allowConditionalCalendar:allowConditionalCalendar);

    /// <summary>Non-posting national diagnostic: use the independently calculated DHW pre-balance
    /// instead of requiring successful downstream heating generation. No target data, no source admission.</summary>
    public H5058CoolingResult CalculateDiagnostic(EawProject project,
        IReadOnlyList<H5058CoolingDefinition> definitions, MonthlyDemandResult monthlyDemand,
        H5057RltResult? rlt, H5056DhwPreBalanceResult dhwPreBalance, H5058DiagnosticBoundary? boundary = null)
    {
        ArgumentNullException.ThrowIfNull(dhwPreBalance);
        if (!dhwPreBalance.IsCalculated || !monthlyDemand.Zones.Select(x => x.ZoneId).ToHashSet()
            .SetEquals(dhwPreBalance.Zones.Select(x => x.ZoneId)) ||
            dhwPreBalance.Zones.Select(x => x.ZoneId).Distinct().Count() != dhwPreBalance.Zones.Count)
            throw new ArgumentException("Diagnostic requires a complete unique DHW pre-balance for the same zones.");
        if (rlt is not null && (rlt.Zones.Select(x => x.ZoneId).Distinct().Count() != rlt.Zones.Count ||
            rlt.Zones.Any(x => !monthlyDemand.Zones.Any(z => z.ZoneId == x.ZoneId))))
            throw new ArgumentException("Diagnostic RLT must belong to unique matching demand zones.");
        var result = CalculateCore(project, definitions.Select(d => d with {SourceInputsClosed=false}).ToArray(),
            monthlyDemand, rlt, null, H5058ExecutionProfileKind.ReconciledProduction, true, dhwPreBalance, boundary);
        return result with { Diagnostics = result.Diagnostics.Append(new Diagnostic(
            "EAW-H5058-E5D5B-HOLD", DiagnosticSeverity.Error,
            "Diagnostic only: matched pre-balance is not evidence of source-closed heating or RLT. Final-energy posting prohibited.")).ToArray() };
    }

    /// <summary>One explicitly declared common compressor. Zone Eq.1-18, then Eq.19-25 once on combined load. Nonposting.</summary>
    public H5058SharedCoolingReceipt CalculateSharedDiagnostic(EawProject project,
        H5058CoolingDefinition definition, MonthlyDemandResult demand, H5057RltResult rlt,
        H5056DhwPreBalanceResult dhw, MonthlyValues<EnergyKWh>? commonCoolingFan = null)
    {
        ArgumentNullException.ThrowIfNull(dhw);
        return CalculateSharedCore(project,definition,demand,rlt,dhw,commonCoolingFan);
    }

    /// <summary>Source-derived heating-only installation explicitly has no DHW system or DHW
    /// recovery. Reuse the same Eq4–8 and allocation with the existing zero-DHW term, not a
    /// fabricated DHW pre-balance. Only the nonposting shared route is available.</summary>
    public H5058SharedCoolingReceipt CalculateSharedHeatingOnlyDiagnostic(EawProject project,
        H5058CoolingDefinition definition, MonthlyDemandResult demand, H5057RltResult rlt,
        H5056SharedHeatingUpstream.DeferredSource heatingOnly,H5056SharedHeatingUpstream.Receipt upstream,
        MonthlyValues<EnergyKWh> commonCoolingFan)
    {
        ArgumentNullException.ThrowIfNull(heatingOnly);ArgumentNullException.ThrowIfNull(upstream);
        var ids=demand.Zones.Select(z=>z.ZoneId).ToHashSet();
        if(!upstream.PartitionCompatible||heatingOnly.Circuits.Count!=ids.Count||upstream.Zones.Count!=ids.Count||
            !heatingOnly.Circuits.Select(c=>c.Owner.ZoneId).ToHashSet().SetEquals(ids)||
            heatingOnly.Circuits.Any(c=>c.Owner.ServesDhw||!c.Owner.ServesHeating||c.Owner.GeneratorId!=heatingOnly.GeneratorId)||
            !upstream.Zones.Select(z=>new ZoneId(z.ZoneId)).ToHashSet().SetEquals(ids)||
            upstream.Zones.Any(z=>!heatingOnly.Circuits.Any(c=>c.Owner.ZoneId.Value==z.ZoneId&&c.CircuitId==z.CircuitId&&c.PumpId==z.PumpId&&c.SourceId==z.SourceId))||
            project.ExternalBalanceTransfers.ZoneTransfers.Any(t=>t.RecoverableDomesticHotWaterLosses.ToArray().Any(v=>v!=0)))
            throw new ArgumentException("HF6: explicit heating-only installation and matching upstream receipt without competing DHW gains required.");
        return CalculateSharedCore(project,definition,demand,rlt,null,commonCoolingFan);
    }

    private static bool IsDirectRoomDx(EawProject project,H5058CoolingDefinition definition)
        => !(definition.CoolingTopology!=H5058CoolingTopology.StaticOrDecentralOnly ||
            definition.StaticCoolingSystem!=H5058StaticCoolingSystemKind.DirectExpansion ||
            definition.SystemKind!=H5058CoolingSystemKind.AirCooledRoomCompression ||
            definition.RltCoolingMedium!=H5058RltCoolingMediumKind.None ||
            definition.HeatRejectionKind!=H5058HeatRejectionKind.None ||
            definition.StaticPumpCircuit is not null || definition.RltPumpCircuit is not null || definition.IndependentPumps is not null ||
            definition.StaticCoolingPumpEnergyRatio!=0 || definition.RltCoolingPumpEnergyRatio!=0 ||
            definition.FinalEnergyCarrier!=H5050EnergyCarrier.Electricity || !definition.UseNormativeGenerationDefaults ||
            definition.AnnexBSharedHeatGeneratorId is not null || definition.DeclaredMonthlyRatedEer is not null ||
            project.VentilationDefinitions.Any(x=>x.Mode!=VentilationMode.Natural));

    /// <summary>Comparative common DX compressor: existing REF11F/REF12H12 positive-demand
    /// calendar and DX loss treatment. No statutory admission. The caller must supply
    /// the one resolved machine with its canonical owner ID and Annex-A/design rating.</summary>
    public H5058SharedCoolingReceipt CalculateSharedDxComparison(EawProject project,
        H5058CoolingDefinition definition, MonthlyDemandResult demand, H5056DhwPreBalanceResult dhw)
    {
        ArgumentNullException.ThrowIfNull(dhw);
        if(!IsDirectRoomDx(project,definition))
            throw new ArgumentException("HF5: comparative shared DX requires a single direct-expansion electric source and no competing RLT, heat rejection or hydronic equipment.");
        return CalculateSharedCore(project,definition,demand,null,dhw,MonthlyValues<EnergyKWh>.Zero,dxComparison:true);
    }

    public H5058SharedCoolingReceipt CalculateSharedDistrictInlet(EawProject project,H5058CoolingDefinition definition,
        MonthlyDemandResult demand,H5056DhwPreBalanceResult dhw)
    {
        if(definition.SystemKind!=H5058CoolingSystemKind.DistrictCooling ||
           definition.CoolingTopology!=H5058CoolingTopology.StaticOrDecentralOnly ||
           definition.RltCoolingMedium!=H5058RltCoolingMediumKind.None)
            throw new ArgumentException("Expected static district cooling without air cooling.");
        return CalculateSharedCore(project,definition,demand,null,dhw,null,district:true);
    }

    private H5058SharedCoolingReceipt CalculateSharedCore(EawProject project,
        H5058CoolingDefinition definition, MonthlyDemandResult demand, H5057RltResult? rlt,
        H5056DhwPreBalanceResult? dhw, MonthlyValues<EnergyKWh>? commonCoolingFan, bool dxComparison=false,bool district=false)
    {
        var zoneIds=demand.Zones.Select(z=>z.ZoneId).ToArray();
        if(zoneIds.Length==0||zoneIds.Distinct().Count()!=zoneIds.Length||
            definition.ZoneIds.Count!=zoneIds.Length||!definition.ZoneIds.ToHashSet().SetEquals(zoneIds)||
            (!district&&!dxComparison&&(rlt is null||rlt.Zones.Count!=zoneIds.Length||!rlt.Zones.Select(z=>z.ZoneId).ToHashSet().SetEquals(zoneIds)))||
            (dhw is not null&&(!dhw.IsCalculated||dhw.Zones.Count!=zoneIds.Length||!dhw.Zones.Select(z=>z.ZoneId).ToHashSet().SetEquals(zoneIds)))||
            (!district&&!dxComparison&&(definition.CoolingTopology is not (H5058CoolingTopology.CombinedRltAndStatic or H5058CoolingTopology.RltOnly)||
            definition.RltCoolingMedium is H5058RltCoolingMediumKind.None or H5058RltCoolingMediumKind.DirectExpansion or H5058RltCoolingMediumKind.FreeCoolingTower||
            definition.SystemKind is not (H5058CoolingSystemKind.WaterCooledCentralCompression or H5058CoolingSystemKind.RltPlusFanCoilCompression)))||
            definition.CapacityResolutionMode!=H5058CoolingCapacityResolutionMode.Declared||
            definition.GeneratorMachines is not {Count:1} machines||string.IsNullOrWhiteSpace(machines[0].Id)||
            !double.IsFinite(definition.NominalCoolingCapacityKilowatts)||definition.NominalCoolingCapacityKilowatts<=0||
            machines[0].NominalCoolingCapacityKilowatts!=definition.NominalCoolingCapacityKilowatts||
            (machines[0].SystemKind.HasValue&&machines[0].SystemKind!=definition.SystemKind)||
            (definition.CoolingTopology==H5058CoolingTopology.CombinedRltAndStatic&&definition.StaticCoolingSystem is H5058StaticCoolingSystemKind.None or H5058StaticCoolingSystemKind.DirectExpansion)||
            (definition.CoolingTopology==H5058CoolingTopology.RltOnly&&definition.StaticCoolingSystem!=H5058StaticCoolingSystemKind.None))
            throw new ArgumentException("HF2B: exact common cooling roster, explicit single water-cooled compressor and compatible RLT/static topology required.");
        var rows=new List<H5058SharedCoolingBranch>();
        var d=definition with{SourceInputsClosed=false};
        var partial=CalculateCore(project,new[]{d},demand,rlt,null,H5058ExecutionProfileKind.ReconciledProduction,true,dhw,boundary:dxComparison?new H5058DiagnosticBoundary(H5058DiagnosticCoolingPeriod.PositiveDemandCalendar,true,true,true):null,sharedAllocation:rows);
        if(rows.Count!=zoneIds.Length||partial.Diagnostics.Any(x=>x.Severity==DiagnosticSeverity.Error))
            throw new InvalidOperationException("HF2B: incomplete shared cooling allocations.");
        var generatorId=machines[0].Id;
        var inlet=EawMonthlyGeneratorInlets.Aggregate(new[]{generatorId},rows.SelectMany(r=>new[]{
            new EawMonthlyGeneratorInlets.Contribution(generatorId,EawTechnicalService.AirCooling,"zone:"+Uri.EscapeDataString(r.ZoneId.Value)+":air",r.Ledger.RltGeneratorUsefulCooling),
            new EawMonthlyGeneratorInlets.Contribution(generatorId,EawTechnicalService.SpaceCooling,"zone:"+Uri.EscapeDataString(r.ZoneId.Value)+":static",r.Ledger.StaticGeneratorUsefulCooling)})).Single();
        var airCooling=inlet.For(EawTechnicalService.AirCooling);
        var staticCooling=inlet.For(EawTechnicalService.SpaceCooling);
        var totalCooling=EawMonthlyGeneratorInlets.VerifyCombined(new MonthlyValues<EnergyKWh>(
            Enumerable.Range(0,12).Select(m=>rows.Sum(r=>r.Ledger.TotalGeneratorUsefulCooling[m]))),airCooling,staticCooling);
        var diagnostics=partial.Diagnostics.ToList();
        var generation=BuildEq19To25GenerationLedger(d,airCooling,staticCooling,totalCooling,false,diagnostics,zoneIds[0]);
        if(diagnostics.Any(x=>x.Severity==DiagnosticSeverity.Error)||generation.Machines.Count!=1)
            throw new InvalidOperationException("HF2B: common generation calculation failed: "+string.Join(";",diagnostics.Select(x=>x.Code)));
        var days=new double[]{31,28,31,30,31,30,31,31,30,31,30,31};
        var periods=rows.SelectMany(b=>Enumerable.Range(0,12).Select(m=>new H5058SharedPeriodCheck(
            b.ZoneId,m,b.Ledger.CoolingDays[m],b.Ledger.CorrectedCoolingDemand[m],b.Ledger.RltCoolingAtSite[m],
            b.Ledger.UnallocatedCorrectedCooling[m]))).ToArray();
        var limits=Enumerable.Range(0,12).Select(m=>new H5058SharedCapacityCheck(m,totalCooling[m],
            d.NominalCoolingCapacityKilowatts*24*days[m])).ToArray();
        // H 5058-1:2025-10 Table 15, pp. 30-31. A common seasonal pump
        // requires one cooling-day calendar shared by every connected branch.
        var seasonalTransfer = district && d.CoolingOperatingTimeKind == H5058CoolingOperatingTimeKind.SeasonalShutdown;
        var districtPump = district && (seasonalTransfer || d.CoolingOperatingTimeKind==H5058CoolingOperatingTimeKind.YearRound) &&
            d.StaticPumpCircuit is {} pump && ValidPhysicalPump(pump) &&
            pump.DistrictTransferDesignCoolingKilowatts is double design && double.IsFinite(design) && design>0 &&
            ResolveStaticSystem(d,true) is not (H5058StaticCoolingSystemKind.None or H5058StaticCoolingSystemKind.DirectExpansion) &&
            d.IndependentPumps is null && d.RltPumpCircuit is null && d.HeatRejectionKind==H5058HeatRejectionKind.None &&
            d.UseNormativeGenerationDefaults && d.StaticCoolingPumpEnergyRatio==0 && d.RltCoolingPumpEnergyRatio==0;
        if(district&&!districtPump)
            return new(generatorId,rows.ToArray(),generation,diagnostics.ToArray())
                {PeriodChecks=periods,CapacityChecks=limits,AuxiliaryHold="District cooling distribution and conversion remain independent."};
        if(districtPump)
            commonCoolingFan=MonthlyValues<EnergyKWh>.Zero;
        H5058SharedAuxiliaryReceipt? auxiliary=null;
        H5058IndependentPumpReceipt? independent=null;
        H5058Eq61To64FinalLedger? independentFinal=null;
        H5058Eq26To31AuxiliaryLedger? independentAux=null;
        if(d.IndependentPumps is not null)
        {
            var sources=d.IndependentPumps;
            if(d.StaticPumpCircuit is not null||d.RltPumpCircuit is not null||sources.Any(s=>string.IsNullOrWhiteSpace(s.Id))||
                sources.Select(s=>s.Id).Distinct(StringComparer.Ordinal).Count()!=sources.Count||sources.Count(s=>s.ZoneId is null)!=1||
                (d.CoolingTopology==H5058CoolingTopology.CombinedRltAndStatic ?
                  sources.Count!=zoneIds.Length+1||!sources.Where(s=>s.ZoneId.HasValue).Select(s=>s.ZoneId!.Value).ToHashSet().SetEquals(zoneIds) : sources.Count!=1)||
                sources.Any(s=>!ValidPhysicalPump(s.Circuit)))
                throw new ArgumentException("HF2B HF3: exact independent circuit roster, explicit physical inputs and no competing aggregate circuits required.");
            if(d.CoolingOperatingTimeKind==H5058CoolingOperatingTimeKind.YearRound)
            {
                var runtime=H5058OperatingTimeBoundary.Calculate(d,0,new double[12],days,new double[12],"Explicit YearRound candidate for independent circuits");
                var agg=rows[0].Ledger with{RltGeneratorUsefulCooling=airCooling,StaticGeneratorUsefulCooling=staticCooling,TotalGeneratorUsefulCooling=totalCooling,SourceInputsClosed=false};
                var ledgers=sources.OrderBy(s=>s.Id,StringComparer.Ordinal).Select(s=>{
                    var zone=s.ZoneId??zoneIds[0];
                    var area=s.ZoneId.HasValue?project.UseZones.Single(z=>z.Id==zone).ConditionedGrossFloorAreaSquareMetres:project.UseZones.Where(z=>zoneIds.Contains(z.Id)).Sum(z=>z.ConditionedGrossFloorAreaSquareMetres);
                    if(!double.IsFinite(area)||area<=0)throw new ArgumentException("HF2B HF3: invalid circuit area.");
                    var ledger=BuildPumpCircuitLedger(s.ZoneId.HasValue?H5058PumpCircuitKind.Static:H5058PumpCircuitKind.Rlt,true,s.Circuit,d,s.ZoneId.HasValue?rows.Single(b=>b.ZoneId==zone).Ledger:agg,generation,runtime,area,ResolveStaticSystem(d,true),ResolveRltMedium(d,true),diagnostics,zone);
                    if(ledger.MonthlyPumpElectricity.ToArray().Any(v=>!double.IsFinite(v)||v<0))throw new InvalidOperationException("HF2B HF3: invalid independent pump result.");
                    return new H5058IndependentPumpLedger(s.Id,s.ZoneId,ledger);
                }).ToArray();
                if(diagnostics.Any(x=>x.Severity==DiagnosticSeverity.Error))throw new InvalidOperationException("HF2B HF3: independent pump operating boundary failed.");
                MonthlyValues<EnergyKWh> Energy(bool stat)=>new(Enumerable.Range(0,12).Select(m=>ledgers.Where(l=>l.ZoneId.HasValue==stat).Sum(l=>l.Ledger.MonthlyPumpElectricity[m])).ToArray());
                independent=new(ledgers,Energy(true),Energy(false));
            }
        }
        string? hold=null;
        // Durations alone cannot establish the union of branch schedules.
        if(!dxComparison&&!seasonalTransfer&&d.CoolingOperatingTimeKind!=H5058CoolingOperatingTimeKind.YearRound)
            hold="Common seasonal/demand-controlled operating calendar unresolved; branch hours cannot be summed.";
        else if(commonCoolingFan is null||commonCoolingFan.ToArray().Any(v=>!double.IsFinite(v)||v<0))
            hold="Missing valid common H5057 cooling fan allocation.";
        else if(!district&&!dxComparison&&(d.HeatRejectionKind==H5058HeatRejectionKind.None||(independent is null&&(d.RltPumpCircuit is null||
            (d.CoolingTopology==H5058CoolingTopology.CombinedRltAndStatic&&d.StaticPumpCircuit is null)))))
            hold="Explicit heat rejection and required pump circuits missing.";
        else if(d.CoolingTopology==H5058CoolingTopology.RltOnly&&d.RoomFanKind!=H5058RoomFanKind.None)
            hold="Room fan conflicts with RLT-only topology.";
        else
        {
            // Private carrier for the three aggregate useful-energy vectors consumed by the
            // existing auxiliary methods, not a normative zone or aggregate period receipt.
            var aggregate=rows[0].Ledger with{RltGeneratorUsefulCooling=airCooling,
                StaticGeneratorUsefulCooling=staticCooling,TotalGeneratorUsefulCooling=totalCooling,SourceInputsClosed=false};
            var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
            var usage=rows.Select(b=>{
                var z=project.UseZones.Single(x=>x.Id==b.ZoneId);
                var profile=z.ResolveUsageProfile(profiles);
                var rt=H5058OperatingTimeBoundary.Resolve(d,profile,days,b.Ledger,rlt?.Zones.Single(x=>x.ZoneId==b.ZoneId));
                return (Branch:b,Zone:z,Profile:profile,Runtime:rt);
            }).ToArray();
            var differentDxCalendars=dxComparison && usage.Any(u=>u.Runtime.DailyRltHours!=usage[0].Runtime.DailyRltHours ||
                !u.Runtime.UsageDays.SequenceEqual(usage[0].Runtime.UsageDays) ||
                !u.Runtime.OperatingHours.SequenceEqual(usage[0].Runtime.OperatingHours) ||
                !u.Branch.Ledger.CoolingDays.ToArray().SequenceEqual(usage[0].Branch.Ledger.CoolingDays.ToArray()));
            // Eq.19–22 use generator energy and the equipment performance factor.
            // Only separate pumps or heat rejection consume a common calendar here.
            // Eq.31 indoor fans consume their own branch schedules below.
            if(differentDxCalendars && (d.HeatRejectionKind!=H5058HeatRejectionKind.None ||
                d.StaticPumpCircuit is not null || d.RltPumpCircuit is not null || d.IndependentPumps is not null ||
                d.StaticCoolingPumpEnergyRatio!=0 || d.RltCoolingPumpEnergyRatio!=0))
                throw new InvalidOperationException("HF5: common DX auxiliaries require an independently resolved operating calendar.");
            if (seasonalTransfer && usage.Any(u=>!u.Runtime.OperatingHours.SequenceEqual(usage[0].Runtime.OperatingHours)))
                throw new InvalidOperationException("District transfer requires one coincident seasonal pump calendar.");
            var runtime=differentDxCalendars
                ? new H5058OperatingTimeBoundary.Receipt(0,new double[12],new double[12],
                    "Common auxiliary calendar not applicable: no separate pump or heat rejection; compressor clock runtime unresolved.")
                : (dxComparison || seasonalTransfer)?usage[0].Runtime:H5058OperatingTimeBoundary.Calculate(d,0,new double[12],days,new double[12],"Explicit common YearRound Table 15 (not a substituted cooling period)");
            var area=usage.Sum(u=>u.Zone.ConditionedGrossFloorAreaSquareMetres);
            if(!double.IsFinite(area)||area<=0)throw new ArgumentException("HF2B HF1: invalid common conditioned floor area.");
            var aux=BuildEq26To31AuxiliaryLedger(d with{RoomFanKind=H5058RoomFanKind.None},aggregate,generation,
                usage[0].Profile,runtime,diagnostics,zoneIds[0]);
            var ratio=d.RoomFanKind==H5058RoomFanKind.None?0:H5058NormativeDefaults.RoomFan(d.RoomFanKind).EnergyRatio;
            var fans=usage.Select(u=>new H5058SharedRoomFan(u.Branch.ZoneId,u.Runtime.DailyRltHours,
                new MonthlyValues<DaysPerMonth>(u.Runtime.UsageDays),new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(m=>
                    H5058EquationKernel.Eq31RoomFanElectricity(ratio,u.Branch.Ledger.StaticGeneratorUsefulCooling[m],u.Runtime.DailyRltHours,u.Runtime.UsageDays[m])).ToArray()))).ToArray();
            var roomFan=new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(m=>fans.Sum(f=>f.Electricity[m])).ToArray());
            aux=aux with{RoomFanKind=d.RoomFanKind,RoomFanSpecificEnergyRatio=ratio,MonthlyRoomFanElectricity=roomFan,
                AnnualRoomFanElectricityKilowattHours=roomFan.AnnualSum,SourceInputsClosed=false,
                SourceNote=districtPump ? "District transfer with one declared Table 15 pump calendar and no local heat rejection." : dxComparison?"REF11F comparative DX: no separate rejection, Eq.31 evaluated per branch (see RoomFans); one coincident operating calendar.":"Common YearRound rejection; Eq.31 evaluated per branch (see RoomFans); shared scalar room runtime and usage days not applicable."};
            if(differentDxCalendars)
                aux=aux with{SourceNote="Comparative DX: Eq.31 uses each indoor unit's schedule. Common auxiliary hours are inapplicable because there is no separate pump or heat rejection."};
            var legacy=new MonthlyValues<EnergyKWh>(aggregate.TotalGeneratorUsefulCooling.ToArray().Select(v=>d.UseNormativeGenerationDefaults?0:v*Math.Max(0,d.AuxiliaryFraction)));
            if(independent is not null)
            {
                independentAux=aux;
                independentFinal=BuildEq61To64FinalLedger(d,generation,aux,null,commonCoolingFan,legacy,area,diagnostics,zoneIds[0],independent);
            }
            else
            {
                var pumps=BuildEq32To60PumpLedger(d,aggregate,generation,runtime,area,ResolveStaticSystem(d,district||dxComparison||d.CoolingTopology==H5058CoolingTopology.CombinedRltAndStatic),ResolveRltMedium(d,!district&&!dxComparison),diagnostics,zoneIds[0]);
                if(districtPump && (limits.Any(m=>m.MinimumShortfallKwh>1e-8) ||
                    Enumerable.Range(0,12).Any(m=>staticCooling[m]>
                        Math.Min(d.NominalCoolingCapacityKilowatts,d.StaticPumpCircuit!.DistrictTransferDesignCoolingKilowatts!.Value)
                        *runtime.OperatingHours[m]+1e-8) ||
                    pumps.StaticCircuit.MonthlyPumpElectricity.ToArray().Any(v=>!double.IsFinite(v)||v<0) ||
                    diagnostics.Any(x=>x.Severity==DiagnosticSeverity.Error)))
                    throw new InvalidOperationException("District cooling transfer capacity or building-side pump operating boundary is invalid.");
                var final=BuildEq61To64FinalLedger(d,generation,aux,pumps,commonCoolingFan,legacy,area,diagnostics,zoneIds[0]);
                auxiliary=new H5058SharedAuxiliaryReceipt(aux,pumps,final,fans);
            }
        }
        return new(machines[0].Id,rows.ToArray(),generation,diagnostics.ToArray())
            {PeriodChecks=periods,CapacityChecks=limits,Auxiliary=auxiliary,AuxiliaryHold=hold,IndependentPumpSettlement=independent,IndependentFinal=independentFinal,IndependentHeatRejectionAndRoomFans=independentAux};
    }

    private static bool ValidPhysicalPump(H5058PumpCircuitDefinition c)=>
        c.DeclaredNominalElectricalPowerKilowatts is >0 && double.IsFinite(c.DeclaredNominalElectricalPowerKilowatts.Value)&&
        c.DeclaredDesignPressurePascal is >0 && double.IsFinite(c.DeclaredDesignPressurePascal.Value)&&
        c.DeclaredDesignVolumeFlowCubicMetresPerSecond is >0 && double.IsFinite(c.DeclaredDesignVolumeFlowCubicMetresPerSecond.Value)&&
        c.DeclaredNominalElectricalPowerKilowatts.Value>=c.DeclaredDesignPressurePascal.Value*c.DeclaredDesignVolumeFlowCubicMetresPerSecond.Value/1000-1e-12&&
        Enum.IsDefined(c.GeneratorHeatExchanger)&&Enum.IsDefined(c.ConsumerHeatExchanger)&&Enum.IsDefined(c.ControlValve)&&Enum.IsDefined(c.PumpControl)&&Enum.IsDefined(c.Adaptation)&&
        c.OverflowLoadFactor is null&&c.MinimumFlowCubicMetresPerSecond is null;

    private H5058CoolingResult CalculateCore(EawProject project, IReadOnlyList<H5058CoolingDefinition>? definitions,
        MonthlyDemandResult monthlyDemand, H5057RltResult? rlt, H5056HeatingDhwResult? heatingDhw,
        H5058ExecutionProfileKind executionProfile, bool validationOnlyContext, H5056DhwPreBalanceResult? diagnosticDhwPreBalance, H5058DiagnosticBoundary? boundary = null, List<H5058SharedCoolingBranch>? sharedAllocation = null, bool verifiedReferenceRecovery=false,
        bool allowConditionalCalendar=false)
    {
        ArgumentNullException.ThrowIfNull(project); ArgumentNullException.ThrowIfNull(monthlyDemand);
        H5058ExecutionProfiles.EnsurePermitted(executionProfile, validationOnlyContext);
        if(verifiedReferenceRecovery&&(diagnosticDhwPreBalance is null||heatingDhw is not null||sharedAllocation is null||
            boundary is not null||validationOnlyContext||executionProfile!=H5058ExecutionProfileKind.ReconciledProduction))
            throw new InvalidOperationException("Verified reference DHW recovery belongs only to the common inherited equipment calculation.");
        if(allowConditionalCalendar&&(validationOnlyContext||boundary is not null||diagnosticDhwPreBalance is not null||sharedAllocation is not null||
            executionProfile!=H5058ExecutionProfileKind.ReconciledProduction))
            throw new InvalidOperationException("Conditional physical calendar requires exclusive ordinary cooling execution.");
        var profileId = diagnosticDhwPreBalance is null ? H5058ExecutionProfiles.Resolve(executionProfile).ProfileId : "AT2025-H5058-E5D5B-NONPOSTING";
        var diagnostics = new List<Diagnostic>(); var defs = definitions ?? Array.Empty<H5058CoolingDefinition>();
        if(sharedAllocation is null && defs.Any(d=>d.IndependentPumps is not null)) throw new InvalidOperationException("HF2B HF3: independent common circuits require the nonposting shared route.");
        var usageProfileService = new At2025UsageProfileService(new At2025ClimateDataRepository());
        var map = new Dictionary<ZoneId, H5058CoolingDefinition>();
        foreach (var d in defs)
        foreach (var zoneId in d.ZoneIds)
            if (!map.TryAdd(zoneId, d))
                diagnostics.Add(new Diagnostic("EAW-H5058-INPUT-002", DiagnosticSeverity.Error,
                    $"More than one H 5058 cooling system is assigned to zone '{zoneId.Value}'.", zoneId.Value));

        var zones = new List<H5058ZoneResult>();
        var residentialFanOnly = new List<H5058ResidentialFanOnlyReceipt>();
        foreach (var building in monthlyDemand.Zones)
        {
            var rltZone = rlt?.Zones.FirstOrDefault(x => x.ZoneId == building.ZoneId);
            var qRlt = rltZone?.UsefulCoolingConditioning ?? MonthlyValues<EnergyKWh>.Zero;
            if (rltZone?.ResidentialAnnualFanCalculated==true)
            {
                if (project.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding || map.ContainsKey(building.ZoneId))
                    throw new InvalidOperationException("EAW-H5058-RES-B10F: fan-only route requires residential scope and no declared refrigeration plant.");
                residentialFanOnly.Add(new(building.ZoneId,rltZone.FanFinalEnergyCooling));
            }
            // REF11A: Eq. (61) includes QLF,c independently of the useful cooling load.
            // Do not create a refrigeration system in a zone without installed cooling.
            var installedCoolingFan = map.ContainsKey(building.ZoneId) &&
                (rltZone?.FanFinalEnergyCooling.AnnualSum ?? 0.0) > 1e-12;
            if (sharedAllocation is null && building.CoolingDemand.AnnualSum <= 1e-12 && qRlt.AnnualSum <= 1e-12 && !installedCoolingFan) continue;
            if (!map.TryGetValue(building.ZoneId, out var d))
            {
                diagnostics.Add(new Diagnostic("EAW-H5058-INPUT-001", DiagnosticSeverity.Warning,
                    $"Zone '{building.ZoneId.Value}' has useful cooling demand but no H 5058 cooling system; no cooling final energy is invented.", building.ZoneId.Value));
                continue;
            }

            var projectZone = project.UseZones.Single(x => x.Id == building.ZoneId);
            var usageProfile = projectZone.ResolveUsageProfile(usageProfileService);
            var h5056Zone = heatingDhw?.Zones.FirstOrDefault(x => x.ZoneId == building.ZoneId);
            var recoverableDhw = diagnosticDhwPreBalance?.Zones.Single(x => x.ZoneId == building.ZoneId).RecoverableDhwLossesKilowattHours
                ?? h5056Zone?.RecoverableDhwLossesKilowattHours ?? MonthlyValues<EnergyKWh>.Zero;
            var fanC = rltZone?.FanFinalEnergyCooling ?? MonthlyValues<EnergyKWh>.Zero;
            var topology = ResolveTopology(d);
            var hasRlt = topology is H5058CoolingTopology.RltOnly or H5058CoolingTopology.CombinedRltAndStatic;
            var hasStatic = topology is H5058CoolingTopology.StaticOrDecentralOnly or H5058CoolingTopology.CombinedRltAndStatic;
            var rltMedium = ResolveRltMedium(d, hasRlt);
            var staticSystem = ResolveStaticSystem(d, hasStatic);
            var airLossFactor = H5058NormativeDefaults.AirDistributionLossFactor(d.AirDistributionKind);
            var rltEfficiencies = H5058NormativeDefaults.RltEfficiencies(rltMedium, d.RltHumidityRequirement, d.RltDistributionLocation);
            var staticEfficiencies = H5058NormativeDefaults.StaticEfficiencies(staticSystem);

            var rawCooling = building.CoolingDemand.ToArray();
            var dhwGains = recoverableDhw.ToArray();
            var modifiedGains = new double[12]; var coolingLosses = new double[12];
            for (var m = 0; m < 12; m++)
            {
                modifiedGains[m] = Math.Max(0.0, building.HeatGainsCooling[m]) + Math.Max(0.0, dhwGains[m]);
                // Do not clip negative Q_l: §5.5.3 prescribes forward-calendar substitution
                // of the resulting negative 1/gamma_C, not replacement by zero.
                coolingLosses[m] = building.HeatTransferCooling[m];
            }
            var coolingFractions = boundary is null ? H5058EquationKernel.CoolingPeriodFractionsFromEq8Inputs(
                modifiedGains, coolingLosses, building.NumericalParameterCooling.ToArray()) : H5058SiteBoundaryDiagnostic.Period(boundary.Period, modifiedGains, coolingLosses, building.NumericalParameterCooling.ToArray(), rawCooling);
            if (boundary?.OmitDirectExpansionLosses == true && staticSystem == H5058StaticCoolingSystemKind.DirectExpansion) staticEfficiencies = (1.0,1.0,1.0);
            var calendarDays = new[] { 31.0, 28.0, 31.0, 30.0, 31.0, 30.0, 31.0, 31.0, 30.0, 31.0, 30.0, 31.0 };
            var coolingDays = coolingFractions.Select((x, i) => H5058EquationKernel.Eq4CoolingDays(calendarDays[i], x)).ToArray();

            var corrected = new double[12]; var rltAtSite = qRlt.ToArray(); var rltRoom = new double[12];
            var rltAirEmission = new double[12]; var rltAirDistribution = new double[12]; var rltTotal = new double[12];
            var staticUseful = new double[12]; var unallocated = new double[12];
            var rltWaterEmission = new double[12]; var rltWaterDistribution = new double[12]; var rltStorage = new double[12]; var rltGenerator = new double[12];
            var staticEmission = new double[12]; var staticDistribution = new double[12]; var staticStorage = new double[12]; var staticGenerator = new double[12];
            var generatorUseful = new double[12];
            var generation = new double[12]; var legacyAux = new double[12]; var rejection = new double[12];
            var staticPump = new double[12]; var rltPump = new double[12]; var roomFan = new double[12]; var final = new double[12];

            // A zero printed period can coexist with positive calculated
            // demand. Only explicitly automatic, individually rated cooling
            // equipment can supply a conditional full-availability estimate.
            // Keep the literal Eq5–8 value and never claim source closure.
            var conditionalMonths=new List<H5058ConditionalCoolingMonth>();
            var nominalCapacity=d.GeneratorMachines is {Count:>0} machines
                ?machines.Sum(machine=>machine.NominalCoolingCapacityKilowatts):d.NominalCoolingCapacityKilowatts;
            var available=allowConditionalCalendar&&d.ZoneIds.Count==1&&d.UseNormativeGenerationDefaults&&
                d.CapacityResolutionMode==H5058CoolingCapacityResolutionMode.Declared&&
                d.CoolingOperatingTimeKind==H5058CoolingOperatingTimeKind.FullyAutomaticDemandControlled&&
                (hasStatic||hasRlt&&rltZone is not null)&&double.IsFinite(nominalCapacity)&&nominalCapacity>0
                ?H5058OperatingTimeBoundary.Resolve(d,usageProfile,calendarDays,Enumerable.Repeat(1d,12).ToArray(),rltZone)
                :null;

            void AllocateMonth(int m)
            {
                corrected[m] = H5058EquationKernel.Eq1CorrectedCoolingDemand(Math.Max(0.0, rawCooling[m]), d.RegulationFactor);
                var allocation=H5058CoolingAllocationReceipt.Allocate(m+1,corrected[m],Math.Max(0.0,rltAtSite[m]),coolingDays[m],hasRlt,hasStatic);
                rltRoom[m]=allocation.RltRoom;
                rltAirEmission[m] = 0.0;
                rltTotal[m] = hasRlt ? H5058EquationKernel.Eq11To12RltTotalUsefulCooling(rltRoom[m], airLossFactor) : 0.0;
                rltAirDistribution[m] = hasRlt ? H5058EquationKernel.Eq12AirDistributionLoss(rltTotal[m], airLossFactor) : 0.0;
                staticUseful[m]=allocation.StaticUseful;
                unallocated[m]=allocation.Unallocated;

                rltWaterEmission[m] = hasRlt ? H5058EquationKernel.Eq14RltEmissionLoss(rltTotal[m], rltEfficiencies.EmissionEfficiency, rltEfficiencies.SensibleEfficiency) : 0.0;
                rltWaterDistribution[m] = hasRlt ? H5058EquationKernel.Eq15RltDistributionLoss(rltTotal[m], rltEfficiencies.DistributionEfficiency) : 0.0;
                rltStorage[m] = 0.0;
                rltGenerator[m] = hasRlt ? H5058EquationKernel.Eq13RltGeneratorUsefulCooling(rltTotal[m], rltWaterEmission[m], rltWaterDistribution[m], rltStorage[m]) : 0.0;

                staticEmission[m] = hasStatic ? H5058EquationKernel.Eq17StaticEmissionLoss(staticUseful[m], staticEfficiencies.EmissionEfficiency, staticEfficiencies.SensibleEfficiency) : 0.0;
                staticDistribution[m] = hasStatic ? H5058EquationKernel.Eq18StaticDistributionLoss(staticUseful[m], staticEfficiencies.DistributionEfficiency) : 0.0;
                staticStorage[m] = 0.0;
                staticGenerator[m] = hasStatic ? H5058EquationKernel.Eq16StaticGeneratorUsefulCooling(staticUseful[m], staticEmission[m], staticDistribution[m], staticStorage[m]) : 0.0;
                generatorUseful[m] = H5058EquationKernel.SumCoolingEnergy(rltGenerator[m], staticGenerator[m]);

                if (d.UseNormativeGenerationDefaults)
                    legacyAux[m] = 0.0;
                else
                    legacyAux[m] = generatorUseful[m] * Math.Max(0.0, d.AuxiliaryFraction);
            }

            for(int m=0;m<12;m++)
            {
                AllocateMonth(m);
                if(available is null||coolingFractions[m]>1e-12||unallocated[m]<=1e-9||
                   available.OperatingHours[m]<=0)continue;
                // H 5057-1 p. 20 Eq. (22)/(24): VAV flow and monthly duty depend
                // on the upstream service calendar. H 5058-1 p. 17 Eq. (9)/(10)
                // cannot transfer that stale air treatment into an expanded period.
                if(hasRlt && rltZone is {SystemKind:H5057SystemKind.VariableVolumeProcess})
                {
                    diagnostics.Add(new Diagnostic("EAW-H5058-VAV-CALENDAR-HOLD",DiagnosticSeverity.Warning,
                        $"Month {m+1}: a changed cooling period requires a fresh H 5057 VAV treatment and airflow receipt. Printed cooling period retained.",
                        building.ZoneId.Value));
                    continue;
                }
                var sourceFraction=coolingFractions[m];
                var sourceDays=coolingDays[m];
                var sourceUnallocated=unallocated[m];
                coolingFractions[m]=1;
                coolingDays[m]=calendarDays[m];
                AllocateMonth(m);
                var candidate=H5058ConditionalCoolingMonth.TryCreate(m+1,sourceFraction,generatorUseful[m],
                    available.OperatingHours[m],nominalCapacity);
                if(candidate is not null&&unallocated[m]<sourceUnallocated)
                    conditionalMonths.Add(candidate);
                else
                {
                    coolingFractions[m]=sourceFraction;
                    coolingDays[m]=sourceDays;
                    AllocateMonth(m);
                }
            }
            if(conditionalMonths.Count>0)
                diagnostics.Add(new Diagnostic("EAW-H5058-CONDITIONAL-CALENDAR",DiagnosticSeverity.Warning,
                    "Printed Eq5–8 has zero cooling duration with positive demand. Explicit automatic equipment and available usage hours support only a conditional full-availability estimate; no source closure. Months="+
                    string.Join(",",conditionalMonths.Select(x=>x.Month)),building.ZoneId.Value));
            // The conditional availability test above always uses the complete
            // Table 4 load. Only after admission may a source-open comparison
            // use the same room delivery boundary as the shared DX operator.
            // Never omit a hydronic or air distribution stage on a mixed path.
            var roomDxComparison=conditionalMonths.Count>0 && available is not null &&
                rltZone is null && IsDirectRoomDx(project,d) &&
                unallocated.All(q=>q<=1e-9);
            if(roomDxComparison && available is not null)
            {
                staticEfficiencies=(1.0,1.0,1.0);
                for(int m=0;m<12;m++)AllocateMonth(m);
                // Equipment topology determines the required generator load.
                // A shortfall in a printed operating month cannot add a pipe
                // network. Report it separately and keep the result source-open.
                // Zero-duration substitutions still require both capacity tests.
                for(int m=0;m<12;m++)
                {
                    var capacity=nominalCapacity*available.OperatingHours[m];
                    if(!double.IsFinite(capacity)||capacity<0)
                        throw new InvalidOperationException("Invalid room DX monthly capacity.");
                    if(generatorUseful[m]>capacity+1e-8)
                        diagnostics.Add(new Diagnostic("EAW-H5058-ROOM-DX-CAPACITY",DiagnosticSeverity.Warning,
                            $"Month {m+1}: required room cooling {generatorUseful[m]:R} kWh exceeds {capacity:R} kWh available. Demand comparison only, capacity unverified.",
                            building.ZoneId.Value));
                }
                for(int i=0;i<conditionalMonths.Count;i++)
                {
                    var prior=conditionalMonths[i];
                    conditionalMonths[i]=H5058ConditionalCoolingMonth.TryCreate(prior.Month,prior.SourceFraction,
                        generatorUseful[prior.Month-1],prior.AvailableHours,prior.NominalCapacityKw)
                        ??throw new InvalidOperationException("Conditional room DX lost its capacity receipt.");
                }
                diagnostics.Add(new Diagnostic("EAW-H5058-CONDITIONAL-ROOM-DX",DiagnosticSeverity.Warning,
                    "REF11F direct room delivery without additional emission/distribution losses. Table 4 interpretation open. Comparative only.",
                    building.ZoneId.Value));
            }
            var eq1To18InputsClosed = conditionalMonths.Count==0 && d.SourceInputsClosed &&
                (!hasRlt || (rltZone is not null && rltMedium != H5058RltCoolingMediumKind.None)) &&
                // A materialized RLT vector is not proof of source closure, including
                // cooling fan electricity for static cooling with mechanical ventilation.
                (rltZone is null || rltZone.SourceInputsClosed || verifiedReferenceRecovery&&rltZone.SynchronizedTreatmentEquationsVerified) &&
                (!hasStatic || staticSystem != H5058StaticCoolingSystemKind.None) &&
                (heatingDhw is null || h5056Zone is not null);
            if (unallocated.Sum() > 1e-9)
                diagnostics.Add(new Diagnostic("EAW-H5058-EQ1-18-001", DiagnosticSeverity.Warning,
                    $"Zone '{building.ZoneId.Value}' has {unallocated.Sum():0.###} kWh/a corrected cooling demand not assigned after Eq. (2)/(3) and Eq. (9)/(10) for topology '{topology}'. The value is exposed in the Eq. (1)-(18) ledger and is not silently moved to another system or month.", building.ZoneId.Value));
            if (!eq1To18InputsClosed)
                diagnostics.Add(new Diagnostic("EAW-H5058-EQ1-18-002", DiagnosticSeverity.Warning,
                    $"Zone '{building.ZoneId.Value}' executed Eq. (1)-(18), but at least one typed H 5056/H 5057/topology input is not source-closed.", building.ZoneId.Value));

            var ledger = new H5058Eq1To18MonthlyLedger(
                building.CoolingDemand,
                recoverableDhw,
                building.HeatGainsCooling,
                new MonthlyValues<EnergyKWh>(modifiedGains),
                new MonthlyValues<EnergyKWh>(coolingLosses),
                building.NumericalParameterCooling,
                new MonthlyValues<EnergyKWh>(corrected),
                qRlt,
                new MonthlyValues<EnergyKWh>(rltRoom),
                new MonthlyValues<EnergyKWh>(rltAirEmission),
                new MonthlyValues<EnergyKWh>(rltAirDistribution),
                new MonthlyValues<EnergyKWh>(rltTotal),
                new MonthlyValues<EnergyKWh>(staticUseful),
                new MonthlyValues<EnergyKWh>(unallocated),
                new MonthlyValues<EnergyKWh>(rltWaterEmission),
                new MonthlyValues<EnergyKWh>(rltWaterDistribution),
                new MonthlyValues<EnergyKWh>(rltStorage),
                new MonthlyValues<EnergyKWh>(rltGenerator),
                new MonthlyValues<EnergyKWh>(staticEmission),
                new MonthlyValues<EnergyKWh>(staticDistribution),
                new MonthlyValues<EnergyKWh>(staticStorage),
                new MonthlyValues<EnergyKWh>(staticGenerator),
                new MonthlyValues<EnergyKWh>(generatorUseful),
                new MonthlyValues<DimensionlessFraction>(coolingFractions),
                new MonthlyValues<DaysPerMonth>(coolingDays),
                eq1To18InputsClosed,
                roomDxComparison?H5058ConditionalCoolingMonth.ProfileId+"-REF11F-DX":conditionalMonths.Count>0?H5058ConditionalCoolingMonth.ProfileId:Eq1To18InterpretationProfile,
                $"ÖNORM H 5058-1:2025-10 Eq. (1)-(18); topology={topology}; RLT={rltMedium}/{d.RltHumidityRequirement}/{d.RltDistributionLocation}; static={staticSystem}; DHW Eq.(8) source={(verifiedReferenceRecovery ? "independently reconciled reference DHW Eq21" : diagnosticDhwPreBalance is not null ? "non-posting independently calculated DHW pre-balance" : h5056Zone is null ? "not available, zero used under 'sofern möglich'" : h5056Zone.ExecutionProfileId)}.")
                {ConditionalCalendar=conditionalMonths.Count>0?conditionalMonths.AsReadOnly():null};

            if(sharedAllocation is not null)
            {
                sharedAllocation.Add(new H5058SharedCoolingBranch(building.ZoneId,ledger));
                continue; // no per-zone generator, rejection or pumps for shared owner
            }
            var generationLedger = BuildEq19To25GenerationLedger(d, ledger, diagnostics, building.ZoneId);
            // Table 15 is a single physical calendar shared by heat rejection and both pump circuits.
            var runtime = H5058OperatingTimeBoundary.Resolve(d, usageProfile, calendarDays, ledger, rltZone);
            var auxiliaryLedger = BuildEq26To31AuxiliaryLedger(d, ledger, generationLedger, usageProfile, runtime, diagnostics, building.ZoneId);
            var pumpLedger = BuildEq32To60PumpLedger(d, ledger, generationLedger, runtime,
                // H 5058-1 Eq.40/41 use BF in both pressure drops. Gross area
                // remains the denominator for specific final energy below.
                boundary is {UseReferenceFloorArea:false} ? projectZone.ConditionedGrossFloorAreaSquareMetres
                    : B8110ReferenceGeometryConventions.ResolveZoneReferenceFloorAreaSquareMetres(project,projectZone),
                staticSystem, rltMedium, diagnostics, building.ZoneId, boundary);
            var finalLedger = BuildEq61To64FinalLedger(d, generationLedger, auxiliaryLedger, pumpLedger, fanC,
                new MonthlyValues<EnergyKWh>(legacyAux), projectZone.ConditionedGrossFloorAreaSquareMetres, diagnostics, building.ZoneId);
            rejection = auxiliaryLedger.MonthlyHeatRejectionElectricity.ToArray();
            roomFan = auxiliaryLedger.MonthlyRoomFanElectricity.ToArray();
            staticPump = pumpLedger.StaticCircuit.MonthlyPumpElectricity.ToArray();
            rltPump = pumpLedger.RltCircuit.MonthlyPumpElectricity.ToArray();
            generation = generationLedger.MonthlyGenerationFinalEnergy.ToArray();
            final = finalLedger.MonthlyCoolingEnergyDemand.ToArray();

            var allocationClosed = unallocated.Sum() <= 1e-9;
            var branchClosed = allocationClosed && eq1To18InputsClosed && generationLedger.SourceInputsClosed && auxiliaryLedger.SourceInputsClosed &&
                pumpLedger.SourceInputsClosed && finalLedger.SourceInputsClosed;
            var zoneResult = new H5058ZoneResult(building.ZoneId, d.SystemKind, building.CoolingDemand, qRlt,
                new MonthlyValues<EnergyKWh>(generation), new MonthlyValues<EnergyKWh>(legacyAux), fanC, new MonthlyValues<EnergyKWh>(final),
                d.FinalEnergyCarrier, branchClosed,
                branchClosed
                    ? "H 5058-1:2025-10 Eq. (1)-(64) source route is closed for this typed cooling-system branch. H 5058-2 numerical acceptance is evaluated separately."
                    : !allocationClosed
                        ? "Corrected cooling remains unallocated; comparative partial energy only, not a closed cooling-system result."
                        : !eq1To18InputsClosed
                        ? "H 5058 calculation executed, but incomplete typed cross-standard/topology inputs prevent Eq. (1)-(18) source-closure promotion."
                        : generationLedger.SourceInputsClosed
                        ? "H 5058-1 Eq. (1)-(60) is materialized, but Eq. (61)-(64) cannot be promoted because BGF, an unsupported generator type or non-normative auxiliary energy remains open."
                        : eq1To18InputsClosed
                            ? "H 5058-1 Eq. (1)-(18) is closed, but Eq. (19)-(25) has incomplete typed generation inputs."
                            : "H 5058 calculation executed, but incomplete typed cross-standard/topology inputs prevent Eq. (1)-(18) source-closure promotion.",
                new MonthlyValues<EnergyKWh>(rejection), new MonthlyValues<EnergyKWh>(staticPump), new MonthlyValues<EnergyKWh>(rltPump), new MonthlyValues<EnergyKWh>(roomFan),
                new MonthlyValues<DimensionlessFraction>(coolingFractions), new MonthlyValues<DaysPerMonth>(coolingDays))
            {
                Eq1To18 = ledger,
                Eq19To25 = generationLedger,
                Eq26To31 = auxiliaryLedger,
                Eq32To60 = pumpLedger,
                Eq61To64 = finalLedger,
                ExecutionProfileId = profileId
            };
            zones.Add(zoneResult);
        }
        var sourceClosed = diagnosticDhwPreBalance is null && diagnostics.All(x => x.Severity != DiagnosticSeverity.Error) && zones.All(x => x.SourceInputsClosed);
        return new H5058CoolingResult(zones, diagnostics.OrderBy(x => x.Code, StringComparer.Ordinal).ToArray(), sourceClosed, false)
        {
            ExecutionProfileId = profileId,
            ResidentialFanOnly = residentialFanOnly
        };
    }


    private static H5058Eq61To64FinalLedger BuildEq61To64FinalLedger(
        H5058CoolingDefinition definition,
        H5058Eq19To25GenerationLedger generation,
        H5058Eq26To31AuxiliaryLedger auxiliary,
        H5058Eq32To60PumpLedger? pumps,
        MonthlyValues<EnergyKWh> airTransportCooling,
        MonthlyValues<EnergyKWh> nonNormativeAuxiliary,
        double conditionedGrossFloorAreaSquareMetres,
        ICollection<Diagnostic> diagnostics,
        ZoneId zoneId, H5058IndependentPumpReceipt? independent = null)
    {
        var compression = new double[12];
        var absorption = new double[12];
        var district = new double[12];
        var unsupportedGenerator = false;
        foreach (var machine in generation.Machines)
        {
            var destination = machine.SystemKind switch
            {
                H5058CoolingSystemKind.AirCooledRoomCompression or
                H5058CoolingSystemKind.WaterCooledCentralCompression or
                H5058CoolingSystemKind.RltPlusFanCoilCompression => compression,
                H5058CoolingSystemKind.AbsorptionActivatedSlab => absorption,
                H5058CoolingSystemKind.DistrictCooling => district,
                _ => null
            };
            if (destination is null)
            {
                if (machine.AnnualFinalEnergyKilowattHours > 1e-12) unsupportedGenerator = true;
                continue;
            }
            for (var m = 0; m < 12; m++) destination[m] += machine.MonthlyFinalEnergy[m];
        }

        if (unsupportedGenerator)
            diagnostics.Add(new Diagnostic("EAW-H5058-EQ61-64-001", DiagnosticSeverity.Error,
                $"Zone '{zoneId.Value}' contains positive generation final energy with an unsupported Eq. (61) generator classification.", zoneId.Value));
        if (!(conditionedGrossFloorAreaSquareMetres > 0.0) || !double.IsFinite(conditionedGrossFloorAreaSquareMetres))
            diagnostics.Add(new Diagnostic("EAW-H5058-EQ61-64-002", DiagnosticSeverity.Error,
                $"Zone '{zoneId.Value}' requires positive finite BGF for Eq. (62)/(64).", zoneId.Value));
        if (nonNormativeAuxiliary.AnnualSum > 1e-12)
            diagnostics.Add(new Diagnostic("EAW-H5058-EQ61-64-003", DiagnosticSeverity.Warning,
                $"Zone '{zoneId.Value}' contains {nonNormativeAuxiliary.AnnualSum:0.###} kWh/a legacy auxiliary energy not listed in Eq. (61). It is exposed separately and excluded from normative QKEB.", zoneId.Value));

        var rejection = auxiliary.MonthlyHeatRejectionElectricity;
        var rltPump = independent?.RltElectricity ?? pumps!.RltCircuit.MonthlyPumpElectricity;
        var staticPump = independent?.StaticElectricity ?? pumps!.StaticCircuit.MonthlyPumpElectricity;
        var roomFan = auxiliary.MonthlyRoomFanElectricity;
        var qlfc = new MonthlyValues<EnergyKWh>(airTransportCooling.ToArray().Select(x => Math.Max(0.0, x)));
        var monthlyQkeb = new double[12];
        for (var m = 0; m < 12; m++)
            monthlyQkeb[m] = H5058EquationKernel.Eq61MonthlyCoolingEnergyDemand(
                compression[m], absorption[m], rejection[m], rltPump[m], staticPump[m], roomFan[m], qlfc[m], district[m]);

        var compressionMonthly = new MonthlyValues<EnergyKWh>(compression);
        var absorptionMonthly = new MonthlyValues<EnergyKWh>(absorption);
        var districtMonthly = new MonthlyValues<EnergyKWh>(district);
        var annualCompression = compressionMonthly.AnnualSum;
        var annualAbsorption = absorptionMonthly.AnnualSum;
        var annualRejection = rejection.AnnualSum;
        var annualRltPump = rltPump.AnnualSum;
        var annualStaticPump = staticPump.AnnualSum;
        var annualRoomFan = roomFan.AnnualSum;
        var annualQlfc = qlfc.AnnualSum;
        var annualDistrict = districtMonthly.AnnualSum;
        var annualQkeb = H5058EquationKernel.Eq61AnnualCoolingEnergyDemand(annualCompression, annualAbsorption, annualRejection,
            annualRltPump, annualStaticPump, annualRoomFan, annualQlfc, annualDistrict);
        var validArea = conditionedGrossFloorAreaSquareMetres > 0.0 && double.IsFinite(conditionedGrossFloorAreaSquareMetres);
        var specificKeb = validArea ? H5058EquationKernel.Eq62SpecificAnnualCoolingEnergyDemand(annualQkeb, conditionedGrossFloorAreaSquareMetres) : 0.0;
        var annualKteb = H5058EquationKernel.Eq63AnnualCoolingTechnologyEnergyDemand(annualQkeb);
        var specificKteb = validArea ? H5058EquationKernel.Eq64SpecificAnnualCoolingTechnologyEnergyDemand(annualKteb, conditionedGrossFloorAreaSquareMetres) : 0.0;
        var sourceClosed = generation.SourceInputsClosed && auxiliary.SourceInputsClosed && pumps?.SourceInputsClosed == true && independent is null && validArea &&
            !unsupportedGenerator && nonNormativeAuxiliary.AnnualSum <= 1e-12;

        return new H5058Eq61To64FinalLedger(
            compressionMonthly, absorptionMonthly, rejection, rltPump, staticPump, roomFan, qlfc, districtMonthly,
            new MonthlyValues<EnergyKWh>(monthlyQkeb), nonNormativeAuxiliary, annualCompression, annualAbsorption, annualRejection,
            annualRltPump, annualStaticPump, annualRoomFan, annualQlfc, annualDistrict, annualQkeb, conditionedGrossFloorAreaSquareMetres,
            specificKeb, annualKteb, specificKteb, sourceClosed, Eq61To64InterpretationProfile,
            $"ÖNORM H 5058-1:2025-10 Eq. (61)-(64); generation components are classified from typed Eq. (19)-(25) machines; QLF,c is supplied by H 5057; legacy auxiliary excluded={nonNormativeAuxiliary.AnnualSum:0.###} kWh/a.");
    }

    private static H5058Eq19To25GenerationLedger BuildEq19To25GenerationLedger(
        H5058CoolingDefinition definition,
        H5058Eq1To18MonthlyLedger eq1To18,
        ICollection<Diagnostic> diagnostics,
        ZoneId zoneId)
        => BuildEq19To25GenerationLedger(definition,eq1To18.RltGeneratorUsefulCooling,eq1To18.StaticGeneratorUsefulCooling,
            eq1To18.TotalGeneratorUsefulCooling,eq1To18.SourceInputsClosed,diagnostics,zoneId);

    private static H5058Eq19To25GenerationLedger BuildEq19To25GenerationLedger(
        H5058CoolingDefinition definition, MonthlyValues<EnergyKWh> rltUseful,
        MonthlyValues<EnergyKWh> staticUseful, MonthlyValues<EnergyKWh> totalUseful, bool allocationClosed,
        ICollection<Diagnostic> diagnostics, ZoneId zoneId)
    {
        var annualRlt = rltUseful.AnnualSum;
        var annualStatic = staticUseful.AnnualSum;
        var annualTotal = H5058EquationKernel.Eq19AnnualGeneratorUsefulCooling(rltUseful.ToArray(),staticUseful.ToArray());

        var topology = ResolveTopology(definition);

        var explicitMachines = definition.GeneratorMachines is { Count: > 0 };
        var nominalCapacityProvided = explicitMachines || definition.NominalCoolingCapacityKilowatts > 0.0;
        IReadOnlyList<H5058GeneratorMachineDefinition> machineDefinitions = explicitMachines
            ? definition.GeneratorMachines!
            : new[]
            {
                new H5058GeneratorMachineDefinition(
                    $"{definition.SourceId}-GEN-1",
                    definition.NominalCoolingCapacityKilowatts > 0.0 ? definition.NominalCoolingCapacityKilowatts : 1.0,
                    definition.SystemKind,
                    definition.Refrigerant,
                    definition.CompressorKind,
                    definition.CoolingWaterTemperatures,
                    definition.ChilledWaterTemperatures,
                    definition.RoomUnitKind,
                    definition.PartLoadControlKind,
                    definition.CoolingWaterOperation,
                    definition.BuildingUse,
                    definition.RltHeatRecoveryPresent,
                    definition.AbsorptionHeatingMediumInletTemperature,
                    definition.GenerationEnergyEfficiencyRatio,
                    definition.AbsorptionThermalCoefficientOfPerformance,
                    definition.UseNormativeGenerationDefaults)
            };

        if (!nominalCapacityProvided)
            diagnostics.Add(new Diagnostic("EAW-H5058-EQ19-25-001", DiagnosticSeverity.Warning,
                $"Zone '{zoneId.Value}' has no positive nominal cooling capacity for Eq. (20). A unit computational capacity is used for the single-machine fraction, but Eq. (19)-(25) is not promoted to source-closed.", zoneId.Value));

        double[] fractions;
        try
        {
            fractions = H5058EquationKernel.Eq20NominalCapacityAllocation(machineDefinitions.Select(x => x.NominalCoolingCapacityKilowatts).ToArray());
        }
        catch (Exception ex) when (ex is ArgumentException or ArgumentOutOfRangeException)
        {
            diagnostics.Add(new Diagnostic("EAW-H5058-EQ19-25-002", DiagnosticSeverity.Error,
                $"Zone '{zoneId.Value}' has invalid Eq. (20) machine capacities: {ex.Message}", zoneId.Value));
            fractions = Enumerable.Repeat(1.0 / machineDefinitions.Count, machineDefinitions.Count).ToArray();
        }

        // The normative Eq20 fractions are retained, including the existing
        // diagnostic fallback when capacity inputs are invalid. This is
        // proportional energy accounting, NOT a chronological capacity dispatch.
        var shareRoster=machineDefinitions.Select((machine,i)=>new EawGeneratorDispatch.Share(machine.Id,fractions[i])).ToArray();
        var annualAllocation=EawGeneratorDispatch.AllocateProportional(annualTotal,shareRoster);
        var monthlyAllocations=Enumerable.Range(0,12).Select(m=>EawGeneratorDispatch.AllocateProportional(totalUseful[m],shareRoster)).ToArray();
        var machineResults = new List<H5058GeneratorMachineResult>(machineDefinitions.Count);
        var monthlyGeneration = new double[12];
        var selectorsClosed = definition.UseNormativeGenerationDefaults;

        for (var i = 0; i < machineDefinitions.Count; i++)
        {
            var machine = machineDefinitions[i];
            var systemKind = machine.SystemKind ?? definition.SystemKind;
            var refrigerant = machine.Refrigerant != H5058Refrigerant.Unspecified ? machine.Refrigerant : definition.Refrigerant;
            var compressor = machine.CompressorKind != H5058CompressorKind.Unspecified ? machine.CompressorKind : definition.CompressorKind;
            var coolingWater = machine.CoolingWaterTemperatures != H5058CoolingWaterTemperaturePair.Unspecified ? machine.CoolingWaterTemperatures : definition.CoolingWaterTemperatures;
            var chilledWater = machine.ChilledWaterTemperatures != H5058ChilledWaterTemperaturePair.Unspecified ? machine.ChilledWaterTemperatures : definition.ChilledWaterTemperatures;
            var roomUnit = machine.RoomUnitKind != H5058RoomUnitKind.Unspecified ? machine.RoomUnitKind : definition.RoomUnitKind;
            var control = machine.PartLoadControlKind != H5058PartLoadControlKind.Unspecified ? machine.PartLoadControlKind : definition.PartLoadControlKind;
            var coolingWaterOperation = machine.CoolingWaterOperation != H5058CoolingWaterOperationKind.Unspecified ? machine.CoolingWaterOperation : definition.CoolingWaterOperation;
            var buildingUse = machine.BuildingUse ?? definition.BuildingUse;
            var heatRecovery = machine.RltHeatRecoveryPresent ?? definition.RltHeatRecoveryPresent;
            var heatingMedium = machine.AbsorptionHeatingMediumInletTemperature != H5058HeatingMediumInletTemperature.Unspecified
                ? machine.AbsorptionHeatingMediumInletTemperature
                : definition.AbsorptionHeatingMediumInletTemperature;
            var useNormative = definition.UseNormativeGenerationDefaults && machine.UseNormativeDefaults;

            double? eer = null;
            double? thermalRatio = null;
            var plv = 1.0;
            double? rejectionPlv = null;
            var coefficientSource = "Declared project input";
            var partLoadSource = "Declared project input";
            var machineClosed = useNormative;

            try
            {
                if (systemKind == H5058CoolingSystemKind.DistrictCooling)
                {
                    coefficientSource = "ÖNORM H 5058-1:2025-10 Eq. (25), factor 1.04";
                    partLoadSource = "Eq. (25) has no PLVav term";
                }
                else if (systemKind == H5058CoolingSystemKind.AbsorptionActivatedSlab)
                {
                    thermalRatio = useNormative
                        ? H5058NormativeDefaults.AbsorptionThermalRatio(coolingWater, chilledWater, heatingMedium)
                        : machine.DeclaredAbsorptionThermalRatio ?? definition.AbsorptionThermalCoefficientOfPerformance;
                    coefficientSource = useNormative
                        ? $"ÖNORM H 5058-1:2025-10 Table 8; cooling-water={coolingWater}; chilled-water={chilledWater}; heating-medium={heatingMedium}"
                        : "Declared absorption thermal ratio";
                    var factors = useNormative
                        ? topology switch
                        {
                            H5058CoolingTopology.RltOnly => H5058GenerationCatalog.WaterCooledPartLoad(control, true, heatRecovery, coolingWaterOperation),
                            H5058CoolingTopology.StaticOrDecentralOnly => H5058GenerationCatalog.WaterCooledPartLoad(control, false, false, coolingWaterOperation),
                            _ => H5058GenerationCatalog.WaterCooledWeightedPartLoad(control, annualStatic, annualRlt, heatRecovery, coolingWaterOperation)
                        }
                        : new H5058GenerationCatalog.AnnualPartLoadFactors(definition.PartLoadFactor, definition.HeatRejectionPartLoadFactor, "Declared part-load factors");
                    plv = factors.PartLoadFactor; rejectionPlv = factors.HeatRejectionPartLoadFactor; partLoadSource = factors.Source;
                }
                else
                {
                    if (useNormative)
                    {
                        eer = systemKind switch
                        {
                            H5058CoolingSystemKind.AirCooledRoomCompression when roomUnit != H5058RoomUnitKind.Unspecified => H5058NormativeDefaults.RoomUnitEer(roomUnit),
                            H5058CoolingSystemKind.AirCooledRoomCompression => H5058NormativeDefaults.AirCooledEer(refrigerant, compressor, chilledWater == H5058ChilledWaterTemperaturePair.C14_8),
                            H5058CoolingSystemKind.WaterCooledCentralCompression or H5058CoolingSystemKind.RltPlusFanCoilCompression => H5058NormativeDefaults.WaterCooledEer(refrigerant, compressor, coolingWater, chilledWater),
                            _ => throw new ArgumentOutOfRangeException(nameof(systemKind), "No H 5058-1 compression-machine EER selector exists for this system kind.")
                        };
                        coefficientSource = systemKind == H5058CoolingSystemKind.AirCooledRoomCompression && roomUnit != H5058RoomUnitKind.Unspecified
                            ? $"ÖNORM H 5058-1:2025-10 Table 11; room-unit={roomUnit}"
                            : systemKind == H5058CoolingSystemKind.AirCooledRoomCompression
                                ? $"ÖNORM H 5058-1:2025-10 Table 10; refrigerant={refrigerant}; compressor={compressor}; chilled-water={chilledWater}"
                                : $"ÖNORM H 5058-1:2025-10 Table 7; refrigerant={refrigerant}; compressor={compressor}; cooling-water={coolingWater}; chilled-water={chilledWater}";
                        if(definition.DeclaredMonthlyRatedEer is double declared)
                        {
                            if(!double.IsFinite(declared)||declared<=0||systemKind!=H5058CoolingSystemKind.AirCooledRoomCompression||definition.StaticCoolingSystem!=H5058StaticCoolingSystemKind.DirectExpansion||definition.GeneratorMachines is {Count:>0})
                                throw new ArgumentException("Declared monthly whole-unit EER requires a positive value and a single independent DX generator.");
                            eer=declared;coefficientSource="Declared whole-unit monthly rated EER; normative part-load retained";machineClosed=false;
                        }
                        var factors = systemKind == H5058CoolingSystemKind.AirCooledRoomCompression
                            ? topology switch
                            {
                                H5058CoolingTopology.RltOnly => H5058GenerationCatalog.AirCooledPartLoad(control, true, heatRecovery, buildingUse),
                                H5058CoolingTopology.StaticOrDecentralOnly => H5058GenerationCatalog.AirCooledPartLoad(control, false, false, buildingUse),
                                _ => H5058GenerationCatalog.AirCooledWeightedPartLoad(control, annualStatic, annualRlt, heatRecovery, buildingUse)
                            }
                            : topology switch
                            {
                                H5058CoolingTopology.RltOnly => H5058GenerationCatalog.WaterCooledPartLoad(control, true, heatRecovery, coolingWaterOperation),
                                H5058CoolingTopology.StaticOrDecentralOnly => H5058GenerationCatalog.WaterCooledPartLoad(control, false, false, coolingWaterOperation),
                                _ => H5058GenerationCatalog.WaterCooledWeightedPartLoad(control, annualStatic, annualRlt, heatRecovery, coolingWaterOperation)
                            };
                        plv = factors.PartLoadFactor; rejectionPlv = factors.HeatRejectionPartLoadFactor; partLoadSource = factors.Source;
                    }
                    else
                    {
                        eer = machine.DeclaredEnergyEfficiencyRatio ?? definition.GenerationEnergyEfficiencyRatio;
                        plv = definition.PartLoadFactor;
                        rejectionPlv = definition.HeatRejectionPartLoadFactor;
                    }
                }
            }
            catch (Exception ex) when (ex is ArgumentException or ArgumentOutOfRangeException)
            {
                machineClosed = false;
                selectorsClosed = false;
                diagnostics.Add(new Diagnostic("EAW-H5058-EQ19-25-003", DiagnosticSeverity.Warning,
                    $"Zone '{zoneId.Value}', machine '{machine.Id}' could not close the direct H 5058-1 Tables 7-12 selector: {ex.Message}", zoneId.Value));
                if (systemKind == H5058CoolingSystemKind.AbsorptionActivatedSlab)
                    thermalRatio = machine.DeclaredAbsorptionThermalRatio ?? definition.AbsorptionThermalCoefficientOfPerformance;
                else if (systemKind != H5058CoolingSystemKind.DistrictCooling)
                    eer = machine.DeclaredEnergyEfficiencyRatio ?? definition.GenerationEnergyEfficiencyRatio;
                plv = definition.PartLoadFactor;
                rejectionPlv = definition.HeatRejectionPartLoadFactor;
                coefficientSource = "Fallback declared input after open normative selector";
                partLoadSource = "Fallback declared input after open normative selector";
            }

            // H5058-1:2025 §9.6 Eq.(25) prescribes 1.04 without an optional
            // normative bypass. Meter evidence is a separate measured-data route.
            if (systemKind == H5058CoolingSystemKind.DistrictCooling && !definition.UseDistrictCoolingSupplyFactor)
                throw new InvalidOperationException(
                    "EN45-6E5R1-H5058_EQ25: district-cooling normative supply factor 1.04 cannot be disabled");
            var fraction = fractions[i];
            var annualAllocated = annualAllocation.DeliveredTo(machine.Id);
            var monthlyAllocated = new double[12];
            var monthlyFinal = new double[12];
            for (var m = 0; m < 12; m++)
            {
                monthlyAllocated[m] = monthlyAllocations[m].DeliveredTo(machine.Id);
                monthlyFinal[m] = systemKind switch
                {
                    H5058CoolingSystemKind.AbsorptionActivatedSlab => H5058EquationKernel.Eq23AbsorptionAnnualFinalHeat(monthlyAllocated[m], thermalRatio!.Value, plv),
                    H5058CoolingSystemKind.DistrictCooling => H5058EquationKernel.Eq25DistrictCoolingAnnualFinalEnergy(monthlyAllocated[m]),
                    _ => H5058EquationKernel.Eq21CompressionAnnualFinalEnergy(monthlyAllocated[m], eer!.Value, plv)
                };
                monthlyGeneration[m] += monthlyFinal[m];
            }
            var annualFinal = systemKind switch
            {
                H5058CoolingSystemKind.AbsorptionActivatedSlab => H5058EquationKernel.Eq23AbsorptionAnnualFinalHeat(annualAllocated, thermalRatio!.Value, plv),
                H5058CoolingSystemKind.DistrictCooling => H5058EquationKernel.Eq25DistrictCoolingAnnualFinalEnergy(annualAllocated),
                _ => H5058EquationKernel.Eq21CompressionAnnualFinalEnergy(annualAllocated, eer!.Value, plv)
            };

            selectorsClosed &= machineClosed;
            machineResults.Add(new H5058GeneratorMachineResult(
                machine.Id, systemKind, machine.NominalCoolingCapacityKilowatts, fraction, annualAllocated,
                new MonthlyValues<EnergyKWh>(monthlyAllocated), eer, thermalRatio, plv, rejectionPlv,
                new MonthlyValues<EnergyKWh>(monthlyFinal), annualFinal, coefficientSource, partLoadSource));
        }

        var annualGeneration = monthlyGeneration.Sum();
        var annualMachineGeneration = machineResults.Sum(x => x.AnnualFinalEnergyKilowattHours);
        if (Math.Abs(annualGeneration - annualMachineGeneration) > 1e-7)
            diagnostics.Add(new Diagnostic("EAW-H5058-EQ19-25-004", DiagnosticSeverity.Error,
                $"Zone '{zoneId.Value}' Eq. (21)/(23)/(25) monthly and annual generation totals differ by {annualGeneration - annualMachineGeneration:R} kWh.", zoneId.Value));

        var sourceClosed = allocationClosed && definition.SourceInputsClosed && nominalCapacityProvided && selectorsClosed;
        return new H5058Eq19To25GenerationLedger(
            annualRlt, annualStatic, annualTotal, machineResults,
            new MonthlyValues<EnergyKWh>(monthlyGeneration), annualMachineGeneration,
            sourceClosed, Eq19To25InterpretationProfile,
            $"ÖNORM H 5058-1:2025-10 Eq. (19)-(25); machines={machineResults.Count}; Eq.(20) allocation={(machineResults.Count == 1 ? "single-machine fraction 1" : "nominal-capacity weighted")}; direct Tables 7-12 selectors={(selectorsClosed ? "closed" : "open")}." );
    }

    private static H5058Eq26To31AuxiliaryLedger BuildEq26To31AuxiliaryLedger(
        H5058CoolingDefinition definition,
        H5058Eq1To18MonthlyLedger eq1To18,
        H5058Eq19To25GenerationLedger eq19To25,
        ResolvedUsageProfile usageProfile,
        H5058OperatingTimeBoundary.Receipt runtime,
        ICollection<Diagnostic> diagnostics,
        ZoneId zoneId)
    {
        var dailyRltHours = runtime.DailyRltHours;
        var usageDays = runtime.UsageDays;
        var monthlyOperatingHours = runtime.OperatingHours;
        var annualOperatingHours = H5058EquationKernel.Eq30AnnualHeatRejectionOperatingHours(monthlyOperatingHours);
        var rejectionMode = definition.HeatRejectionEquationMode == H5058HeatRejectionEquationMode.Auto
            ? (definition.HeatRejectionKind == H5058HeatRejectionKind.None ? H5058HeatRejectionEquationMode.NominalCapacityOperatingTimeEq26 : H5058HeatRejectionEquationMode.NominalCapacityOperatingTimeEq26)
            : definition.HeatRejectionEquationMode;
        var qR = definition.HeatRejectionKind == H5058HeatRejectionKind.None
            ? 0.0
            : H5058NormativeDefaults.RejectionSpecificElectricityRatio(definition.HeatRejectionKind, definition.HeatRejectionAdditionalSilencer);

        var rejectionMachines = new List<H5058HeatRejectionMachineResult>();
        var annualRejection = 0.0;
        var rejectionClosed = eq19To25.SourceInputsClosed;
        if (definition.HeatRejectionKind != H5058HeatRejectionKind.None)
        {
            foreach (var machine in eq19To25.Machines)
            {
                var fR = machine.HeatRejectionPartLoadFactor;
                if (!fR.HasValue)
                {
                    rejectionClosed = false;
                    diagnostics.Add(new Diagnostic("EAW-H5058-EQ26-31-001", DiagnosticSeverity.Warning,
                        $"Zone '{zoneId.Value}', machine '{machine.Id}' has no direct Table 9 heat-rejection factor fR.", zoneId.Value));
                    continue;
                }
                double nominalRejection;
                string capacitySource;
                if (machine.SystemKind == H5058CoolingSystemKind.AbsorptionActivatedSlab)
                {
                    if (!machine.AbsorptionThermalRatio.HasValue) { rejectionClosed = false; continue; }
                    nominalRejection = H5058EquationKernel.Eq29AbsorptionNominalHeatRejectionCapacity(machine.NominalCoolingCapacityKilowatts, machine.AbsorptionThermalRatio.Value);
                    capacitySource = "ÖNORM H 5058-1:2025-10 Eq. (29)";
                }
                else
                {
                    if (!machine.EnergyEfficiencyRatio.HasValue) { rejectionClosed = false; continue; }
                    nominalRejection = H5058EquationKernel.Eq28CompressionNominalHeatRejectionCapacity(machine.NominalCoolingCapacityKilowatts, machine.EnergyEfficiencyRatio.Value);
                    capacitySource = "ÖNORM H 5058-1:2025-10 Eq. (28)";
                }
                var contribution = rejectionMode == H5058HeatRejectionEquationMode.SilentCoolingEq27
                    ? H5058EquationKernel.Eq27SilentCoolingAnnualHeatRejectionElectricity(machine.AnnualAllocatedGeneratorUsefulCoolingKilowattHours, qR)
                    : H5058EquationKernel.Eq26AnnualHeatRejectionElectricity(nominalRejection, qR, fR.Value, annualOperatingHours);
                annualRejection += contribution;
                rejectionMachines.Add(new H5058HeatRejectionMachineResult(machine.Id, machine.SystemKind,
                    machine.NominalCoolingCapacityKilowatts, machine.EnergyEfficiencyRatio, machine.AbsorptionThermalRatio,
                    nominalRejection, fR.Value, contribution, capacitySource, machine.PartLoadSource));
            }
        }

        var monthlyRejection = new double[12];
        var allocateByUsefulCooling = eq19To25.AnnualTotalGeneratorUsefulCoolingKilowattHours > 1e-15;
        for (var m = 0; m < 12; m++)
            monthlyRejection[m] = allocateByUsefulCooling
                ? H5058EquationKernel.AllocateAnnualEnergyByMonthlyUsefulShare(
                    annualRejection, eq1To18.TotalGeneratorUsefulCooling[m], eq19To25.AnnualTotalGeneratorUsefulCoolingKilowattHours)
                : (annualOperatingHours <= 1e-15 ? 0.0 : annualRejection * monthlyOperatingHours[m] / annualOperatingHours);

        var roomFanRatio = definition.RoomFanKind == H5058RoomFanKind.None ? 0.0 : H5058NormativeDefaults.RoomFan(definition.RoomFanKind).EnergyRatio;
        var monthlyRoomFan = new double[12];
        for (var m = 0; m < 12; m++)
            monthlyRoomFan[m] = definition.RoomFanKind == H5058RoomFanKind.None ? 0.0 :
                H5058EquationKernel.Eq31RoomFanElectricity(roomFanRatio, eq1To18.StaticGeneratorUsefulCooling[m], dailyRltHours, usageDays[m]);

        var sourceClosed = eq19To25.SourceInputsClosed && rejectionClosed && double.IsFinite(dailyRltHours) && dailyRltHours >= 0.0;
        return new H5058Eq26To31AuxiliaryLedger(
            definition.HeatRejectionKind, rejectionMode, qR,
            new MonthlyValues<DurationHours>(monthlyOperatingHours), annualOperatingHours,
            rejectionMachines, rejectionMachines.Sum(x => x.NominalHeatRejectionCapacityKilowatts), annualRejection,
            new MonthlyValues<EnergyKWh>(monthlyRejection), definition.RoomFanKind, roomFanRatio, dailyRltHours,
            new MonthlyValues<DaysPerMonth>(usageDays), new MonthlyValues<EnergyKWh>(monthlyRoomFan), monthlyRoomFan.Sum(),
            sourceClosed, Eq26To31InterpretationProfile,
            $"ÖNORM H 5058-1:2025-10 Eq. (26)-(31), Table 6 and Table 13; operating-time={definition.CoolingOperatingTimeKind}; monthly rejection allocation={(allocateByUsefulCooling ? Eq26MonthlyAllocationProfile : "AT2025-H5058-EQ26-MONTHLY-OPERATING-HOURS-FALLBACK-v1")}; usage-profile={usageProfile.Id.Value}; runtime-source={runtime.Source}.");
    }


    private static H5058Eq32To60PumpLedger BuildEq32To60PumpLedger(
        H5058CoolingDefinition definition, H5058Eq1To18MonthlyLedger eq1To18, H5058Eq19To25GenerationLedger eq19To25,
        H5058OperatingTimeBoundary.Receipt runtime, double conditionedFloorAreaSquareMetres,
        H5058StaticCoolingSystemKind staticSystem, H5058RltCoolingMediumKind rltMedium,
        ICollection<Diagnostic> diagnostics, ZoneId zoneId, H5058DiagnosticBoundary? boundary = null)
    {
        var staticWaterRequired = staticSystem is not H5058StaticCoolingSystemKind.None and not H5058StaticCoolingSystemKind.DirectExpansion;
        var rltWaterRequired = rltMedium is H5058RltCoolingMediumKind.ChilledWater6_12 or H5058RltCoolingMediumKind.ChilledWater14_18 or H5058RltCoolingMediumKind.ChilledWater18_20 or H5058RltCoolingMediumKind.FreeCoolingTower;
        var staticLedger = BuildPumpCircuitLedger(H5058PumpCircuitKind.Static, staticWaterRequired, definition.StaticPumpCircuit, definition, eq1To18, eq19To25, runtime, conditionedFloorAreaSquareMetres, staticSystem, rltMedium, diagnostics, zoneId, boundary);
        var rltLedger = BuildPumpCircuitLedger(H5058PumpCircuitKind.Rlt, rltWaterRequired, definition.RltPumpCircuit, definition, eq1To18, eq19To25, runtime, conditionedFloorAreaSquareMetres, staticSystem, rltMedium, diagnostics, zoneId, boundary);
        var sourceClosed = eq1To18.SourceInputsClosed && eq19To25.SourceInputsClosed && staticLedger.SourceInputsClosed && rltLedger.SourceInputsClosed;
        return new H5058Eq32To60PumpLedger(staticLedger, rltLedger,
            H5058EquationKernel.Eq32AnnualStaticPumpElectricity(staticLedger.MonthlyPumpElectricity.ToArray()),
            H5058EquationKernel.Eq33AnnualRltPumpElectricity(rltLedger.MonthlyPumpElectricity.ToArray()),
            sourceClosed, Eq32To60InterpretationProfile,
            "ÖNORM H 5058-1:2025-10 Eq. (32)-(60), Tables 14-16. Eq. (43)/(44) volume flow is bound dimensionally to m³/s; Table 1 prints m³/h. Components named by H 5058-2 but absent from printed Eq. (40)/(41) and Table 14 are not invented.");
    }

    private static H5058PumpCircuitLedger BuildPumpCircuitLedger(
        H5058PumpCircuitKind circuitKind, bool required, H5058PumpCircuitDefinition? circuit,
        H5058CoolingDefinition definition, H5058Eq1To18MonthlyLedger eq1To18, H5058Eq19To25GenerationLedger eq19To25,
        H5058OperatingTimeBoundary.Receipt runtime, double conditionedFloorAreaSquareMetres,
        H5058StaticCoolingSystemKind staticSystem, H5058RltCoolingMediumKind rltMedium,
        ICollection<Diagnostic> diagnostics, ZoneId zoneId, H5058DiagnosticBoundary? boundary = null)
    {
        var zeroHours = MonthlyValues<DurationHours>.Zero; var zeroEnergy = MonthlyValues<EnergyKWh>.Zero; var zeroFraction = MonthlyValues<DimensionlessFraction>.Zero;
        if (!required)
            return new H5058PumpCircuitLedger(circuitKind, false, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, false, null, 1, 1, 0, 0, zeroHours, zeroEnergy, zeroFraction, zeroFraction, zeroEnergy, zeroEnergy, 0, true, "No water-side pump circuit exists for this topology; Eq. (32)-(60) contribution is exactly zero.");
        if (circuit is null)
        {
            diagnostics.Add(new Diagnostic("EAW-H5058-EQ32-60-001", DiagnosticSeverity.Warning, $"Zone '{zoneId.Value}' requires a {circuitKind} water-side pump circuit, but no typed Eq. (32)-(60) circuit definition was supplied. No pump energy is invented.", zoneId.Value));
            return new H5058PumpCircuitLedger(circuitKind, true, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, false, null, 1, 1, 0, 0, zeroHours, zeroEnergy, zeroFraction, zeroFraction, zeroEnergy, zeroEnergy, 0, false, "Required typed pump circuit missing; fail-visible zero result.");
        }
        var monthlyUseful = circuitKind == H5058PumpCircuitKind.Static ? eq1To18.StaticGeneratorUsefulCooling : eq1To18.RltGeneratorUsefulCooling;
        var annualBranch = monthlyUseful.AnnualSum; var annualTotal = eq19To25.AnnualTotalGeneratorUsefulCoolingKilowattHours; var totalNominal = eq19To25.Machines.Sum(x => x.NominalCoolingCapacityKilowatts);
        var districtTransfer = circuitKind==H5058PumpCircuitKind.Static && eq19To25.Machines is [{SystemKind:H5058CoolingSystemKind.DistrictCooling}] &&
            ValidPhysicalPump(circuit) && circuit.DistrictTransferDesignCoolingKilowatts is double transferDuty &&
            double.IsFinite(transferDuty) && transferDuty>0;
        if (annualTotal <= 1e-15)
            diagnostics.Add(new Diagnostic("EAW-H5058-EQ49-50-ZERO", DiagnosticSeverity.Information,
                $"Zone '{zoneId.Value}', {circuitKind} pump: Eq. (49)/(50) has a zero annual denominator. The deterministic zero-load limit assigns zero nominal circuit capacity; no capacity is inferred from H 5058-2 pump targets.", zoneId.Value));
        var nominalBranch = circuitKind == H5058PumpCircuitKind.Static ? H5058EquationKernel.Eq49StaticNominalCapacity(totalNominal, annualBranch, annualTotal) : H5058EquationKernel.Eq50RltNominalCapacity(totalNominal, annualBranch, annualTotal);
        var branchShare = annualTotal <= 1e-15 ? 0.0 : annualBranch / annualTotal; var designCapacity = 0.0; var coefficientClosed = true;
        foreach (var machine in eq19To25.Machines)
        {
            var nominalForCircuit = machine.NominalCoolingCapacityKilowatts * branchShare;
            if (districtTransfer)
            {
                designCapacity = circuit.DistrictTransferDesignCoolingKilowatts!.Value;
            }
            else if (machine.SystemKind == H5058CoolingSystemKind.AbsorptionActivatedSlab)
            {
                if (!machine.AbsorptionThermalRatio.HasValue) { coefficientClosed = false; continue; }
                designCapacity += circuitKind == H5058PumpCircuitKind.Static ? H5058EquationKernel.Eq47StaticAbsorptionDesignCapacity(nominalForCircuit, machine.AbsorptionThermalRatio.Value) : H5058EquationKernel.Eq48RltAbsorptionDesignCapacity(nominalForCircuit, machine.AbsorptionThermalRatio.Value);
            }
            else
            {
                if (!machine.EnergyEfficiencyRatio.HasValue) { coefficientClosed = false; continue; }
                designCapacity += circuitKind == H5058PumpCircuitKind.Static ? H5058EquationKernel.Eq45StaticCompressionDesignCapacity(nominalForCircuit, machine.EnergyEfficiencyRatio.Value) : H5058EquationKernel.Eq46RltCompressionDesignCapacity(nominalForCircuit, machine.EnergyEfficiencyRatio.Value);
            }
        }
        var spread = circuitKind == H5058PumpCircuitKind.Static ? H5058NormativeDefaults.StaticCoolingTemperatureSpreadKelvin(staticSystem) : H5058NormativeDefaults.RltCoolingTemperatureSpreadKelvin(rltMedium);
        if (boundary?.UseSixKelvinActivatedSlabSpread == true && circuitKind == H5058PumpCircuitKind.Static && staticSystem == H5058StaticCoolingSystemKind.ActivatedSlab18_20) spread = 6.0;
        // A declared total circuit pressure is used directly. Individual Table 14
        // contributions are not applied, including the unlisted transfer exchanger.
        var consumerDrop = districtTransfer ? 0 : H5058NormativeDefaults.PumpComponentPressureDropKilopascal(circuit.ConsumerHeatExchanger);
        var generatorDrop = districtTransfer ? 0 : H5058NormativeDefaults.PumpComponentPressureDropKilopascal(circuit.GeneratorHeatExchanger);
        var valveDrop = districtTransfer ? 0 : H5058NormativeDefaults.PumpControlValvePressureDropKilopascal(circuit.ControlValve, consumerDrop);
        var pressure = circuit.DeclaredDesignPressurePascal ?? (circuitKind == H5058PumpCircuitKind.Static ? H5058EquationKernel.Eq40StaticDesignPressure(conditionedFloorAreaSquareMetres, generatorDrop, valveDrop, consumerDrop) : H5058EquationKernel.Eq41RltDesignPressure(conditionedFloorAreaSquareMetres, generatorDrop, valveDrop, consumerDrop));
        var flow = circuit.DeclaredDesignVolumeFlowCubicMetresPerSecond ?? (circuitKind == H5058PumpCircuitKind.Static ? H5058EquationKernel.Eq43StaticDesignVolumeFlow(designCapacity, spread) : H5058EquationKernel.Eq44RltDesignVolumeFlow(designCapacity, spread));
        var hydraulicPower = circuitKind == H5058PumpCircuitKind.Static ? H5058EquationKernel.Eq38StaticHydraulicPower(pressure, flow) : H5058EquationKernel.Eq39RltHydraulicPower(pressure, flow);
        var balancing = H5058NormativeDefaults.HydraulicBalancingFactor(circuit.HydraulicallyBalanced); var adaptation = H5058NormativeDefaults.PumpAdaptationFactor(circuit.Adaptation); var buildingFactor = H5058NormativeDefaults.PumpBuildingFactor(circuit.ExistingBuilding); var (cp1, cp2) = H5058NormativeDefaults.PumpControlCoefficients(circuit.PumpControl);
        var pumpEfficiency = hydraulicPower <= 1e-15 ? 0.0 : circuit.DeclaredNominalElectricalPowerKilowatts.HasValue
            ? (circuitKind == H5058PumpCircuitKind.Static ? H5058EquationKernel.Eq57StaticPumpEfficiencyFactor(circuit.DeclaredNominalElectricalPowerKilowatts.Value, hydraulicPower) : H5058EquationKernel.Eq58RltPumpEfficiencyFactor(circuit.DeclaredNominalElectricalPowerKilowatts.Value, hydraulicPower))
            : (circuitKind == H5058PumpCircuitKind.Static ? H5058EquationKernel.Eq59StaticDefaultPumpEfficiencyFactor(hydraulicPower, adaptation, buildingFactor) : H5058EquationKernel.Eq60RltDefaultPumpEfficiencyFactor(hydraulicPower, adaptation, buildingFactor));
        var hours = runtime.OperatingHours; var beta = new double[12]; var effort = new double[12]; var hydraulic = new double[12]; var electricity = new double[12];
        var operatingBoundaryClosed = true;
        for (var m = 0; m < 12; m++)
        {
            if (monthlyUseful[m] <= 1e-15) continue;
            if (hours[m] <= 1e-15 || designCapacity <= 1e-15 || hydraulicPower <= 1e-15)
            {
                operatingBoundaryClosed = false;
                diagnostics.Add(new Diagnostic("EAW-H5058-PUMP-OPERATING-001", DiagnosticSeverity.Error,
                    $"Zone '{zoneId.Value}', {circuitKind} pump month {m+1}: positive useful cooling with zero operating hours, capacity or hydraulic power; pump energy remains unresolved.", zoneId.Value));
                continue;
            }
            beta[m] = circuitKind == H5058PumpCircuitKind.Static ? H5058EquationKernel.Eq51StaticLoadFactor(monthlyUseful[m], designCapacity, hours[m]) : H5058EquationKernel.Eq52RltLoadFactor(monthlyUseful[m], designCapacity, hours[m]);
            if (circuit.OverflowLoadFactor.HasValue && circuit.MinimumFlowCubicMetresPerSecond.HasValue)
                beta[m] = circuitKind == H5058PumpCircuitKind.Static ? H5058EquationKernel.Eq53StaticOverflowAdjustedLoadFactor(circuit.OverflowLoadFactor.Value, circuit.MinimumFlowCubicMetresPerSecond.Value, flow) : H5058EquationKernel.Eq54RltOverflowAdjustedLoadFactor(circuit.OverflowLoadFactor.Value, circuit.MinimumFlowCubicMetresPerSecond.Value, flow);
            effort[m] = circuitKind == H5058PumpCircuitKind.Static ? H5058EquationKernel.Eq55StaticDistributionEffortFactor(pumpEfficiency, cp1, cp2, beta[m]) : H5058EquationKernel.Eq56RltDistributionEffortFactor(pumpEfficiency, cp1, cp2, beta[m]);
            hydraulic[m] = circuitKind == H5058PumpCircuitKind.Static ? H5058EquationKernel.Eq36StaticHydraulicEnergy(hydraulicPower, hours[m], beta[m], balancing) : H5058EquationKernel.Eq37RltHydraulicEnergy(hydraulicPower, hours[m], beta[m], balancing);
            electricity[m] = circuitKind == H5058PumpCircuitKind.Static ? H5058EquationKernel.Eq34StaticPumpElectricity(hydraulic[m], effort[m]) : H5058EquationKernel.Eq35RltPumpElectricity(hydraulic[m], effort[m]);
        }
        diagnostics.Add(new Diagnostic("EAW-H5058-EQ32-60-SRC-001", DiagnosticSeverity.Information, $"Zone '{zoneId.Value}', {circuitKind} pump: Eq. (43)/(44) is evaluated in dimensionally consistent m³/s although Table 1 prints m³/h; Eq. (38)/(39) then returns kW.", zoneId.Value));
        var sourceClosed = operatingBoundaryClosed && eq1To18.SourceInputsClosed && eq19To25.SourceInputsClosed && coefficientClosed && double.IsFinite(pressure) && pressure >= 0 && double.IsFinite(flow) && flow >= 0 && double.IsFinite(hydraulicPower) && hydraulicPower >= 0 && double.IsFinite(pumpEfficiency) && pumpEfficiency >= 0;
        return new H5058PumpCircuitLedger(circuitKind, true, nominalBranch, designCapacity, spread, flow, pressure, conditionedFloorAreaSquareMetres, generatorDrop, valveDrop, consumerDrop, hydraulicPower,
            balancing, pumpEfficiency, circuit.DeclaredNominalElectricalPowerKilowatts.HasValue, circuit.DeclaredNominalElectricalPowerKilowatts, adaptation, buildingFactor, cp1, cp2,
            new MonthlyValues<DurationHours>(hours), monthlyUseful, new MonthlyValues<DimensionlessFraction>(beta), new MonthlyValues<DimensionlessFraction>(effort), new MonthlyValues<EnergyKWh>(hydraulic), new MonthlyValues<EnergyKWh>(electricity), electricity.Sum(), sourceClosed,
            $"ÖNORM H 5058-1:2025-10 Eq. (32)-(60); {circuit.SourceNote}; {(districtTransfer?"declared total design head and building-side capacity; component pressure defaults not applied; ":"")}zero-load months use the explicit digital limit Qpump=0 because Eq. (55)/(56) is singular at β=0; Eq. (49)/(50) zero-denominator cases use zero nominal branch capacity.");
    }

    private static H5058CoolingTopology ResolveTopology(H5058CoolingDefinition definition) => definition.CoolingTopology != H5058CoolingTopology.Auto
        ? definition.CoolingTopology
        : definition.SystemKind switch
        {
            H5058CoolingSystemKind.WaterCooledCentralCompression => H5058CoolingTopology.RltOnly,
            H5058CoolingSystemKind.RltPlusFanCoilCompression => H5058CoolingTopology.CombinedRltAndStatic,
            H5058CoolingSystemKind.None => H5058CoolingTopology.Auto,
            _ => H5058CoolingTopology.StaticOrDecentralOnly
        };

    private static H5058RltCoolingMediumKind ResolveRltMedium(H5058CoolingDefinition definition, bool hasRlt)
    {
        if (!hasRlt) return H5058RltCoolingMediumKind.None;
        if (definition.RltCoolingMedium != H5058RltCoolingMediumKind.None) return definition.RltCoolingMedium;
        return definition.ChilledWaterTemperatures switch
        {
            H5058ChilledWaterTemperaturePair.C6_0 => H5058RltCoolingMediumKind.ChilledWater6_12,
            H5058ChilledWaterTemperaturePair.C14_8 => H5058RltCoolingMediumKind.ChilledWater14_18,
            _ => H5058RltCoolingMediumKind.None
        };
    }

    private static H5058StaticCoolingSystemKind ResolveStaticSystem(H5058CoolingDefinition definition, bool hasStatic)
    {
        if (!hasStatic) return H5058StaticCoolingSystemKind.None;
        if (definition.StaticCoolingSystem != H5058StaticCoolingSystemKind.None) return definition.StaticCoolingSystem;
        return definition.SystemKind switch
        {
            H5058CoolingSystemKind.AirCooledRoomCompression => H5058StaticCoolingSystemKind.DirectExpansion,
            H5058CoolingSystemKind.RltPlusFanCoilCompression => H5058StaticCoolingSystemKind.ChilledWater6_12,
            H5058CoolingSystemKind.AbsorptionActivatedSlab => H5058StaticCoolingSystemKind.ActivatedSlab18_20,
            _ => H5058StaticCoolingSystemKind.None
        };
    }

    public H5050ExternalSystemEnergy ToH5050Transfer(H5058CoolingResult result, H5050ExternalSystemEnergy? external = null)
    {
        ArgumentNullException.ThrowIfNull(result);
        external ??= new H5050ExternalSystemEnergy();
        var existing = external.CarrierResolvedFlows?.ToList() ?? new List<H5050MonthlyEnergyFlow>();

        foreach (var zone in result.Zones)
        {
            // H 5050-1:2025-10 Eq. (93) distinguishes the cooling-machine final-energy carrier
            // from electrical cooling auxiliaries. Preserve the typed Eq. (61) components instead
            // of assigning the complete QKEB series to one carrier.
            if (zone.Eq61To64 is not { } finalLedger)
            {
                existing.Add(new H5050MonthlyEnergyFlow(
                    H5050EnergyUse.Cooling,
                    zone.SystemKind == H5058CoolingSystemKind.DistrictCooling
                        ? H5050EnergyCarrier.DistrictCoolingUnrated : zone.FinalEnergyCarrier,
                    zone.CoolingFinalEnergy,
                    $"ÖNORM H 5058-1:2025-10 integrated cooling fallback — {zone.SystemKind}"));
                continue;
            }

            // Keep the PHYSICAL source products distinct, including mixed cooling networks.
            // Annual district-cooling kWh have NO OIB section 7 conversion factor; in particular
            // they are neither electricity nor renewable district heating.
            var mainCoolingInput = H5050EquationKernel.Sum(
                finalLedger.MonthlyCompressionMachineElectricity,
                finalLedger.MonthlyAbsorptionMachineHeat,
                finalLedger.MonthlyDistrictCoolingEnergy);
            var electricalCoolingAuxiliary = H5050EquationKernel.Sum(
                finalLedger.MonthlyHeatRejectionElectricity,
                finalLedger.MonthlyRltPumpElectricity,
                finalLedger.MonthlyStaticPumpElectricity,
                finalLedger.MonthlyRoomFanElectricity);
            // H 5057 air-transport electricity is physically a ventilation-motor service even
            // when it is evaluated for the cooling period.  Keeping it inside H5058 QKEB is
            // required for the normative identity, but the H5050 carrier ledger must preserve
            // service provenance so Charts does not show summer fan energy as zero ventilation
            // and simultaneously bury it in "Cooling".
            var ventilationFanElectricity = finalLedger.MonthlyAirTransportCoolingElectricity;
            var recomposed = H5050EquationKernel.Sum(mainCoolingInput, electricalCoolingAuxiliary, ventilationFanElectricity);

            for (var month = 0; month < 12; month++)
            {
                if (Math.Abs(recomposed[month] - finalLedger.MonthlyCoolingEnergyDemand[month]) > 1e-8)
                    throw new InvalidOperationException(
                        $"H 5058 Eq. (61) to H 5050 Eq. (93) carrier transfer does not close for zone '{zone.ZoneId.Value}', month {month + 1}: " +
                        $"components={recomposed[month]:R} kWh, QKEB={finalLedger.MonthlyCoolingEnergyDemand[month]:R} kWh.");
            }

            if (finalLedger.MonthlyCompressionMachineElectricity.AnnualSum > 0.0)
                existing.Add(new H5050MonthlyEnergyFlow(
                    H5050EnergyUse.Cooling, H5050EnergyCarrier.Electricity,
                    finalLedger.MonthlyCompressionMachineElectricity,
                    $"ÖNORM H 5058-1:2025-10 compression electricity — {zone.SystemKind}"));
            if (finalLedger.MonthlyAbsorptionMachineHeat.AnnualSum > 0.0)
            {
                // Heat-powered absorption is distinct from imported CHILLED water. The
                // existing source-validated absorption carrier remains unchanged.
                if (zone.SystemKind == H5058CoolingSystemKind.DistrictCooling)
                    throw new InvalidOperationException(
                        "EN45-6E5-MIXED_ABSORPTION: absorption source carrier cannot be inferred from a district-cooling-only generator.");
                existing.Add(new H5050MonthlyEnergyFlow(
                    H5050EnergyUse.Cooling, zone.FinalEnergyCarrier,
                    finalLedger.MonthlyAbsorptionMachineHeat,
                    $"ÖNORM H 5058-1:2025-10 absorption heat — {zone.SystemKind}"));
            }
            if (finalLedger.MonthlyDistrictCoolingEnergy.AnnualSum > 0.0)
                existing.Add(new H5050MonthlyEnergyFlow(
                    H5050EnergyUse.Cooling, H5050EnergyCarrier.DistrictCoolingUnrated,
                    finalLedger.MonthlyDistrictCoolingEnergy,
                    $"ÖNORM H 5058-1:2025-10 physical purchased chilled energy — {zone.SystemKind}; national OIB carrier HOLD"));
            if (electricalCoolingAuxiliary.AnnualSum > 0.0)
                existing.Add(new H5050MonthlyEnergyFlow(
                    H5050EnergyUse.Cooling,
                    H5050EnergyCarrier.Electricity,
                    electricalCoolingAuxiliary,
                    $"ÖNORM H 5058-1:2025-10 electrical cooling auxiliaries — {zone.SystemKind}")
                {
                    NativeAuxiliaryComponents = H5050NativeAuxiliaryProvenance.FromH5058(
                        zone.ZoneId.Value,electricalCoolingAuxiliary,
                        ("HEAT_REJECTION", "DISTRIBUTION",finalLedger.MonthlyHeatRejectionElectricity),
                        ("RLT_PUMP", "DISTRIBUTION",finalLedger.MonthlyRltPumpElectricity),
                        ("STATIC_PUMP", "DISTRIBUTION",finalLedger.MonthlyStaticPumpElectricity),
                        ("ROOM_FAN", "EMISSION",finalLedger.MonthlyRoomFanElectricity))
                });
            if (ventilationFanElectricity.AnnualSum > 0.0)
                existing.Add(new H5050MonthlyEnergyFlow(
                    H5050EnergyUse.Ventilation,
                    H5050EnergyCarrier.Electricity,
                    ventilationFanElectricity,
                    $"ÖNORM H 5058-1/H 5057-1:2025 cooling-period air-transport electricity — {zone.SystemKind}")
                {
                    NativeAuxiliaryComponents = H5050NativeAuxiliaryProvenance.SingleAggregate(
                        "H5057",zone.ZoneId.Value,"COOLING_AIR_TRANSPORT","VENTILATION",
                        ventilationFanElectricity,"H5057 cooling-period aggregate transferred through H5058")
                });
        }

        if (result.ResidentialFanOnly.Count>0 && (external.VentilationFinalEnergy is not null || external.CoolingFinalEnergy is not null ||
            existing.Any(x=>x.Use is H5050EnergyUse.Ventilation or H5050EnergyUse.Cooling)))
            throw new InvalidOperationException("EAW-H5058-RES-B10F-OWNER: competing external ventilation/cooling electricity or unsupported mixed cooling route.");
        foreach(var fan in result.ResidentialFanOnly)
            if(fan.Electricity.AnnualSum>0)
                existing.Add(new H5050MonthlyEnergyFlow(H5050EnergyUse.Ventilation,H5050EnergyCarrier.Electricity,fan.Electricity,
                    "H5058 Eq.61 / H5057 residential cooling-period fan; outside H5050 residential EEB/PEB scope")
                { ResidentialCoolingFanOutsideNormativeScope=true, NativeSourceZoneId=fan.ZoneId.Value,
                  NativeAuxiliaryComponents=H5050NativeAuxiliaryProvenance.SingleAggregate("H5057",fan.ZoneId.Value,"RESIDENTIAL_COOLING_AIR_TRANSPORT","VENTILATION",fan.Electricity,"H5058 Eq.61 fan-only") });
        return external with
        {
            // Avoid duplicate generic cooling fallback for the carrier-resolved fan receipt.
            CoolingFinalEnergy = result.ResidentialFanOnly.Count>0 ? H5050EquationKernel.Sum(result.Zones.Select(z=>z.CoolingFinalEnergy).ToArray()) : result.TotalFinalEnergy,
            CarrierResolvedFlows = existing.ToArray(),
            H5058FinalEnergyIntegrated = result.FinalEnergyIntegrated
        };
    }
}
