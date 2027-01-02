using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Calculation.Ventilation;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Normative.At2025.H5057_1;

/// <summary>
/// Internal H 5057 pre/post-balance service. Pre-balance materializes monthly RLT air-change rates for
/// B 8110. Post-balance derives fan final energy and conditioning useful energy. The method is deliberately
/// fail-visible: a branch can execute while SourceInputsClosed remains false until all H 5057 default/table
/// rows required by that physical definition are exact and independently validated.
/// </summary>
public sealed class H5057RltCalculator
{
    private static readonly double[] CalendarDays = { 31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };

    // H 5057-1, text preceding Eq.104: HWB contains only hygienic renewal.
    // The full process rate stays on the equipment pre-balance for fan, coil
    // and excess-air correction. Do not change the cooling/night calendar.
    public static IReadOnlyList<NonResidentialRltAirChangeTransfer> BuildingHeatingTransfers(
        EawProject project, IReadOnlyList<H5057RltDefinition> definitions,
        IUsageProfileService profiles, H5057RltResult pre)
    {
        var process=definitions.Where(d=>d.SystemKind is H5057SystemKind.ConstantVolumeProcess or
            H5057SystemKind.VariableVolumeProcess).Where(d=>d.Conditioning!=H5057ConditioningKind.None)
            .Select(d=>d.VentilationId).ToHashSet();
        return pre.AirChangeTransfers.Select(t=>
        {
            if(!process.Contains(t.VentilationId))return t;
            var branch=project.VentilationDefinitions.Single(v=>v.Id==t.VentilationId);
            var zones=branch.ZoneIds.Select(id=>project.UseZones.Single(z=>z.Id==id))
                .Select(z=>(Volume:B8110ReferenceGeometryConventions.ResolveZoneVentilationReferenceVolumeCubicMetres(project,z),
                            Profile:z.ResolveUsageProfile(profiles))).ToArray();
            var volume=zones.Sum(x=>x.Volume);
            if(!double.IsFinite(volume)||volume<=0)
                throw new InvalidOperationException("Process ventilation has no positive building volume.");
            var renewal=Enumerable.Range(0,12).Select(m=>zones.Sum(x=>x.Volume*
                H5057EquationKernel.Eq10AirRenewalMonthlyAirChange(x.Profile.HygienicAirChangePerHour,
                    x.Profile.DailyUsageHours,x.Profile.MonthlyUsageDays[m],CalendarDays[m]))/volume).ToArray();
            return new NonResidentialRltAirChangeTransfer(t.VentilationId,
                new MonthlyValues<AirChangeRatePerHour>(renewal),t.CoolingAirChangeRates,
                "H 5057-1 Eq.10/104 hygienic HWB transfer; process flow retained by RLT.");
        }).ToArray();
    }

    public H5057RltResult CalculatePreBalance(
        EawProject project,
        IReadOnlyList<H5057RltDefinition>? definitions,
        IUsageProfileService profiles,
        IReadOnlyList<NonResidentialRltAirChangeTransfer>? compatibilityOverrides = null)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(profiles);
        var diagnostics = new List<Diagnostic>();
        var defs = (definitions ?? Array.Empty<H5057RltDefinition>()).ToDictionary(x => x.VentilationId);
        var overrideMap = (compatibilityOverrides ?? Array.Empty<NonResidentialRltAirChangeTransfer>()).ToDictionary(x => x.VentilationId);
        var results = new List<H5057ZoneResult>();
        var transfers = new List<NonResidentialRltAirChangeTransfer>();

        if (project.RegulatoryContext.BuildingCategory != BuildingCategory.NonResidentialBuilding)
            return ResidentialPreBalance(project, defs, overrideMap, profiles);

        foreach (var ventilation in project.VentilationDefinitions)
        {
            if (ventilation.Mode == VentilationMode.Natural) continue;

            if (overrideMap.TryGetValue(ventilation.Id, out var legacy))
            {
                if(defs.TryGetValue(ventilation.Id,out var declared) && declared.UseDeclaredNightBuildingTransfer)
                    throw new InvalidOperationException("REF9V: declared night-airflow transfer cannot compete with an external ACH transfer.");
                transfers.Add(legacy);
                defs.TryGetValue(ventilation.Id, out var overrideDefinition);
                foreach (var zoneId in ventilation.ZoneIds)
                    results.Add(EmptyZone(zoneId, ventilation.Id,
                        overrideDefinition?.SystemKind ?? H5057SystemKind.AirRenewal,
                        overrideDefinition?.Conditioning ?? H5057ConditioningKind.None,
                        legacy.HeatingAirChangeRates, legacy.CoolingAirChangeRates,
                        overrideDefinition?.SourceInputsClosed ?? false,
                        overrideDefinition is null
                            ? "Explicit monthly RLT ACH compatibility transfer supplied; fan/conditioning final-energy inputs remain source-open."
                            : "Explicit monthly RLT ACH compatibility transfer supplied together with a typed H 5057 definition; downstream fan/conditioning calculation uses that definition."));
                continue;
            }

            if (!defs.TryGetValue(ventilation.Id, out var definition))
            {
                diagnostics.Add(new Diagnostic("EAW-H5057-PRE-001", DiagnosticSeverity.Error,
                    $"Mechanical/mixed non-residential ventilation '{ventilation.Id.Value}' has no H 5057 system definition and no explicit monthly compatibility transfer."));
                continue;
            }

            foreach (var zoneId in ventilation.ZoneIds)
            {
                var zone = project.UseZones.FirstOrDefault(x => x.Id == zoneId);
                if (zone is null) continue;
                var profile = zone.ResolveUsageProfile(profiles);
                if((definition.IsCoupledNightCalendar||definition.IsComparativeNightCalendar) && !definition.UseDeclaredNightBuildingTransfer)
                    throw new InvalidOperationException("REF11C: derived night calendar requires declared transfer semantics.");
                if(definition.UseDeclaredNightBuildingTransfer)
                    ValidateDeclaredNightBuildingTransfer(profile,definition,ventilation);
                var (h, c) = MonthlyAirChanges(profile, definition, ventilation);
                results.Add(EmptyZone(zoneId, ventilation.Id, definition.SystemKind, definition.Conditioning,
                    h, c, definition.SourceInputsClosed, definition.SourceNote));
            }

            var served = results.Where(x => x.VentilationId == ventilation.Id).ToArray();
            if (served.Length > 0)
            {
                // B 8110 transfer is referred to the mechanically served volume. For a shared system,
                // use the volume-weighted mean monthly rate to preserve total volume flow.
                var volumes = served.Select(x =>
                {
                    var zone = project.UseZones.First(z => z.Id == x.ZoneId);
                    return B8110ReferenceGeometryConventions.ResolveZoneVentilationReferenceVolumeCubicMetres(project, zone);
                }).ToArray();
                var totalV = Math.Max(1e-12, volumes.Sum());
                var mh = new double[12]; var mc = new double[12];
                for (var m = 0; m < 12; m++)
                for (var z = 0; z < served.Length; z++)
                {
                    mh[m] += served[z].HeatingAirChangeRates[m] * volumes[z] / totalV;
                    mc[m] += served[z].CoolingAirChangeRates[m] * volumes[z] / totalV;
                }
                transfers.Add(new NonResidentialRltAirChangeTransfer(ventilation.Id,
                    new MonthlyValues<AirChangeRatePerHour>(mh), new MonthlyValues<AirChangeRatePerHour>(mc),
                    $"ÖNORM H 5057-1:2025-10 internal pre-balance — {definition.SourceId}"));
            }
        }

        var sourceClosed = diagnostics.All(x => x.Severity != DiagnosticSeverity.Error) && results.All(x => x.SourceInputsClosed);
        return new H5057RltResult(results, transfers, diagnostics.OrderBy(x => x.Code, StringComparer.Ordinal).ToArray(), sourceClosed, false);
    }

    // Residential B 8110 air exchange remains owned by the residential building model.
    // Only the explicit, single-zone, fully mechanically served LE system is admitted here.
    private static H5057RltResult ResidentialPreBalance(EawProject project,
        IReadOnlyDictionary<VentilationId,H5057RltDefinition> definitions,
        IReadOnlyDictionary<VentilationId,NonResidentialRltAirChangeTransfer> overrides,
        IUsageProfileService profiles)
    {
        var zones = new List<H5057ZoneResult>();
        var diagnostics = new List<Diagnostic>();
        foreach (var v in project.VentilationDefinitions.Where(x => x.Mode != VentilationMode.Natural))
        {
            if (!definitions.TryGetValue(v.Id, out var d))
            {
                diagnostics.Add(new("EAW-H5057-RES-001", DiagnosticSeverity.Warning,
                    "Residential mechanical ventilation lacks a typed H 5057 fan definition; fan electricity is not resolved.", v.Id.Value));
                continue;
            }
            if (v.Mode != VentilationMode.Mechanical || v.MechanicalVentilatedVolumeFraction != 1 || v.ZoneIds.Count != 1 ||
                project.VentilationDefinitions.Count(x => x.Mode != VentilationMode.Natural && x.ZoneIds.Contains(v.ZoneIds[0])) != 1 ||
                overrides.ContainsKey(v.Id) || d.SystemKind != H5057SystemKind.AirRenewal || d.Conditioning != H5057ConditioningKind.None ||
                d.HumidifierKind != H5057HumidifierKind.None || d.AirHeating is not null || d.FrostProtection is not null)
            {
                diagnostics.Add(new("EAW-H5057-RES-002", DiagnosticSeverity.Warning,
                    "Residential LE fan integration requires an unconditioned, fully served single-zone mechanical system with unambiguous ownership; no substitute topology is created.", v.Id.Value));
                continue;
            }
            var z = project.UseZones.FirstOrDefault(x => x.Id == v.ZoneIds[0]);
            if (z is null) continue;
            var profile = z.ResolveUsageProfile(profiles);
            var hours = d.DailyRltHoursOverride ?? profile.DailyRltHours ?? double.NaN;
            if (!double.IsFinite(hours) || hours < 0 || hours > 24) { diagnostics.Add(new("EAW-H5057-RES-003",DiagnosticSeverity.Warning,"Residential fan daily operating hours must be explicitly available; heating or occupancy hours are not substituted.",v.Id.Value)); continue; }
            var ach = new MonthlyValues<AirChangeRatePerHour>(Enumerable.Range(0,12).Select(m =>
                H5057EquationKernel.Eq10AirRenewalMonthlyAirChange(profile.HygienicAirChangePerHour,hours,profile.MonthlyUsageDays[m],CalendarDays[m])));
            zones.Add(EmptyZone(z.Id,v.Id,d.SystemKind,d.Conditioning,ach,ach,d.SourceInputsClosed,
                "Residential LE fan-only state; no B 8110 non-residential ACH transfer.") with { ResidentialHeatingFanSourceClosed=false });
        }
        return new(zones,Array.Empty<NonResidentialRltAirChangeTransfer>(),diagnostics,diagnostics.Count==0 && zones.All(z=>z.SourceInputsClosed),false);
    }

    private static H5057ZoneResult CompleteResidentialHeatingFan(H5057ZoneResult pre, H5057RltDefinition? d,
        EawProject project, EawUseZone projectZone, VentilationDefinition ventilation, ResolvedUsageProfile profile,
        H5057ZoneOperatingPeriodResult period, List<Diagnostic> diagnostics)
    {
        // H 5057-1 §7.1.1 Eq. (38): hygienic flow only if mechanical night ventilation is excluded explicitly.
        // Annex A eligibility is not implied by B 8110 NightVentilationAvailable.
        H5057ZoneResult Hold(string code,string message)
        {
            diagnostics.Add(new(code,DiagnosticSeverity.Warning,message,pre.ZoneId.Value));
            return pre with {SourceInputsClosed=false,ResidentialHeatingFanSourceClosed=false,ResidentialAnnualFanCalculated=false,FanFinalEnergyHeating=MonthlyValues<EnergyKWh>.Zero,FanFinalEnergyCooling=MonthlyValues<EnergyKWh>.Zero,MonthlyFanReceipts=Array.Empty<H5057MonthlyFanReceipt>(),CoverageNote=message};
        }
        if (d is null || !d.SourceInputsClosed || !pre.SourceInputsClosed || !period.SourceInputsClosed)
            return Hold("EAW-H5057-RES-004","Residential fan inputs or typed H 5056 heating days are unresolved.");
        if (d.ResidentialAnnualFanBoundaryConfirmed && d.ResidentialMechanicalNightVentilation.HasValue)
        {
            var night=d.ResidentialMechanicalNightVentilation.Value;
            var nightDays=night?H5057ResidentialAnnualFan.AnnexANightDays():new double[12];
            if (d.MonthlyNightVentilationDays is { } nd && !nd.SequenceEqual(nightDays) ||
                d.NightVentilationAirChangePerHourOverride is double na && na!=(night?1.5:0) ||
                d.DailyNightVentilationHoursOverride is double nh && nh!=(night?8:0))
                return Hold("EAW-H5057-RES-B10F-HOLD","Conflicting night operation inputs.");
            var annualVolume=B8110ReferenceGeometryConventions.ResolveZoneVentilationReferenceVolumeCubicMetres(project,projectZone);
            var annualHours=d.DailyRltHoursOverride ?? profile.DailyRltHours ?? double.NaN;
            var ss=ResidentialSfp(d,project,false);var se=ResidentialSfp(d,project,true);
            if(ss is null || se is null) return Hold("EAW-H5057-RES-B10F-HOLD","Annual SFP unresolved.");
            H5057ResidentialAnnualFan.Result annual;
            try {annual=H5057ResidentialAnnualFan.Calculate(annualVolume,profile.HygienicAirChangePerHour,annualHours,ss.Value,se.Value,night,d.MaximumVolumeFlowCubicMetresPerHour,period);}
            catch(ArgumentException e){return Hold("EAW-H5057-RES-B10F-HOLD",e.Message);}
            diagnostics.Add(new("EAW-H5057-RES-B10F",DiagnosticSeverity.Warning,"Annual fan receipt; whole normative scenario remains HOLD.",pre.ZoneId.Value));
            return pre with {FanFinalEnergyHeating=annual.Heating,FanFinalEnergyCooling=annual.Cooling,ResidentialHeatingFanSourceClosed=true,
                ResidentialAnnualFanCalculated=true,SourceInputsClosed=false,MonthlyFanReceipts=annual.Receipts,EffectiveAirVolumeCubicMetres=annualVolume,
                HeatingOperatingVolumeFlowCubicMetresPerHour=Enumerable.Repeat(annual.OrdinaryFlow,12).ToArray(),DailyRltRuntimeHours=Enumerable.Repeat(annualHours,12).ToArray(),
                MonthlyUsageDays=profile.MonthlyUsageDays.ToArray(),CoverageNote="Explicit conditional annual LE; B8110 ACH unchanged; scenario HOLD."};
        }
        if (d.ResidentialMechanicalNightVentilation != false)
            return Hold("EAW-H5057-RES-005","Residential mechanical night ventilation must be explicitly excluded for Eq. (38); Eq. (39)/Annex A needs a separate admitted route.");
        var volume=B8110ReferenceGeometryConventions.ResolveZoneVentilationReferenceVolumeCubicMetres(project,projectZone);
        var flow=volume*profile.HygienicAirChangePerHour;
        var hours=d.DailyRltHoursOverride ?? profile.DailyRltHours ?? double.NaN;
        if (!double.IsFinite(flow) || flow<=0 || !double.IsFinite(hours) || hours<0 || hours>24 ||
            (d.MaximumVolumeFlowCubicMetresPerHour is double capacity && (!double.IsFinite(capacity) || capacity+1e-8<flow)))
            return Hold("EAW-H5057-RES-006","Residential Eq. (38) flow or daily hours are invalid, or declared fan capacity is insufficient.");
        var supply=ResidentialSfp(d,project,false); var extract=ResidentialSfp(d,project,true);
        if (supply is null || extract is null || !double.IsFinite(supply.Value) || !double.IsFinite(extract.Value) || supply<0 || extract<0)
            return Hold("EAW-H5057-RES-007","Residential fan SFP must be explicitly declared or resolved from an applicable Table 2 equipment class.");
        var heat=new double[12]; var receipts=new List<H5057MonthlyFanReceipt>();
        for (var m=0;m<12;m++)
        {
            var days=period.Months[m].UsageDaysHeating!.Value;
            var runtime=hours*days;
            var hs=H5057EquationKernel.Eq36To37FanPowerKilowatts(flow,supply.Value)*runtime;
            var he=H5057EquationKernel.Eq36To37FanPowerKilowatts(flow,extract.Value)*runtime;
            heat[m]=hs+he;
            receipts.Add(new(flow,flow*runtime,0,hs,he,0,0,runtime>0?1:0,true));
        }
        diagnostics.Add(new("EAW-H5057-RES-008",DiagnosticSeverity.Warning,
            "Residential heating fan Eq. (44)-(46) calculated; cooling-period fan/Annex A and full H 5050 admission remain open.",pre.ZoneId.Value));
        return pre with {FanFinalEnergyHeating=new MonthlyValues<EnergyKWh>(heat),ResidentialHeatingFanSourceClosed=true,
            SourceInputsClosed=false,MonthlyFanReceipts=receipts,EffectiveAirVolumeCubicMetres=volume,
            HeatingOperatingVolumeFlowCubicMetresPerHour=Enumerable.Repeat(flow,12).ToArray(),DailyRltRuntimeHours=Enumerable.Repeat(hours,12).ToArray(),
            MonthlyUsageDays=profile.MonthlyUsageDays.ToArray(),CoverageNote="Residential heating-only fan transfer; no modification to building thermal ACH; remaining fan/cooling ownership open."};
    }

    private static double? ResidentialSfp(H5057RltDefinition d, EawProject project,bool extract)
        {
            var explicitValue=extract?d.ExtractSpecificFanPowerWattsPerCubicMetrePerSecond:d.SupplySpecificFanPowerWattsPerCubicMetrePerSecond;
            var pressure=extract?d.ExtractPressureRisePascal:d.SupplyPressureRisePascal;
            var efficiency=extract?d.ExtractFanEfficiency:d.SupplyFanEfficiency;
            if (explicitValue.HasValue) return explicitValue;
            if (pressure.HasValue || efficiency.HasValue)
                return pressure is >=0 && double.IsFinite(pressure.Value) && efficiency is >0 and <=1 && double.IsFinite(efficiency.Value)
                    ? H5057EquationKernel.Eq42To43SpecificFanPower(pressure.Value,efficiency.Value):null;
            if (!d.UseNormativeDefaultSfp || d.SfpUsageClass is not (H5057SfpUsageClass.SingleFamilyOrDecentralizedMultiFamily or H5057SfpUsageClass.CentralMultiFamily) ||
                (project.RegulatoryContext.BuildingCategory==BuildingCategory.SingleFamilyHouse && d.SfpUsageClass==H5057SfpUsageClass.CentralMultiFamily)) return null;
            return H5057NormativeDefaults.DefaultSpecificFanPower(d.SfpUsageClass,false,extract);
        }

    public H5057RltResult CompletePostBalance(
        EawProject project,
        IReadOnlyList<H5057RltDefinition>? definitions,
        H5057RltResult preBalance,
        MonthlyDemandResult monthlyDemand,
        ClimateResult climate,
        IUsageProfileService profiles,
        IReadOnlyList<H5057OperatingPeriodSchedule>? operatingPeriods = null)
        => CompletePostBalance(project,definitions,preBalance,monthlyDemand,climate,profiles,operatingPeriods,false);

    public H5057RltResult CompletePostBalance(
        EawProject project,
        IReadOnlyList<H5057RltDefinition>? definitions,
        H5057RltResult preBalance,
        MonthlyDemandResult monthlyDemand,
        ClimateResult climate,
        IUsageProfileService profiles,
        IReadOnlyList<H5057OperatingPeriodSchedule>? operatingPeriods,
        bool apEquivalentKvsComparison)
        => CompletePostBalanceCore(project,definitions,preBalance,monthlyDemand,climate,profiles,operatingPeriods,apEquivalentKvsComparison,false);

    /// <summary>A fresh, independently reconciled H5057 air-side component receipt.
    /// No generator, peak-capacity, final-energy or statutory admission is asserted.
    /// The original shared definitions and historic diagnostic candidates remain open.
    /// </summary>
    public sealed class SynchronizedSteamSource
    {
        private readonly EawProject project;
        private readonly MonthlyDemandResult demand;
        private readonly ClimateResult climate;
        private readonly H5056HeatingPeriodResult periods;
        private readonly IReadOnlyList<H5057RltDefinition> original;
        internal SynchronizedSteamSource(EawProject project,MonthlyDemandResult demand,ClimateResult climate,
            H5056HeatingPeriodResult periods,IReadOnlyList<H5057RltDefinition> original,
            H5057RltResult result,IReadOnlyList<H5057RltDefinition> definitions)
        {
            this.project=project;this.demand=demand;this.climate=climate;this.periods=periods;
            this.original=Array.AsReadOnly(original.ToArray());Result=result;Definitions=definitions;
        }
        public ClimateBasis Climate=>climate.Basis;
        public H5057RltResult Result {get;}
        public IReadOnlyList<H5057RltDefinition> Definitions {get;}
        public bool StatutoryAdmission=>false;
        // Only the actual invocation's calculated state is eligible. A different
        // month vector, project or climate object cannot borrow a closed receipt.
        public bool Matches(EawProject project,MonthlyDemandResult? demand,ClimateResult? climate,
            H5056HeatingPeriodResult? periods,IReadOnlyList<H5057RltDefinition> definitions)
            =>ReferenceEquals(this.project,project)&&ReferenceEquals(this.demand,demand)&&
              ReferenceEquals(this.climate,climate)&&ReferenceEquals(this.periods,periods)&&
              original.SequenceEqual(definitions);
    }

    private static void SteamNeed(bool condition,string detail)
    {
        if(!condition)throw new InvalidOperationException("EAW-H5057-COMMON-STEAM-SOURCE-HOLD: "+detail);
    }

    /// <summary>Use the same pre/postbalance calculator for explicit synchronized steam CAV.
    /// Recompute the prebalance and independently verify the complete native heating-day
    /// handoff before evaluating owner quantities. Never consume a saved diagnostic candidate.
    /// Caller still owns exact graph, state/model identity and installed capacity admission.</summary>
    public SynchronizedSteamSource CompleteSynchronizedSteamPostBalance(
        EawProject project,IReadOnlyList<H5057RltDefinition> definitions,H5057RltResult preBalance,
        MonthlyDemandResult monthlyDemand,ClimateResult climate,IUsageProfileService profiles,
        H5056HeatingPeriodResult nativePeriods)
    {
        var result=CalculateSynchronizedSteam(project,definitions,preBalance,monthlyDemand,climate,profiles,nativePeriods,false);
        SteamNeed(result.IsCalculated&&result.SourceSurfaceClosed&&result.Zones.All(z=>z.SourceInputsClosed),
            "incomplete common air-side result");
        return new SynchronizedSteamSource(project,monthlyDemand,climate,nativePeriods,definitions,result,
            Array.AsReadOnly(definitions.Select(d=>d with{SourceInputsClosed=true}).ToArray()));
    }

    /// <summary>Nonposting allowable-envelope comparison. In-domain negative literal
    /// Eq82–84 characteristics retain their raw receipt and the existing zero-energy
    /// candidate. This is not a source-closed normative interpretation.</summary>
    public H5057RltResult CalculateSynchronizedSteamAllowableComparison(
        EawProject project,IReadOnlyList<H5057RltDefinition> definitions,H5057RltResult preBalance,
        MonthlyDemandResult monthlyDemand,ClimateResult climate,IUsageProfileService profiles,
        H5056HeatingPeriodResult nativePeriods)
        =>CalculateSynchronizedSteam(project,definitions,preBalance,monthlyDemand,climate,profiles,nativePeriods,true);

    private H5057RltResult CalculateSynchronizedSteam(
        EawProject project,IReadOnlyList<H5057RltDefinition> definitions,H5057RltResult preBalance,
        MonthlyDemandResult monthlyDemand,ClimateResult climate,IUsageProfileService profiles,
        H5056HeatingPeriodResult nativePeriods,bool allowableComparison)
    {
        SteamNeed(project.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding&&
            definitions.Count>=2&&definitions.All(d=>H5057SignedCoolingClimate.Supports(d)&&!d.SourceInputsClosed&&
                d.SharedFanOwner!.OwnerKey.StartsWith("RLT:AHU:",StringComparison.Ordinal))&&
            definitions.Select(d=>d.VentilationId).Distinct().Count()==definitions.Count&&
            project.UseZones.Count==definitions.Count&&project.VentilationDefinitions.Count==definitions.Count&&
            project.VentilationDefinitions.All(v=>v.Mode==VentilationMode.Mechanical&&v.ZoneIds.Count==1&&
                !v.NightVentilationAvailable&&!v.SummerBypassAvailable&&v.MechanicalVentilatedVolumeFraction==1)&&
            project.VentilationDefinitions.SelectMany(v=>v.ZoneIds).ToHashSet().SetEquals(project.UseZones.Select(z=>z.Id))&&
            project.VentilationDefinitions.Select(v=>v.Id).ToHashSet().SetEquals(definitions.Select(d=>d.VentilationId)),
            "exclusive grouped steam CAV project and exact zone/definition roster required");
        var fresh=CalculatePreBalance(project,definitions,profiles);
        SteamNeed(preBalance.IsCalculated&&fresh.IsCalculated&&preBalance.SharedFanCandidates is null&&
            preBalance.SharedTreatmentCandidates is null&&preBalance.Zones.Count==fresh.Zones.Count&&
            preBalance.AirChangeTransfers.Count==fresh.AirChangeTransfers.Count&&preBalance.OperatingPeriods.Count==0&&
            fresh.Zones.All(z=>preBalance.Zones.Count(p=>p.ZoneId==z.ZoneId&&p.VentilationId==z.VentilationId&&
                p.SystemKind==z.SystemKind&&p.Conditioning==z.Conditioning&&
                p.HeatingAirChangeRates.ToArray().SequenceEqual(z.HeatingAirChangeRates.ToArray())&&
                p.CoolingAirChangeRates.ToArray().SequenceEqual(z.CoolingAirChangeRates.ToArray())&&
                p.CoverageNote==z.CoverageNote)==1)&&
            fresh.AirChangeTransfers.All(t=>preBalance.AirChangeTransfers.Count(p=>p.VentilationId==t.VentilationId&&
                p.HeatingAirChangeRates.ToArray().SequenceEqual(t.HeatingAirChangeRates.ToArray())&&
                p.CoolingAirChangeRates.ToArray().SequenceEqual(t.CoolingAirChangeRates.ToArray()))==1),
            "original prebalance does not reconcile with declared ventilation sources");
        var independent=H5057SignedCoolingClimate.VerifyPeriods(project,monthlyDemand,climate);
        SteamNeed(independent is not null&&nativePeriods.ExecutableHeatingPeriodClosed&&
            nativePeriods.Zones.Count==project.UseZones.Count&&
            nativePeriods.Zones.Select(z=>z.ZoneId).ToHashSet().SetEquals(project.UseZones.Select(z=>z.Id)),
            "complete native climate-specific H5056 periods required");
        var schedules=project.UseZones.Select(zone=>{
            var n=nativePeriods.Zones.Single(z=>z.ZoneId==zone.Id);
            var expected=independent!.Zones.Single(z=>z.ZoneId==zone.Id);
            SteamNeed(n.ClimateBasis==climate.Basis&&n.ExecutableHeatingPeriodClosed&&n.HeatingDaysSourceClosed&&
                n.MonthlyHeatingDays is not null&&expected.MonthlyHeatingDays is not null&&
                n.MonthlyHeatingDays.SequenceEqual(expected.MonthlyHeatingDays)&&
                n.Months.Count==12&&n.Months.Select(m=>m.MonthlyMeanOutdoorTemperatureCelsius)
                    .SequenceEqual(climate.MonthlyOutdoorTemperatureCelsius.ToArray()),
                "native period differs from independently evaluated climate/demand: "+zone.Id.Value);
            var p=zone.ResolveUsageProfile(profiles);
            return new H5057OperatingPeriodSchedule(zone.Id,CalendarDays.ToArray(),p.MonthlyUsageDays.ToArray(),
                n.MonthlyHeatingDays!,true,n.SourceNote).Validate();
        }).ToArray();
        // Keep the shared projection open during calculation. Only after independent
        // owner evaluation and every other source check can branch energy be released.
        return CompletePostBalanceCore(project,definitions,fresh,monthlyDemand,climate,profiles,schedules,false,true,allowableComparison);
    }

    private H5057RltResult CompletePostBalanceCore(
        EawProject project,IReadOnlyList<H5057RltDefinition>? definitions,H5057RltResult preBalance,
        MonthlyDemandResult monthlyDemand,ClimateResult climate,IUsageProfileService profiles,
        IReadOnlyList<H5057OperatingPeriodSchedule>? operatingPeriods,bool apEquivalentKvsComparison,
        bool verifySynchronizedSteam,bool allowableComparison=false)
    {
        ArgumentNullException.ThrowIfNull(project); ArgumentNullException.ThrowIfNull(preBalance);
        ArgumentNullException.ThrowIfNull(monthlyDemand); ArgumentNullException.ThrowIfNull(climate); ArgumentNullException.ThrowIfNull(profiles);
        var diagnostics = preBalance.Diagnostics.ToList();
        var defs = (definitions ?? Array.Empty<H5057RltDefinition>()).ToDictionary(x => x.VentilationId);
        var periodMap = (operatingPeriods ?? Array.Empty<H5057OperatingPeriodSchedule>())
            .Select(x => x.Validate())
            .ToDictionary(x => x.ZoneId);
        var periodResults = new List<H5057ZoneOperatingPeriodResult>();
        var zones = new List<H5057ZoneResult>();
        // Restricted to actual common-steam catalog conversion, never comparison routes.
        var signedPeriods=!apEquivalentKvsComparison&&defs.Values.Any(H5057SignedCoolingClimate.Supports)
            ? H5057SignedCoolingClimate.VerifyPeriods(project,monthlyDemand,climate):null;

        foreach (var pre in preBalance.Zones)
        {
            var projectZone = project.UseZones.FirstOrDefault(x => x.Id == pre.ZoneId);
            var building = monthlyDemand.Zones.FirstOrDefault(x => x.ZoneId == pre.ZoneId);
            var ventilation = project.VentilationDefinitions.FirstOrDefault(x => x.Id == pre.VentilationId);
            if (projectZone is null || building is null || ventilation is null) continue;
            defs.TryGetValue(pre.VentilationId, out var d);
            var profile = projectZone.ResolveUsageProfile(profiles);
            var schedule = periodMap.TryGetValue(pre.ZoneId, out var suppliedPeriod)
                ? suppliedPeriod
                : H5057OperatingPeriodSchedule.Unresolved(
                    pre.ZoneId, CalendarDays, profile.MonthlyUsageDays.ToArray(),
                    "H 5057-1 section 5.2 requires monthly dHeiz from the H 5056 heating-period calculation. The current orchestration graph does not yet materialize that typed H 5056 quantity; demand>0 proxies are prohibited.");
            var periodResult = BuildOperatingPeriodResult(schedule);
            periodResults.Add(periodResult);
            if (!periodResult.SourceInputsClosed)
            {
                diagnostics.Add(new Diagnostic(
                    "EAW-H5057-PERIOD-001", DiagnosticSeverity.Error,
                    $"H 5057 operating-period allocation for zone '{pre.ZoneId.Value}' is unresolved because source-closed monthly dHeiz is unavailable. Fan H/C allocation and process H/C/humidification remain fail-closed."));
            }
            if (pre.ResidentialHeatingFanSourceClosed.HasValue)
            {
                zones.Add(CompleteResidentialHeatingFan(pre,d,project,projectZone,ventilation,profile,periodResult,diagnostics));
                continue;
            }
            var ventilationReferenceVolume = B8110ReferenceGeometryConventions.ResolveZoneVentilationReferenceVolumeCubicMetres(project, projectZone);
            var fullFlow = d?.MaximumVolumeFlowCubicMetresPerHour ?? ventilation.MechanicalAirFlowCubicMetresPerHour
                ?? ventilationReferenceVolume * (profile.RltAirChangePerHour ?? profile.HygienicAirChangePerHour);
            var fanH = new double[12]; var fanC = new double[12];
            var qhLe = new double[12]; var qcLe = new double[12];
            var qh = new double[12]; var qc = new double[12]; var qst = new double[12]; var corr = new double[12];
            var hOperatingFlow = new double[12]; var dailyRltVector = new double[12]; var usageDaysVector = new double[12];
            var qCorrRouteClosed = true;
            var fanReceipts = new List<H5057MonthlyFanReceipt>();
            var siteCandidates = new List<H5057SiteCharacteristicReceipt>();
            // Existing explicit catalog-conversion route now resolves KVS supply temperatures from demand.
            // RK is a climate state as well, not the Klagenfurt/Wien worst-case catalog.
            bool useLoadResolvedKvs=d is {SystemKind:H5057SystemKind.ConstantVolumeProcess,UseCatalogSiteClimateConversion:true,UseLoadResolvedKvsCharacteristics:true};
            // A central indirect heating coil needs its load-dependent Eq.31
            // outlet even when the cooling controller uses its declared setpoint.
            // Neither Eq.32 nor a cooling gradient is inferred from heating.
            bool resolveHeating=!useLoadResolvedKvs&&!apEquivalentKvsComparison&&
                !ventilation.NightVentilationAvailable&&d is
                {SystemKind:H5057SystemKind.ConstantVolumeProcess,UseCatalogSiteClimateConversion:true,
                 Conditioning:H5057ConditioningKind.HeatingHumidificationCooling,
                 MonthlyProcessCharacteristics:null,SharedFanOwner:null,SourceInputsClosed:true,
                 AirHeating:{Topology:H5057AirHeatingTopology.CentralOutdoorAirIndirect,SourceInputsClosed:true}};
            bool useSiteConversion=(climate.Basis==ClimateBasis.Site || useLoadResolvedKvs) && d?.UseCatalogSiteClimateConversion==true;
            bool signedScope=!apEquivalentKvsComparison&&H5057SignedCoolingClimate.Supports(d)&&!ventilation.NightVentilationAvailable;
            var signedPeriod=signedScope?signedPeriods?.Zones.SingleOrDefault(x=>x.ZoneId==pre.ZoneId):null;
            var kvsTemperatures = new H5057ProcessBoundaryDiagnostic.KvsTemperatureReceipt?[12];
            bool kvsTemperatureClosed=true;
            var coolingCharacteristics=new H5057CoolingCharacteristicReceipt?[12];
            if(useSiteConversion && (d!.SystemKind==H5057SystemKind.AirRenewal || d.MonthlyProcessCharacteristics is not null))
                throw new InvalidOperationException("REF9V: catalog site conversion requires process characteristics from the worst-case catalog, not site-specific rows or LE.");

            var fanRouteClosed = true;
            var phiH = Math.Clamp(d?.HeatRecoveryFraction ?? ventilation.HeatRecoveryTemperatureEfficiency ?? 0.0, 0.0, 1.0);
            var phiC = ventilation.SummerBypassAvailable ? 0.0 : phiH;
            var ewtH = Math.Clamp(d?.GroundHeatExchangerHeatingEfficiency ?? 0.0,0,1);
            var ewtC = Math.Clamp(d?.GroundHeatExchangerCoolingEfficiency ?? 0.0,0,1);
            var processRows = ResolveProcessCharacteristics(d);
            // Resolve the annual night calendar independently of whether heating is active.
            var nightSchedule = d?.MonthlyNightVentilationDays;
            var nightScheduleValid = nightSchedule is { Count: 12 } && !nightSchedule.Where((days, month) =>
                !double.IsFinite(days) || days < 0 || days > CalendarDays[month]).Any();
            if (nightSchedule is not null && !nightScheduleValid)
            {
                diagnostics.Add(new Diagnostic("EAW-H5057-EQ104-003", DiagnosticSeverity.Error,
                    $"Zone '{pre.ZoneId.Value}' has an invalid annual night-ventilation day schedule."));
                qCorrRouteClosed = false;
            }
            var nightAchResolved = d?.NightVentilationAirChangePerHourOverride ?? profile.NightAirChangePerHour;
            var nightHoursResolved = d?.DailyNightVentilationHoursOverride ?? profile.DailyNightVentilationHours;
            var nightClosed = !ventilation.NightVentilationAvailable || (nightScheduleValid &&
                nightAchResolved is >= 0 && double.IsFinite(nightAchResolved.Value) &&
                nightHoursResolved is >= 0 and <= 24 && double.IsFinite(nightHoursResolved.Value));
            if (!nightClosed) qCorrRouteClosed = false;
            bool declaredNightTransfer=d?.UseDeclaredNightBuildingTransfer==true;
            bool declaredNightCalendarSourceClosed=!declaredNightTransfer;
            if(declaredNightTransfer)
            {
                ValidateDeclaredNightBuildingTransfer(profile,d!,ventilation);
                var expected=MonthlyAirChanges(profile,d!,ventilation);
                if(!pre.HeatingAirChangeRates.ToArray().SequenceEqual(expected.Heating.ToArray()) ||
                    !pre.CoolingAirChangeRates.ToArray().SequenceEqual(expected.Cooling.ToArray()))
                    throw new InvalidOperationException("REF9V: stale or competing night prebalance; rebuild B 8110 from the same declared calendar.");
                if(!periodResult.SourceInputsClosed || schedule.HeatingDays is null)
                    throw new InvalidOperationException("REF9V: night transfer requires resolved heating calendar.");
                var available=CalendarDays.Zip(schedule.HeatingDays,(days,h)=>days-h).ToArray();
                _=H5057NightCalendarBoundary.ResolveDeclaredOperation(nightSchedule!,available,CalendarDays,
                    nightHoursResolved,nightAchResolved);
                var calendar=H5057NightCalendarBoundary.Resolve(building.CoolingDemand.ToArray(),available,CalendarDays);
                declaredNightCalendarSourceClosed=!d!.IsComparativeNightCalendar && calendar.State=="CALENDAR_ADMISSIBLE_REQUIRES_COUPLED_PREBALANCE" &&
                    calendar.CandidateDays!.Zip(nightSchedule!, (a,b)=>Math.Abs(a-b)).All(x=>x<=1e-8);
                if(!declaredNightCalendarSourceClosed) diagnostics.Add(new Diagnostic("REF9V_NIGHT_CALENDAR_OPEN",DiagnosticSeverity.Warning,
                    "Declared airflow is physically bounded but Eq. (5) is not independently reconciled: "+calendar.State,pre.ZoneId.Value));
            }


            for (var m=0;m<12;m++)
            {
                var usageDays=profile.MonthlyUsageDays[m];
                var isAirRenewal=d?.SystemKind==H5057SystemKind.AirRenewal;
                var authority = VentilationOperatingAuthority.Resolve(d, profile);
                var dailyRlt = isAirRenewal ? authority.ResidentialHeatingFanDailyHours : authority.ProcessDailyHours;
                // Eq. (10) monthly LE ACH is an averaged building-balance quantity based on usage time.
                // Fan/process allocation follows H 5057-1 section 5.2 equations (1)-(4): dH,RLT=dHeiz,
                // dC,RLT=d-dHeiz, dNutz,h=dNutz*dHeiz/d and dNutz,c=dNutz*(d-dHeiz)/d.
                // dHeiz is an upstream H 5056 quantity. It is never reconstructed from monthly Qh/Qc signs
                // and never inferred from H 5057-2 validation output. If dHeiz is unresolved, every
                // period-dependent post-balance quantity remains zero and the result carries EAW-H5057-PERIOD-001.
                var periodMonth = periodResult.Months[m];
                var heatingUsageDays=periodMonth.UsageDaysHeating ?? 0.0;
                var coolingUsageDays=periodMonth.UsageDaysCooling ?? 0.0;
                var hHours=dailyRlt*heatingUsageDays;
                var cHours=dailyRlt*coolingUsageDays;
                var hFlow=isAirRenewal
                    ? ventilationReferenceVolume*profile.HygienicAirChangePerHour
                    : hHours<=0?0:ventilationReferenceVolume*pre.HeatingAirChangeRates[m]*24.0*CalendarDays[m]/(dailyRlt*usageDays);
                // Section 5.1.1.3: heating (+ optional humidification) only uses hygienic
                // airflow outside the heating period. Night ventilation is a separate boundary.
                var cFlow=isAirRenewal || d?.Conditioning == H5057ConditioningKind.Heating
                    ? ventilationReferenceVolume*profile.HygienicAirChangePerHour
                    : cHours<=0?0:ventilationReferenceVolume*(ventilation.NightVentilationAvailable ? pre.HeatingAirChangeRates[m] : pre.CoolingAirChangeRates[m])*24.0*CalendarDays[m]/(dailyRlt*usageDays);
                hFlow=Math.Min(fullFlow,Math.Max(0,hFlow)); cFlow=Math.Min(fullFlow,Math.Max(0,cFlow));
                hOperatingFlow[m] = hFlow;
                dailyRltVector[m] = dailyRlt;
                usageDaysVector[m] = usageDays;
                var nightHours = ventilation.NightVentilationAvailable && nightClosed
                    ? nightSchedule![m]*nightHoursResolved!.Value : 0.0;
                var nightFlowForFan = ventilation.NightVentilationAvailable && nightClosed
                    ? ventilationReferenceVolume*nightAchResolved!.Value : 0.0;
                // A declared maximum is a capacity, not permission to silently truncate night flow.
                if (nightHours > 0 && nightFlowForFan > fullFlow && d?.MaximumVolumeFlowCubicMetresPerHour is not null)
                {
                    fanRouteClosed = false;
                    diagnostics.Add(new Diagnostic("EAW-H5057-FAN-CAPACITY-001",DiagnosticSeverity.Error,
                        $"Zone '{pre.ZoneId.Value}': night airflow exceeds the declared fan design capacity."));
                }
                var designFlow = d?.MaximumVolumeFlowCubicMetresPerHour is null ? Math.Max(fullFlow,nightFlowForFan) : fullFlow;
                // H 5057-1:2025-10 pp. 20, 26, 28-29. Use the actual zone load and
                // climate for Eqs. 23/24. This does not certify the B 8110 prebalance.
                H5057VvsMonthInput? loadInput = null;
                if (d is { SystemKind: H5057SystemKind.VariableVolumeProcess, SharedFanOwner: null,
                           Conditioning: H5057ConditioningKind.HeatingHumidificationCooling,
                           MaximumVolumeFlowCubicMetresPerHour: > 0 } &&
                    ventilation.ZoneIds.Count == 1 && periodResult.SourceInputsClosed && nightClosed &&
                    profile.CoolingSetpointCelsius is double roomCooling && usageDays > 0 && dailyRlt > 0 &&
                    ResolveFanSfp(d,false) is double supply && ResolveFanSfp(d,true) is double extract)
                {
                    var leSchedule = H5057NormativeDefaults.ResolveNearestDailySchedule(authority.HygienicDailyHours);
                    var scale = profile.HygienicAirChangePerHour*ventilationReferenceVolume*usageDays/CalendarDays[m]/1000;
                    var le = H5057EquationKernel.SiteCharacteristicCandidate(m,profile.HeatingSetpointCelsius,
                        climate.MonthlyOutdoorTemperatureCelsius[m],CalendarDays[m],
                        H5057NormativeDefaults.AirRenewalHeatingWhPerCubicMetrePerHour(m,leSchedule)*(1-phiH)*(1-ewtH)*scale,
                        H5057NormativeDefaults.AirRenewalCoolingWhPerCubicMetrePerHour(m,leSchedule)*(1-phiC)*(1-ewtC)*scale,0);
                    if (le.SiteHeatingEnergy is double heatLe && le.SiteCoolingEnergy is double coolLe)
                    {
                        loadInput = new(CalendarDays[m],usageDays,heatingUsageDays,coolingUsageDays,dailyRlt,
                            authority.HygienicDailyHours,ventilationReferenceVolume,building.HeatingDemand[m],
                            building.CoolingDemand[m],heatLe,coolLe,profile.HeatingSetpointCelsius,roomCooling,
                            d.HeatingSupplyTemperatureLimitCelsius,d.CoolingSupplyTemperatureLimitCelsius,
                            profile.HygienicAirChangePerHour,designFlow,nightHours,nightFlowForFan,supply,extract,
                            d.ConstantPressureFractionSupply ?? H5057NormativeDefaults.DefaultVvsConstantPressureFraction,
                            d.ConstantPressureFractionExtract ?? H5057NormativeDefaults.DefaultVvsConstantPressureFraction);
                        qhLe[m] = heatLe;
                        qcLe[m] = coolLe;
                    }
                }
                var vvs = loadInput is null ? null : H5057VvsMonthlyDiagnostic.EvaluateProcessVolume(loadInput);
                var (fh,fc,receipt,fanClosed) = vvs is null
                    ? MonthlyFanEnergy(d,designFlow,hFlow,cFlow,hHours,cHours,
                        ventilationReferenceVolume*profile.HygienicAirChangePerHour*profile.DailyUsageHours*usageDays,
                        Math.Min(designFlow,nightFlowForFan),nightHours,CalendarDays[m],nightClosed,periodResult.SourceInputsClosed)
                    : (vvs.HeatingFanEnergy,vvs.CoolingFanEnergy,
                        new H5057MonthlyFanReceipt(designFlow,vvs.IntegratedVolume,vvs.CubicMoment,vvs.SupplyEnergy,
                            vvs.ExtractEnergy,nightHours,vvs.NightVolume,heatingUsageDays/usageDays,nightClosed)
                        {SupplyHeatingEnergy=vvs.HeatingSupplyFanEnergy,SupplyCoolingEnergy=vvs.CoolingSupplyFanEnergy},
                        !vvs.CapacityLimited);
                if (vvs is not null)
                {
                    hOperatingFlow[m] = hFlow = hHours > 0 ? vvs.OperatingHeatingFlow : 0;
                    cFlow = cHours > 0 ? vvs.OperatingCoolingFlow : 0;
                }
                fanH[m]=fh; fanC[m]=fc; fanReceipts.Add(receipt); fanRouteClosed &= fanClosed;

                if (d is not null && d.SystemKind==H5057SystemKind.AirRenewal)
                {
                    var sched=H5057NormativeDefaults.ResolveNearestDailySchedule(profile.DailyUsageHours);
                    var qhSpec=H5057NormativeDefaults.AirRenewalHeatingWhPerCubicMetrePerHour(m,sched)*(1.0-phiH)*(1.0-ewtH);
                    var qcSpec=H5057NormativeDefaults.AirRenewalCoolingWhPerCubicMetrePerHour(m,sched)*(1.0-phiC)*(1.0-ewtC);
                    qhLe[m]=qhSpec*profile.HygienicAirChangePerHour*ventilationReferenceVolume*(usageDays/CalendarDays[m])/1000.0;
                    qcLe[m]=qcSpec*profile.HygienicAirChangePerHour*ventilationReferenceVolume*(usageDays/CalendarDays[m])/1000.0;
                }
                else if (vvs is not null && d is not null && processRows is {Count:12})
                {
                    var treatment = H5057VvsMonthlyDiagnostic.EvaluateConditioning(loadInput!,vvs,processRows[m],
                        d.HumidityRequirement,d.HumidifierKind == H5057HumidifierKind.Steam);
                    qh[m] = treatment.HeatingEnergy;
                    qc[m] = treatment.CoolingEnergy;
                    qst[m] = treatment.SteamEnergy;
                    coolingCharacteristics[m] = treatment.CoolingCharacteristic;
                }
                else if (d is not null && processRows is { Count: 12 } rows)
                {
                    var row=rows[m];
                    var th=d.HeatingSupplyTemperatureLimitCelsius; var tc=d.CoolingSupplyTemperatureLimitCelsius;
                    if(useLoadResolvedKvs || (resolveHeating && heatingUsageDays>0))
                    {
                        // §8.2 Eq.70–75: hygienic-air conditioning, before Eq.31/32.
                        var sched=H5057NormativeDefaults.ResolveNearestDailySchedule(profile.DailyUsageHours);
                        var leFactor=profile.HygienicAirChangePerHour*ventilationReferenceVolume*usageDays/CalendarDays[m]/1000.0;
                        var leH=H5057NormativeDefaults.AirRenewalHeatingWhPerCubicMetrePerHour(m,sched)*(1-phiH)*(1-ewtH)*leFactor;
                        var leC=H5057NormativeDefaults.AirRenewalCoolingWhPerCubicMetrePerHour(m,sched)*(1-phiC)*(1-ewtC)*leFactor;
                        var outdoor=climate.MonthlyOutdoorTemperatureCelsius[m];
                        // Table3 contains a potential LE heat characteristic even during summer.
                        // Only the independently verified inactive H5056 period makes its relevant
                        // heating transfer zero; a required positive heat is never discarded.
                        bool coolingOnly=signedScope&&outdoor>profile.HeatingSetpointCelsius&&
                            H5057SignedCoolingClimate.IsInactive(m,CalendarDays[m],outdoor,periodResult,signedPeriod,building,climate.Basis);
                        var le=coolingOnly
                            ? H5057SignedCoolingClimate.Evaluate(m,profile.HeatingSetpointCelsius,outdoor,CalendarDays[m],
                                usageDays>0?leH*heatingUsageDays/usageDays:0,leC,0,0,periodResult,signedPeriod,building,climate.Basis)
                            : H5057EquationKernel.SiteCharacteristicCandidate(m,profile.HeatingSetpointCelsius,outdoor,CalendarDays[m],leH,leC,0);
                        // The synchronized steam common-owner path uses actual normative transported
                        // volume, not the physical maximum fan rating, for Eq.31/32 and Eq.29/30.
                        var commonSteam=d.SharedFanOwner is not null&&d.SystemKind==H5057SystemKind.ConstantVolumeProcess&&
                            d.Humidifier is {Kind:H5057HumidifierKind.Steam,Requirement:H5057HumidityRequirement.WithTolerance,
                                SteamTechnology:H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance,SourceInputsClosed:true};
                        var ordinary=commonSteam?(receipt.IntegratedVolume-receipt.NightVolume)/(24*CalendarDays[m]):
                            fullFlow*dailyRlt*usageDays/(24*CalendarDays[m]);
                        var total=ordinary+receipt.NightVolume/(24*CalendarDays[m]);
                        bool needsC=useLoadResolvedKvs&&d.Conditioning==H5057ConditioningKind.HeatingHumidificationCooling && coolingUsageDays>0;
                        if(ordinary>0 && le.SiteHeatingEnergy.HasValue && (!needsC || le.SiteCoolingEnergy.HasValue) && profile.CoolingSetpointCelsius.HasValue)
                        {
                            var tr=H5057ProcessBoundaryDiagnostic.KvsTemperature(building.HeatingDemand[m],building.CoolingDemand[m],le.SiteHeatingEnergy.Value,le.SiteCoolingEnergy??0,ordinary,total,CalendarDays[m],profile.HeatingSetpointCelsius,profile.CoolingSetpointCelsius.Value,th,tc,receipt.SupplyHeatingEnergy,receipt.SupplyCoolingEnergy);
                            kvsTemperatures[m]=tr;
                            if((heatingUsageDays>0 && (tr.HeatingAhuOutlet<=10 || tr.HeatingAhuOutlet>50)) || (needsC && (tr.CoolingAhuOutlet<=10 || tr.CoolingAhuOutlet>28))) kvsTemperatureClosed=false;
                            else { th=tr.HeatingAhuOutlet; if(useLoadResolvedKvs) tc=tr.CoolingAhuOutlet; }
                        }
                        else if(heatingUsageDays>0 || needsC) kvsTemperatureClosed=false;
                    }
                    var h12=H5057EquationKernel.ProcessHeatingAtSupplyTemperature(row,th);
                    var c12=H5057EquationKernel.ProcessCoolingAtSupplyTemperature(row,tc);
                    var hk=H5057EquationKernel.ApplyOperatingTime(h12,dailyRlt,heatingUsageDays,CalendarDays[m],H5057OperatingTimeCorrectionKind.Heating);
                    var ck=H5057EquationKernel.ApplyOperatingTime(c12,dailyRlt,coolingUsageDays,CalendarDays[m],d.HumidityRequirement==H5057HumidityRequirement.WithoutTolerance?H5057OperatingTimeCorrectionKind.CoolingWithoutHumidityTolerance:H5057OperatingTimeCorrectionKind.CoolingWithHumidityTolerance);
                    var sk=H5057EquationKernel.ApplyOperatingTime(row.SteamHumidificationWhPerCubicMetrePerHour,dailyRlt,heatingUsageDays,CalendarDays[m],H5057OperatingTimeCorrectionKind.Humidification);
                    var ach=profile.RltAirChangePerHour ?? profile.HygienicAirChangePerHour;
                    qh[m]=H5057EquationKernel.DenormalizeCharacteristicKilowattHours(hk,ach,ventilationReferenceVolume);
                    qc[m]=d.Conditioning == H5057ConditioningKind.HeatingHumidificationCooling
                        ? H5057EquationKernel.DenormalizeCharacteristicKilowattHours(ck,ach,ventilationReferenceVolume) : 0.0;
                    qst[m]=d.HumidifierKind == H5057HumidifierKind.Steam
                        ? H5057EquationKernel.DenormalizeCharacteristicKilowattHours(sk,ach,ventilationReferenceVolume) : 0.0;
                    if(resolveHeating)
                    {
                        qh[m]=hk*hFlow/1000;
                        // Site execution transforms the whole annual series below.
                        // For reference weather only the heating coil changes basis.
                        if(!useSiteConversion && qh[m]>0)
                        {
                            var coil=H5057EquationKernel.SiteCharacteristicCandidate(m,profile.HeatingSetpointCelsius,
                                climate.MonthlyOutdoorTemperatureCelsius[m],CalendarDays[m],qh[m],0,0);
                            if(coil.SiteHeatingEnergy is double converted) qh[m]=converted;
                            else kvsTemperatureClosed=false;
                        }
                    }
                    if(useLoadResolvedKvs)
                    {
                        qh[m]=hk*hFlow/1000;
                        qst[m]=d.HumidifierKind==H5057HumidifierKind.Steam?sk*hFlow/1000:0;
                        if(d.Conditioning==H5057ConditioningKind.HeatingHumidificationCooling)
                        {
                            var cr=H5057EquationKernel.InspectCoolingCharacteristic(row,tc,dailyRlt,coolingUsageDays,CalendarDays[m],cFlow,d.HumidityRequirement);
                            if(apEquivalentKvsComparison && coolingUsageDays>0 && receipt.IntegratedVolume>0)
                            {
                                // REF11F comparison hypothesis: fixed cooling supply limit less supply fan heat,
                                // with opposite sensible gradient sign. The published Eq.82–84 is unchanged.
                                var outlet=d.CoolingSupplyTemperatureLimitCelsius-1000*receipt.SupplyCoolingEnergy/(.34*receipt.IntegratedVolume);
                                var alternative=H5057FinalReconciliationDiagnostic.CoolingCharacteristic(row,outlet);
                                var alternativeEnergy=H5057EquationKernel.ApplyOperatingTime(alternative.SensibleSignNonnegative,dailyRlt,coolingUsageDays,CalendarDays[m],
                                    d.HumidityRequirement==H5057HumidityRequirement.WithoutTolerance?H5057OperatingTimeCorrectionKind.CoolingWithoutHumidityTolerance:H5057OperatingTimeCorrectionKind.CoolingWithHumidityTolerance)*cFlow/1000;
                                cr=new H5057CoolingCharacteristicReceipt(outlet,alternative.SensibleSignRaw,cFlow,alternativeEnergy,true,false);
                            }
                            coolingCharacteristics[m]=cr;
                            qc[m]=cr.CandidateEnergy;
                        }
                    }

                }
                else
                {
                    // Compatibility calculation only. It is deliberately not source-closed because exact process
                    // characteristic rows (Tables 7..18) are required for a normative process-system result.
                    if (pre.Conditioning is H5057ConditioningKind.Heating or H5057ConditioningKind.HeatingHumidificationCooling)
                        qh[m]=H5057EquationKernel.SensibleConditioningKilowattHours(hFlow,hHours,Math.Max(0,profile.HeatingSetpointCelsius-climate.MonthlyOutdoorTemperatureCelsius[m]),phiH);
                    if (pre.Conditioning==H5057ConditioningKind.HeatingHumidificationCooling && profile.CoolingSetpointCelsius is { } cool)
                        qc[m]=H5057EquationKernel.SensibleConditioningKilowattHours(cFlow,cHours,Math.Max(0,climate.MonthlyOutdoorTemperatureCelsius[m]-cool),phiC);
                }
                bool characteristicCandidate=(climate.Basis != ClimateBasis.Reference || useLoadResolvedKvs) && processRows is { Count: 12 } && d?.MonthlyProcessCharacteristics is null;
                if (characteristicCandidate && !signedScope)
                    siteCandidates.Add(H5057EquationKernel.SiteCharacteristicCandidate(m,profile.HeatingSetpointCelsius,
                        climate.MonthlyOutdoorTemperatureCelsius[m],CalendarDays[m],qh[m],qc[m],qst[m]));
                if (d is null || d.SystemKind == H5057SystemKind.AirRenewal || hFlow <= 0.0 || heatingUsageDays <= 0.0)
                {
                    corr[m] = 0.0;
                }
                else
                {
                    var hygienicFlow = ventilationReferenceVolume * profile.HygienicAirChangePerHour;
                    var nightAch = d.NightVentilationAirChangePerHourOverride ?? profile.NightAirChangePerHour ?? 0.0;
                    var nightFlow = ventilation.NightVentilationAvailable ? ventilationReferenceVolume * Math.Max(0.0, nightAch) : 0.0;
                    double nightDays = 0.0;
                    if (ventilation.NightVentilationAvailable && nightFlow > 0.0)
                    {
                        if (!qCorrRouteClosed || d.MonthlyNightVentilationDays is null || d.MonthlyNightVentilationDays.Count != 12)
                        {
                            qCorrRouteClosed = false;
                            corr[m] = 0.0;
                            continue;
                        }
                        nightDays = d.MonthlyNightVentilationDays[m];
                    }
                    if(resolveHeating)
                    {
                        // H 5057-1 §6.1 Eqs.8,10,12,14,15 and §8.4 Eq.104.
                        // Both v_RLT,ges and v_RLT,LE are monthly means.
                        // dNutz counts use days. The heating calendar gates
                        // active months above, not the two mean flow rates.
                        var totalMean=receipt.IntegratedVolume/(24*CalendarDays[m]);
                        var hygienicMean=ventilationReferenceVolume*H5057EquationKernel.Eq10AirRenewalMonthlyAirChange(
                            profile.HygienicAirChangePerHour,profile.DailyUsageHours,usageDays,CalendarDays[m]);
                        if(receipt.NightVolume!=0||nightDays!=0)
                            throw new InvalidOperationException("Ordinary CAV flow has a competing night calendar.");
                        corr[m]=H5057EquationKernel.Eq104AirHeatingDemandCorrection(
                            totalMean,hygienicMean,0,0,CalendarDays[m],dailyRlt,usageDays,
                            profile.HeatingSetpointCelsius,climate.MonthlyOutdoorTemperatureCelsius[m],phiH);
                    }
                    else
                    {
                        corr[m] = H5057EquationKernel.Eq104AirHeatingDemandCorrection(
                            hFlow, hygienicFlow, nightFlow, nightDays, CalendarDays[m], dailyRlt, heatingUsageDays,
                            profile.HeatingSetpointCelsius, climate.MonthlyOutdoorTemperatureCelsius[m], phiH);
                    }
                }
                // Evaluate signed conversion only after the actual Eq.104 transfer is known.
                if(characteristicCandidate&&signedScope)
                    siteCandidates.Add(H5057SignedCoolingClimate.Evaluate(m,profile.HeatingSetpointCelsius,
                        climate.MonthlyOutdoorTemperatureCelsius[m],CalendarDays[m],qh[m],qc[m],qst[m],corr[m],
                        periodResult,signedPeriod,building,climate.Basis));
            }

            if (!qCorrRouteClosed)
                diagnostics.Add(new Diagnostic("EAW-H5057-EQ104-002", DiagnosticSeverity.Error,
                    $"H 5057 Eq.(104) for zone '{pre.ZoneId.Value}' requires exact monthly night-ventilation use days when night ventilation is active; no usage-day proxy is inserted."));
            var processRowsClosed=d is null || d.SystemKind==H5057SystemKind.AirRenewal || processRows is { Count:12 };
            // H5057-1 §5.1.1.6: pure LE without conditioning requires only QLF.
            // The Table 3 reference characteristic is retained as a diagnostic, not a
            // process energy posting. Site transformation of process rows is not applicable.
            bool fanOnlyLe=d is {SystemKind:H5057SystemKind.AirRenewal,Conditioning:H5057ConditioningKind.None,
                HumidifierKind:H5057HumidifierKind.None,AirHeating:null,FrostProtection:null};
            var climateRouteClosed=climate.Basis==ClimateBasis.Reference || fanOnlyLe;
            if(resolveHeating&&!kvsTemperatureClosed) climateRouteClosed=false;
            if(useSiteConversion)
            {
                // Commit the entire annual site transformation atomically. Steam is invariant per Eq.(101).
                // Heating-only systems need no cooling characteristic or unsupported cooling ratio.
                bool needsCooling=d!.Conditioning==H5057ConditioningKind.HeatingHumidificationCooling;
                climateRouteClosed=kvsTemperatureClosed && siteCandidates.Count==12 && siteCandidates.All(x=>x.SiteHeatingEnergy.HasValue && (!needsCooling || x.SiteCoolingEnergy.HasValue));
                if(apEquivalentKvsComparison && useLoadResolvedKvs)
                {
                    climateRouteClosed=false;
                    diagnostics.Add(new Diagnostic("REF11F_AP_KVS_CHARACTERISTIC_COMPARISON",DiagnosticSeverity.Warning,
                        "Unscaled worst-case characteristics, fixed cooling limit with fan temperature correction and opposite cooling gradient; Eq.99–103 and Eq.82–84 conflicts are not adjudicated. No statutory posting.",pre.ZoneId.Value));
                }
                else if(climateRouteClosed)
                {
                    for(int m=0;m<12;m++)
                    {
                        qh[m]=siteCandidates[m].SiteHeatingEnergy!.Value;
                        qc[m]=needsCooling?siteCandidates[m].SiteCoolingEnergy!.Value:0;
                        qst[m]=siteCandidates[m].SiteSteamEnergy;
                    }
                }
                else diagnostics.Add(new Diagnostic("REF9V_RLT_SITE_CONVERSION_OPEN",DiagnosticSeverity.Warning,
                    "H 5057 §8.3.4 site characteristic transformation has undefined degree-hour support; no partial annual correction is posted.",pre.ZoneId.Value));
            }

            // Current prebalance still uses profile ACH, not the load-dependent Eq. (23)/(24) VVS solution.
            var vvsFlowSourceClosed=d?.SystemKind!=H5057SystemKind.VariableVolumeProcess;
            // The existing building-side max(ordinary,night) transfer is not yet a source-exact
            // replacement for the distinct H5057 mechanical total and B8110 night ventilation balance.
            var nightBuildingTransferClosed = !ventilation.NightVentilationAvailable || declaredNightTransfer;
            var sourceClosed=!apEquivalentKvsComparison && nightBuildingTransferClosed && declaredNightCalendarSourceClosed && vvsFlowSourceClosed && pre.SourceInputsClosed && d is not null && d.SourceInputsClosed && processRowsClosed && climateRouteClosed && periodResult.SourceInputsClosed && qCorrRouteClosed && fanRouteClosed && coolingCharacteristics.All(x=>x is null || x.SourceSupported);
            // Stage5F.1B: preserve the precise missing-source dimensions across the H5057 ->
            // H5056 -> H5050 boundary. This is diagnostic only; never change kWh or source closure.
            var sourceGaps = new List<string>();
            if (!pre.SourceInputsClosed) sourceGaps.Add("PRE_BALANCE");
            if (d is null || !d.SourceInputsClosed) sourceGaps.Add("TYPED_RLT_DEFINITION");
            if (!processRowsClosed) sourceGaps.Add("MONTHLY_PROCESS_CHARACTERISTICS");
            if (!climateRouteClosed) sourceGaps.Add("SITE_CLIMATE_DEGREE_HOUR_TRANSFORM");
            if(coolingCharacteristics.Any(x=>x is { SourceSupported:false })) sourceGaps.Add("KVS_COOLING_CHARACTERISTIC_DOMAIN_OR_NEGATIVE_RAW");
            if (!kvsTemperatureClosed) sourceGaps.Add("KVS_SUPPLY_TEMPERATURE_EQ29_32");
            if (!periodResult.SourceInputsClosed) sourceGaps.Add("H5056_DHEIZ_HEATING_DAYS");
            if (!nightBuildingTransferClosed) sourceGaps.Add("NIGHT_VENTILATION_BUILDING_TRANSFER");
            if (!declaredNightCalendarSourceClosed) sourceGaps.Add("NIGHT_CALENDAR_EQ5_NOT_RECONCILED");
            if (!vvsFlowSourceClosed) sourceGaps.Add("VVS_LOAD_DEPENDENT_FLOW_EQ23_24");
            if (!fanRouteClosed) sourceGaps.Add("FAN_SOURCE_OR_CAPACITY");
            if (!qCorrRouteClosed) sourceGaps.Add("NIGHT_VENTILATION_MONTHLY_USE_DAYS");
            if(verifySynchronizedSteam)
            {
                // Temperature-domain check above must remain closed. Only a
                // finite negative printed raw characteristic with an exact zero
                // candidate is permitted in the explicitly nonposting comparison.
                var boundedNegative=allowableComparison&&kvsTemperatureClosed&&
                    coolingCharacteristics.Where(x=>x is {SourceSupported:false}).All(x=>
                        x!.RawCharacteristic<0&&double.IsFinite(x.RawCharacteristic)&&x.CandidateEnergy==0);
                SteamNeed(sourceGaps.All(g=>g=="PRE_BALANCE"||g=="TYPED_RLT_DEFINITION"||
                        boundedNegative&&g=="KVS_COOLING_CHARACTERISTIC_DOMAIN_OR_NEGATIVE_RAW")&&
                    d is not null&&H5057SignedCoolingClimate.Supports(d),
                    "unresolved numerical branch "+pre.ZoneId.Value+": "+string.Join(",",sourceGaps));
            }
            zones.Add(pre with
            {
                FanFinalEnergyHeating=new MonthlyValues<EnergyKWh>(fanH), FanFinalEnergyCooling=new MonthlyValues<EnergyKWh>(fanC),
                UsefulHeatingAirRenewal=new MonthlyValues<EnergyKWh>(qhLe), UsefulCoolingAirRenewal=new MonthlyValues<EnergyKWh>(qcLe),
                UsefulHeatingConditioning=new MonthlyValues<EnergyKWh>(qh), UsefulCoolingConditioning=new MonthlyValues<EnergyKWh>(qc),
                UsefulHumidification=new MonthlyValues<EnergyKWh>(qst), AirHeatingDemandCorrection=new MonthlyValues<EnergyKWh>(corr), SourceInputsClosed=sourceClosed,
                MonthlyFanReceipts=fanReceipts.ToArray(), SiteCharacteristicCandidates=siteCandidates.ToArray(), KvsTemperatureReceipts=kvsTemperatures, CoolingCharacteristicReceipts=coolingCharacteristics,
                EffectiveAirVolumeCubicMetres=ventilationReferenceVolume,
                HeatingOperatingVolumeFlowCubicMetresPerHour=hOperatingFlow,
                DailyRltRuntimeHours=dailyRltVector,
                MonthlyUsageDays=usageDaysVector,
                CoverageNote=sourceClosed?(fanOnlyLe?"H 5057 §5.1.1.6 pure LE: fan/airflow sources closed; Table 3 LE characteristics are reference diagnostics, no process conditioning posted.":"H 5057 source inputs, characteristic rows, Eq.(104) correction and climate route are closed for this branch."):
                    $"H 5057 source inputs remain open; unmet=[{string.Join(",", sourceGaps)}]. No missing process/runtime/climate data are inferred from downstream results."
            });
        }
        var closed=!apEquivalentKvsComparison && diagnostics.All(x=>x.Severity!=DiagnosticSeverity.Error && !x.Code.StartsWith("EAW-H5057-RES-",StringComparison.Ordinal))&&zones.All(x=>x.SourceInputsClosed)&&periodResults.All(x=>x.SourceInputsClosed);
        var result = new H5057RltResult(zones,preBalance.AirChangeTransfers,diagnostics.OrderBy(x=>x.Code,StringComparer.Ordinal).ToArray(),closed,false)
        {
            OperatingPeriods = periodResults.ToArray(),
            ExecutionProfileId = apEquivalentKvsComparison ? "REF11F-AP-COMPARISON-NONPOSTING" : H5057ExecutionProfiles.ReconciledProduction.ProfileId
        };
        if(verifySynchronizedSteam)
        {
            SteamNeed(result.IsCalculated&&result.Zones.Count==defs.Count&&
                result.Zones.Select(z=>z.VentilationId).ToHashSet().SetEquals(defs.Keys)&&
                result.OperatingPeriods.Count==defs.Count&&result.OperatingPeriods.All(p=>p.SourceInputsClosed),
                "complete freshly calculated branch and period roster required");
            var settled=new List<H5057ZoneResult>();
            bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8+1e-10*Math.Abs(b);
            foreach(var group in defs.Values.GroupBy(d=>d.SharedFanOwner!.OwnerKey,StringComparer.Ordinal))
            {
                var rows=group.ToArray();var owner=rows[0].SharedFanOwner!;
                // Both kernels independently evaluate one owner from the original
                // physical definitions and this invocation's fresh raw branch values.
                var fan=H5057CommonFanSettlement.EvaluateSynchronizedCav(owner,project,rows,result);
                var treatment=H5057SynchronizedSteamCav.Evaluate(owner,project,rows,result,monthlyDemand,climate,profiles,allowableComparison);
                SteamNeed(fan.Months.Select(m=>m.Index).SequenceEqual(Enumerable.Range(0,12))&&
                    treatment.Months.Select(m=>m.Index).SequenceEqual(Enumerable.Range(0,12)),
                    "12 reconciled owner months required");
                foreach(var d in rows)
                {
                    var z=result.Zones.Single(x=>x.VentilationId==d.VentilationId);
                    var f=fan.Months.Select(m=>m.Branches.Single(x=>x.VentilationId==d.VentilationId.Value)).ToArray();
                    var t=treatment.Months.Select(m=>m.Branches.Single(x=>x.VentilationId==d.VentilationId.Value)).ToArray();
                    SteamNeed(Enumerable.Range(0,12).All(m=>
                        Near(f[m].HeatingKwh,z.FanFinalEnergyHeating[m])&&Near(f[m].CoolingKwh,z.FanFinalEnergyCooling[m])&&
                        Near(t[m].HeatingKwh,z.UsefulHeatingConditioning[m])&&Near(t[m].CoolingKwh,z.UsefulCoolingConditioning[m])&&
                        Near(t[m].SteamUsefulKwh,z.UsefulHumidification[m])&&Near(t[m].HeatingCorrectionKwh,z.AirHeatingDemandCorrection[m])&&
                        f[m].HeatingKwh>=0&&f[m].CoolingKwh>=0&&t[m].HeatingKwh>=0&&t[m].CoolingKwh>=0&&t[m].SteamUsefulKwh>=0),
                        "independent owner/branch energy disagreement: "+d.VentilationId.Value);
                    // The fresh branch values have been checked against the one
                    // physical owner. Do not copy/promote a persisted diagnostic.
                    // Every applicable non-characteristic source gap was rejected
                    // above. An allowable comparison may retain only bounded
                    // negative raw characteristics, which cannot receive this
                    // quantity-specific equation verification.
                    var treatmentVerified=z.CoolingCharacteristicReceipts.Count==12&&
                        z.CoolingCharacteristicReceipts.All(x=>x is not {SourceSupported:false});
                    settled.Add(z with{SourceInputsClosed=!allowableComparison,
                        SynchronizedTreatmentEquationsVerified=treatmentVerified,
                        CoverageNote=allowableComparison
                        ?(treatmentVerified
                            ?"Reference-envelope CAV: native periods and independently evaluated owner fan/treatment equations verified; equipment selection and H5050 admission separate."
                            :"Nonposting allowable comparison: common fan/treatment reconciled; signed Eq82–84 negative raw characteristics retained; no normative closure.")
                        :"Synchronized steam CAV: native periods, original prebalance and independently evaluated common fan/treatment reconciled; air-side component only."});
                }
            }
            SteamNeed(settled.Count==defs.Count&&settled.Select(z=>z.ZoneId).Distinct().Count()==defs.Count,
                "complete distinct reconciled common air-side roster");
            return result with{Zones=settled.OrderBy(z=>z.VentilationId.Value,StringComparer.Ordinal).ToArray(),
                SourceSurfaceClosed=!allowableComparison,H5057_2NumericallyAccepted=false};
        }
        return H5057CommonFanSettlement.Complete(project,defs.Values.ToArray(),result,climate,profiles,monthlyDemand);
    }

    private static H5057ZoneOperatingPeriodResult BuildOperatingPeriodResult(H5057OperatingPeriodSchedule schedule)
    {
        var months = new H5057OperatingPeriodMonthResult[12];
        if (schedule.HeatingDays is null)
        {
            for (var m = 0; m < 12; m++)
                months[m] = new H5057OperatingPeriodMonthResult(schedule.CalendarDays[m], schedule.UsageDays[m], null, null, null, null, null);
            return new H5057ZoneOperatingPeriodResult(schedule.ZoneId, months, false, "BLOCKED_DHEIZ_MAPPING", schedule.SourceNote);
        }

        for (var m = 0; m < 12; m++)
        {
            var d = schedule.CalendarDays[m];
            var dNutz = schedule.UsageDays[m];
            var dHeiz = schedule.HeatingDays[m];
            var dH = H5057EquationKernel.Eq1RltHeatingDays(dHeiz, d);
            var dC = H5057EquationKernel.Eq2RltCoolingDays(dHeiz, d);
            var dNutzH = H5057EquationKernel.Eq3UsageDaysHeating(dNutz, dHeiz, d);
            var dNutzC = H5057EquationKernel.Eq4UsageDaysCooling(dNutz, dHeiz, d);
            months[m] = new H5057OperatingPeriodMonthResult(d, dNutz, dHeiz, dH, dC, dNutzH, dNutzC);
        }
        return new H5057ZoneOperatingPeriodResult(schedule.ZoneId, months, schedule.SourceInputsClosed,
            schedule.SourceInputsClosed ? "H5056_DHEIZ_TYPED" : "DHEIZ_SOURCE_OPEN", schedule.SourceNote);
    }

    /// <summary>For a national climate pair, Table 4 process characteristics
    /// need the site transformation of §8.3.4. Explicit site rows already
    /// describe that climate. This never enables comparison temperatures
    /// or supplies a missing fan, flow, humidity or operating calendar.</summary>
    public static H5057RltDefinition BindNationalClimate(H5057RltDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if(definition.UseCatalogSiteClimateConversion||definition.UseAnnualProcessCharacteristic||
           definition.MonthlyProcessCharacteristics is not null||definition.SharedFanOwner is not null||
           definition.SystemKind is not (H5057SystemKind.ConstantVolumeProcess or H5057SystemKind.VariableVolumeProcess)||
           definition.Conditioning==H5057ConditioningKind.None||!definition.SourceInputsClosed||
           definition.IsComparativeNightCalendar||ResolveProcessCharacteristics(definition) is not {Count:12})
            return definition;
        // A site conversion does not establish a valid load-resolved
        // supply temperature or an admissible cooling characteristic.
        return definition with {UseCatalogSiteClimateConversion=true};
    }

    internal static IReadOnlyList<H5057CharacteristicValues>? ResolveProcessCharacteristics(H5057RltDefinition? definition)
    {
        if (definition is null || definition.SystemKind is H5057SystemKind.None or H5057SystemKind.AirRenewal) return null;
        if (definition.MonthlyProcessCharacteristics is { Count: 12 } explicitRows) return explicitRows;
        // Section 8.3.2 / Table 4 assumes equal heat and moisture recovery.
        // Even a manually selected catalog row cannot establish unequal recovery.
        if (!H5057NormativeDefaults.IsCatalogMoistureRecoveryCompatible(definition)) return null;

        if (definition.ProcessCharacteristicVariantNumber is { } explicitVariant)
        {
            if (explicitVariant is < 1 or > H5057NormativeCoverage.ProcessCharacteristicVariantCount)
                throw new ArgumentOutOfRangeException(nameof(definition.ProcessCharacteristicVariantNumber));
            return H5057MonthlyProcessCharacteristicCatalog.GetYear(explicitVariant);
        }

        var recovery = definition.HeatRecoveryKind;
        var phi = recovery == H5057HeatRecoveryKind.None ? 0.0 : definition.HeatRecoveryFraction ?? 0.0;
        try
        {
            var exactVariant = H5057NormativeDefaults.ResolveProcessVariant(
                definition.HumidityRequirement, definition.HumidifierKind, recovery, phi);
            return H5057MonthlyProcessCharacteristicCatalog.GetYear(exactVariant);
        }
        catch (ArgumentException) when (recovery is H5057HeatRecoveryKind.Heat or H5057HeatRecoveryKind.HeatAndMoisture)
        {
            // H 5057-1 section 8.3.2 permits real heat-recovery fractions between the Table-4 support states.
            // The source table itself stays exact; production interpolates every monthly characteristic field
            // between the adjacent 0/45/60/75/90 % support variants. No H 5057-2 output is consulted.
            return InterpolateHeatRecoveryCharacteristics(definition, phi);
        }
        catch (ArgumentException)
        {
            // Unsupported free heat+moisture-recovery states remain fail-visible. In particular, do not
            // substitute a neighbouring Table-4 variant merely to make a validation configuration execute.
            return null;
        }
    }

    internal static IReadOnlyList<H5057CharacteristicValues>? InterpolateHeatRecoveryCharacteristics(
        H5057RltDefinition definition, double heatRecoveryFraction)
    {
        if (!double.IsFinite(heatRecoveryFraction) || heatRecoveryFraction < 0.0 || heatRecoveryFraction > 0.90)
            return null;

        var supports = new[] { 0.0, 0.45, 0.60, 0.75, 0.90 };
        var noRecoveryVariant = H5057NormativeDefaults.ResolveProcessVariant(
            definition.HumidityRequirement, definition.HumidifierKind, H5057HeatRecoveryKind.None, 0.0);
        // Eq.93–95: preserve the declared recovery type at all nonzero supports.
        if(!H5057NormativeDefaults.IsCatalogMoistureRecoveryCompatible(definition))return null;
        int[] variants;
        try { variants=new[]{noRecoveryVariant}.Concat(supports.Skip(1).Select(x=>
            H5057NormativeDefaults.ResolveProcessVariant(definition.HumidityRequirement,definition.HumidifierKind,definition.HeatRecoveryKind,x))).ToArray(); }
        catch(ArgumentException) { return null; }

        var upper = Array.FindIndex(supports, x => x >= heatRecoveryFraction - 1e-12);
        if (upper < 0) return null;
        if (upper == 0 || Math.Abs(supports[upper] - heatRecoveryFraction) <= 1e-12)
            return H5057MonthlyProcessCharacteristicCatalog.GetYear(variants[upper]);
        var lower = upper - 1;
        var loRows = H5057MonthlyProcessCharacteristicCatalog.GetYear(variants[lower]);
        var hiRows = H5057MonthlyProcessCharacteristicCatalog.GetYear(variants[upper]);
        return Enumerable.Range(0, 12)
            .Select(m => InterpolateCharacteristic(loRows[m], hiRows[m], supports[lower], supports[upper], heatRecoveryFraction))
            .ToArray();
    }

    private static H5057CharacteristicValues InterpolateCharacteristic(
        H5057CharacteristicValues lower, H5057CharacteristicValues upper,
        double lowerFraction, double upperFraction, double actualFraction) => new(
        H5057EquationKernel.InterpolateRecovery(lower.HeatingAt20CWhPerCubicMetrePerHour, upper.HeatingAt20CWhPerCubicMetrePerHour, lowerFraction, upperFraction, actualFraction),
        H5057EquationKernel.InterpolateRecovery(lower.HeatingGradient10, upper.HeatingGradient10, lowerFraction, upperFraction, actualFraction),
        H5057EquationKernel.InterpolateRecovery(lower.HeatingGradient14, upper.HeatingGradient14, lowerFraction, upperFraction, actualFraction),
        H5057EquationKernel.InterpolateRecovery(lower.HeatingGradient28, upper.HeatingGradient28, lowerFraction, upperFraction, actualFraction),
        H5057EquationKernel.InterpolateRecovery(lower.HeatingGradient35, upper.HeatingGradient35, lowerFraction, upperFraction, actualFraction),
        H5057EquationKernel.InterpolateRecovery(lower.HeatingGradient42, upper.HeatingGradient42, lowerFraction, upperFraction, actualFraction),
        H5057EquationKernel.InterpolateRecovery(lower.HeatingGradient50, upper.HeatingGradient50, lowerFraction, upperFraction, actualFraction),
        H5057EquationKernel.InterpolateRecovery(lower.SteamHumidificationWhPerCubicMetrePerHour, upper.SteamHumidificationWhPerCubicMetrePerHour, lowerFraction, upperFraction, actualFraction),
        H5057EquationKernel.InterpolateRecovery(lower.CoolingAt20CWhPerCubicMetrePerHour, upper.CoolingAt20CWhPerCubicMetrePerHour, lowerFraction, upperFraction, actualFraction),
        H5057EquationKernel.InterpolateRecovery(lower.CoolingGradient10, upper.CoolingGradient10, lowerFraction, upperFraction, actualFraction),
        H5057EquationKernel.InterpolateRecovery(lower.CoolingGradient14, upper.CoolingGradient14, lowerFraction, upperFraction, actualFraction),
        H5057EquationKernel.InterpolateRecovery(lower.CoolingGradient28, upper.CoolingGradient28, lowerFraction, upperFraction, actualFraction));

    private static void ValidateDeclaredNightBuildingTransfer(ResolvedUsageProfile p,H5057RltDefinition d,VentilationDefinition ventilation)
    {
        double? nightAch=d.NightVentilationAirChangePerHourOverride??p.NightAirChangePerHour;
        double? nightHours=d.DailyNightVentilationHoursOverride??p.DailyNightVentilationHours;
        var dayHours=d.SystemKind==H5057SystemKind.AirRenewal?p.DailyUsageHours:d.DailyRltHoursOverride??p.DailyRltHours??p.DailyUsageHours;
        if(!d.SourceInputsClosed || string.IsNullOrWhiteSpace(d.SourceId) || ventilation.Mode!=VentilationMode.Mechanical ||
            ventilation.MechanicalVentilatedVolumeFraction!=1 || ventilation.ZoneIds.Count!=1 || !ventilation.NightVentilationAvailable ||
            d.SystemKind==H5057SystemKind.VariableVolumeProcess ||
            nightAch is null || !double.IsFinite(nightAch.Value) || nightAch.Value<p.HygienicAirChangePerHour || nightAch.Value>1.5 ||
            nightHours is null || !double.IsFinite(nightHours.Value) || nightHours.Value<0 || nightHours.Value>8 ||
            !double.IsFinite(dayHours) || dayHours<0 || dayHours+nightHours.Value>24 ||
            d.MonthlyNightVentilationDays is null)
            throw new InvalidOperationException("REF9V: explicit, disjoint, fully mechanical single-zone LE/KVS night operation within B 8110 limits is required.");
        H5057NightCalendarBoundary.ValidateDeclared(d.MonthlyNightVentilationDays,CalendarDays,CalendarDays);
    }

    private static (MonthlyValues<AirChangeRatePerHour> Heating, MonthlyValues<AirChangeRatePerHour> Cooling) MonthlyAirChanges(
        ResolvedUsageProfile p, H5057RltDefinition d, VentilationDefinition ventilation)
    {
        var h = new double[12]; var c = new double[12];
        for (var m = 0; m < 12; m++)
        {
            var usageDays = p.MonthlyUsageDays[m];
            var baseAch = d.SystemKind == H5057SystemKind.AirRenewal
                ? p.HygienicAirChangePerHour
                : p.RltAirChangePerHour ?? p.HygienicAirChangePerHour;
            var dailyH = d.SystemKind == H5057SystemKind.AirRenewal ? p.DailyUsageHours : d.DailyRltHoursOverride ?? p.DailyRltHours ?? p.DailyUsageHours;
            h[m] = H5057EquationKernel.Eq10AirRenewalMonthlyAirChange(baseAch, dailyH, usageDays, CalendarDays[m]);
            c[m] = d.Conditioning == H5057ConditioningKind.Heating && d.SystemKind != H5057SystemKind.AirRenewal
                ? H5057EquationKernel.Eq10AirRenewalMonthlyAirChange(p.HygienicAirChangePerHour, dailyH, usageDays, CalendarDays[m])
                : h[m];
            var nNight = d.NightVentilationAirChangePerHourOverride ?? p.NightAirChangePerHour;
            var tNight = d.DailyNightVentilationHoursOverride ?? p.DailyNightVentilationHours;
            if (ventilation.NightVentilationAvailable && nNight is { } nNightValue && tNight is { } tNightValue)
            {
                // Explicit dC,NL owns the night volume. Keep the legacy usage-day transfer only
                // as a diagnostic fallback; post-balance admission rejects absent/invalid schedules.
                var explicitDays = d.MonthlyNightVentilationDays;
                var validDays = explicitDays is { Count: 12 } && !explicitDays.Where((days,month)=>
                    !double.IsFinite(days) || days<0 || days>CalendarDays[month]).Any();
                var night = H5057EquationKernel.Eq11NightMonthlyAirChange(nNightValue, tNightValue,
                    validDays ? explicitDays![m] : usageDays, CalendarDays[m]);
                // Eq.(11) uses calendar d in numerator and denominator; Eq.(6)/(12)
                // then weights by dC,NL/d. The product is night as calculated above.
                c[m] = d.UseDeclaredNightBuildingTransfer ? c[m]+night : Math.Max(c[m], night);
            }
        }
        return (new MonthlyValues<AirChangeRatePerHour>(h), new MonthlyValues<AirChangeRatePerHour>(c));
    }

    private static H5057ZoneResult EmptyZone(ZoneId zoneId, VentilationId ventilationId,
        H5057SystemKind systemKind, H5057ConditioningKind conditioning,
        MonthlyValues<AirChangeRatePerHour> h, MonthlyValues<AirChangeRatePerHour> c, bool closed, string note) =>
        new(zoneId, ventilationId, systemKind, conditioning, h, c,
            MonthlyValues<EnergyKWh>.Zero, MonthlyValues<EnergyKWh>.Zero, MonthlyValues<EnergyKWh>.Zero,
            MonthlyValues<EnergyKWh>.Zero, MonthlyValues<EnergyKWh>.Zero, MonthlyValues<EnergyKWh>.Zero, closed, note);

    // Shared and independent fan routes consume exactly the same declared/default SFP selection.
    internal static double? ResolveFanSfp(H5057RltDefinition d,bool extract)
    {
        var variable=d.SystemKind==H5057SystemKind.VariableVolumeProcess;
        var conditioned=d.Conditioning!=H5057ConditioningKind.None || d.HumidifierKind!=H5057HumidifierKind.None;
        var declared = extract ? d.ExtractSpecificFanPowerWattsPerCubicMetrePerSecond : d.SupplySpecificFanPowerWattsPerCubicMetrePerSecond;
        var pressure = extract ? d.ExtractPressureRisePascal : d.SupplyPressureRisePascal;
        var efficiency = extract ? d.ExtractFanEfficiency : d.SupplyFanEfficiency;
        if (declared.HasValue) return declared;
        if (pressure.HasValue || variable)
            return H5057EquationKernel.Eq42To43SpecificFanPower(pressure ?? (extract ? H5057NormativeDefaults.DefaultVvsExtractPressurePascal : H5057NormativeDefaults.DefaultVvsSupplyPressurePascal),efficiency ?? H5057NormativeDefaults.DefaultFanTotalEfficiency);
        return d.UseNormativeDefaultSfp ? H5057NormativeDefaults.DefaultSpecificFanPower(d.SfpUsageClass,conditioned,extract) : null;
    }

    private static (double heating,double cooling,H5057MonthlyFanReceipt receipt,bool closed) MonthlyFanEnergy(
        H5057RltDefinition? d,double designFlow,double hFlow,double cFlow,double hHours,double cHours,
        double hygienicVolume,double nightFlow,double nightHours,double calendarDays,bool nightClosed,bool periodClosed)
    {
        var variable = d?.SystemKind == H5057SystemKind.VariableVolumeProcess;
        var totalHours=hHours+cHours+nightHours;
        var normalVolume=hFlow*hHours+cFlow*cHours;
        var nightVolume=nightFlow*nightHours;
        var volume=(variable ? Math.Max(normalVolume,hygienicVolume) : normalVolume)+nightVolume;
        var heatingFraction=hHours+cHours>0 ? hHours/(hHours+cHours) : 0.0;
        var moment=totalHours>0 && designFlow>0 ? H5057EquationKernel.VvsCubicFlowMoment(volume,volume/(24.0*calendarDays),designFlow) : 0.0;
        var closed = d is not null && nightClosed && periodClosed && (totalHours<=0 || volume<=designFlow*totalHours+1e-8);
        if (d is null || !periodClosed || designFlow<=0 || totalHours<=0)
            return (0,0,new(designFlow,0,0,0,0,0,0,0,nightClosed),closed);
        var ss=ResolveFanSfp(d,false); var se=ResolveFanSfp(d,true);
        closed &= ss.HasValue && se.HasValue;
        double hs,he,cs,ce;
        if (variable)
        {
            // Eqs. (63)-(67): integrate one monthly volume and cubic moment, then apply independent fan parameters.
            var supply=H5057EquationKernel.VvsFanEnergyKilowattHours(volume,moment,designFlow,ss??0,d.ConstantPressureFractionSupply??H5057NormativeDefaults.DefaultVvsConstantPressureFraction,1);
            var extract=H5057EquationKernel.VvsFanEnergyKilowattHours(volume,moment,designFlow,se??0,d.ConstantPressureFractionExtract??H5057NormativeDefaults.DefaultVvsConstantPressureFraction,1);
            hs=supply*heatingFraction; he=extract*heatingFraction; cs=supply-hs; ce=extract-he;
        }
        else
        {
            // Eq.36–41: installed fan power; Eq.52–56: the same rated power in both KVS periods.
            // Reduced thermal/conditioning airflow does not replace the rated electrical power.
            bool fixedRated=d.SystemKind==H5057SystemKind.ConstantVolumeProcess;
            var hFanFlow=fixedRated?designFlow:hFlow;
            var cFanFlow=fixedRated?designFlow:cFlow;
            hs=H5057EquationKernel.Eq36To37FanPowerKilowatts(hFanFlow,ss??0)*hHours;
            he=H5057EquationKernel.Eq36To37FanPowerKilowatts(hFanFlow,se??0)*hHours;
            cs=H5057EquationKernel.Eq36To37FanPowerKilowatts(cFanFlow,ss??0)*cHours+H5057EquationKernel.Eq36To37FanPowerKilowatts(designFlow,ss??0)*nightHours;
            ce=H5057EquationKernel.Eq36To37FanPowerKilowatts(cFanFlow,se??0)*cHours+H5057EquationKernel.Eq36To37FanPowerKilowatts(designFlow,se??0)*nightHours;
        }
        return (hs+he,cs+ce,new H5057MonthlyFanReceipt(designFlow,volume,moment,hs+cs,he+ce,nightHours,nightVolume,heatingFraction,nightClosed) {SupplyHeatingEnergy=hs,SupplyCoolingEnergy=cs},closed);
    }
}
