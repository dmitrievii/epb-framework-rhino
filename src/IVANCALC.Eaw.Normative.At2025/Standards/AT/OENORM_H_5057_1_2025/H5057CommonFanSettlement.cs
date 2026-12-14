using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Primitives;
namespace IVANCALC.Eaw.Normative.At2025.H5057_1;

/// <summary>Non-posting common fan candidate. Uses typed H5057 period and volume receipts.
/// CAV runtime must be explicitly supplied; VVS uses the existing monthly moment approximation.
/// Does not close statutory source inputs or modify the original branch receipts.</summary>
public static class H5057CommonFanSettlement
{
    public sealed record Allocation(string VentilationId,double HeatingKwh,double CoolingKwh);
    public sealed record Month(int Index,double DesignFlow,double IntegratedVolume,double? CommonCavHours,
        double CubicMoment,double SupplyKwh,double ExtractKwh,IReadOnlyList<Allocation> Branches);
    public sealed record Candidate(string OwnerKey,IReadOnlyList<Month> Months)
    {
        public bool SourceInputsClosed => false;
        // Calendar closure is quantity-specific; it does not close fan allocation, treatment or H5050.
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public string? ClosedCavCalendarSource { get; init; }
        public double AnnualKwh => Months.Sum(m=>m.SupplyKwh+m.ExtractKwh);
    }
    private static void Require(bool c,string message)
    { if(!c)throw new InvalidOperationException("HF2A-HF1 common fan candidate HOLD: "+message); }
    private static bool Finite(double x)=>double.IsFinite(x)&&x>=0;
    private static bool Close(double a,double b)=>Math.Abs(a-b)<=1e-8+1e-10*Math.Abs(b);
    private static double Sfp(H5057RltDefinition d,bool extract)
    {
        var s=H5057RltCalculator.ResolveFanSfp(d,extract);
        Require(s.HasValue&&Finite(s.Value),"missing common fan SFP"); return s!.Value;
    }
    public static Candidate Evaluate(H5057SharedFanOwner owner,EawProject project,
        IReadOnlyList<H5057RltDefinition> definitions,H5057RltResult result)
    {
        var design=owner.DesignFlow;
        Require(!string.IsNullOrWhiteSpace(owner.OwnerKey)&&Finite(design)&&design>0&&owner.ZoneIds.Count>=2&&owner.ZoneIds.Distinct(StringComparer.Ordinal).Count()==owner.ZoneIds.Count,"invalid common owner");
        Require(definitions.Count==owner.ZoneIds.Count&&definitions.Select(d=>d.VentilationId).Distinct().Count()==definitions.Count,"exact disjoint definition roster required");
        var kind=definitions[0].SystemKind; var conditioning=definitions[0].Conditioning;
        var variable=kind==H5057SystemKind.VariableVolumeProcess;
        Require(variable||kind==H5057SystemKind.ConstantVolumeProcess,"common CAV/VAV required");
        var commonCavHours=owner.CommonCavHours;
        var calendar=owner.CommonCavCalendar;
        Require(variable?commonCavHours is null&&calendar is null:(calendar is not null?commonCavHours is null:commonCavHours is {Count:12}),"CAV requires exactly one common calendar source; VVS must not use a CAV calendar");
        var rows=definitions.OrderBy(b=>b.VentilationId.Value,StringComparer.Ordinal).Select(d=>{
            var v=project.VentilationDefinitions.SingleOrDefault(x=>x.Id==d.VentilationId);
            Require(v is not null&&v.ZoneIds.Count==1&&!v.NightVentilationAvailable&&v.Mode!=VentilationMode.Natural&&v.MechanicalVentilatedVolumeFraction==1,"invalid ventilation branch");
            var z=result.Zones.SingleOrDefault(x=>x.VentilationId==d.VentilationId&&x.ZoneId==v!.ZoneIds.Single());
            var p=result.OperatingPeriods.SingleOrDefault(x=>x.ZoneId==v!.ZoneIds.Single());
            Require(z is not null&&p is not null,"missing zone or period");
            var o=d.SharedFanOwner;
            Require(o is not null&&o.OwnerKey==owner.OwnerKey&&o.DesignFlow==design&&o.ZoneIds.OrderBy(x=>x,StringComparer.Ordinal).SequenceEqual(owner.ZoneIds.OrderBy(x=>x,StringComparer.Ordinal))&&((o.CommonCavHours is null&&commonCavHours is null)||(o.CommonCavHours is not null&&commonCavHours is not null&&o.CommonCavHours.SequenceEqual(commonCavHours))),"inconsistent common owner declarations");
            Require(calendar is null?o!.CommonCavCalendar is null:calendar.SameSource(o!.CommonCavCalendar),"inconsistent synchronized CAV calendars");
            Require(!d.SourceInputsClosed&&!z!.SourceInputsClosed&&d.SystemKind==kind&&z.SystemKind==kind&&d.Conditioning==conditioning&&d.MaximumVolumeFlowCubicMetresPerHour is double q&&Finite(q)&&q>0&&v!.MechanicalAirFlowCubicMetresPerHour is double vf&&Close(q,vf),"branch owner/classification/rating mismatch");
            Require(p!.SourceInputsClosed&&p.Months.Count==12&&z!.MonthlyFanReceipts.Count==12&&z.DailyRltRuntimeHours.Count==12,"typed H5056 operating period and 12 H5057 receipts required");
            return (Branch:v!,Def:d,Zone:z!,Period:p!);
        }).ToArray();
        Require(rows.Select(r=>r.Zone.ZoneId.Value).Distinct().Count()==rows.Length&&rows.Select(r=>r.Zone.ZoneId.Value).ToHashSet(StringComparer.Ordinal).SetEquals(owner.ZoneIds)&&Close(rows.Sum(r=>r.Def.MaximumVolumeFlowCubicMetresPerHour!.Value),design),"branch roster or summed design capacity differs from common owner");
        var first=rows[0].Def;
        double ss=Sfp(first,false),se=Sfp(first,true),fs=first.ConstantPressureFractionSupply??H5057NormativeDefaults.DefaultVvsConstantPressureFraction,fe=first.ConstantPressureFractionExtract??H5057NormativeDefaults.DefaultVvsConstantPressureFraction;
        Require(Finite(fs)&&fs<=1&&Finite(fe)&&fe<=1,"invalid pressure fraction");
        Require(rows.All(r=>Sfp(r.Def,false)==ss&&Sfp(r.Def,true)==se&&(r.Def.ConstantPressureFractionSupply??H5057NormativeDefaults.DefaultVvsConstantPressureFraction)==fs&&(r.Def.ConstantPressureFractionExtract??H5057NormativeDefaults.DefaultVvsConstantPressureFraction)==fe),"conflicting common fan characteristics");
        var months=new List<Month>();
        for(int m=0;m<12;m++)
        {
            var days=rows[0].Period.Months[m].CalendarDays;
            Require(double.IsFinite(days)&&days>0&&days<=31&&rows.All(r=>r.Period.Months[m].CalendarDays==days),"calendar mismatch");
            var hours=new double[rows.Length]; var volumes=new double[rows.Length]; var hWeights=new double[rows.Length]; var cWeights=new double[rows.Length];
            for(int i=0;i<rows.Length;i++)
            {
                var r=rows[i];var pm=r.Period.Months[m];var fan=r.Zone.MonthlyFanReceipts[m];var daily=r.Zone.DailyRltRuntimeHours[m];
                Require(pm.UsageDaysHeating.HasValue&&pm.UsageDaysCooling.HasValue&&Finite(pm.UsageDaysHeating.Value)&&Finite(pm.UsageDaysCooling.Value)&&Finite(daily)&&daily<=24&&Finite(pm.UsageDays)&&pm.UsageDays<=days&&Close(pm.UsageDaysHeating.Value+pm.UsageDaysCooling.Value,pm.UsageDays),"unresolved period shares");
                var h=daily*pm.UsageDaysHeating!.Value;var c=daily*pm.UsageDaysCooling!.Value;
                hours[i]=h+c;volumes[i]=fan.IntegratedVolume;
                Require(fan.DesignFlow==r.Def.MaximumVolumeFlowCubicMetresPerHour&&fan.NightScheduleResolved&&fan.NightHours==0&&fan.NightVolume==0&&Finite(volumes[i])&&volumes[i]<=fan.DesignFlow*hours[i]+1e-8&&Close(fan.HeatingFraction,hours[i]>0?h/hours[i]:0),"invalid branch fan receipt or competing night operation");
                var weight=variable?volumes[i]:fan.DesignFlow*hours[i];
                hWeights[i]=weight*fan.HeatingFraction;cWeights[i]=weight-hWeights[i];
            }
            var volume=volumes.Sum();double moment=0,supply,extract;double? cav=null;
            if(variable)
            {
                moment=H5057EquationKernel.VvsCubicFlowMoment(volume,volume/(24*days),design);
                supply=H5057EquationKernel.VvsFanEnergyKilowattHours(volume,moment,design,ss,fs,1);
                extract=H5057EquationKernel.VvsFanEnergyKilowattHours(volume,moment,design,se,fe,1);
            }
            else
            {
                cav=calendar is null?commonCavHours![m]:calendar.ResolveMonth(m,days,rows.Select((r,i)=>(Id:r.Zone.ZoneId.Value,Hours:hours[i])).ToDictionary(x=>x.Id,x=>x.Hours,StringComparer.Ordinal));
                Require(Finite(cav.Value)&&cav.Value+1e-8>=hours.Max()&&cav.Value<=Math.Min(24*days,hours.Sum())+1e-8,"common CAV runtime outside union bounds");
                supply=H5057EquationKernel.Eq36To37FanPowerKilowatts(design,ss)*cav.Value;
                extract=H5057EquationKernel.Eq36To37FanPowerKilowatts(design,se)*cav.Value;
            }
            var total=supply+extract;var weights=hWeights.Sum()+cWeights.Sum();
            Require(Finite(total)&&Finite(moment)&&Finite(weights)&&(weights>0||total==0),"invalid common energy or allocation weights");
            var allocations=rows.Select((r,i)=>new Allocation(r.Branch.Id.Value,weights>0?total*hWeights[i]/weights:0,weights>0?total*cWeights[i]/weights:0)).ToArray();
            Require(Close(allocations.Sum(a=>a.HeatingKwh+a.CoolingKwh),total),"nonconservative settlement");
            months.Add(new(m,design,volume,cav,moment,supply,extract,allocations));
        }
        return new(owner.OwnerKey,months){ClosedCavCalendarSource=calendar?.SourceId};
    }

    /// <summary>
    /// Quantity-specific synchronized CAV settlement: Eq.36–41/52–56 rated fan power
    /// and typed H5056/H5057 period shares, with an explicit coincident calendar.
    /// Independently reconcile each branch's original fan receipt with the single
    /// common physical fan. No H5057 treatment, H5056 or H5050 admission is implied.
    /// </summary>
    public static Candidate EvaluateSynchronizedCav(H5057SharedFanOwner owner,EawProject project,
        IReadOnlyList<H5057RltDefinition> definitions,H5057RltResult result)
    {
        Require(owner.CommonCavCalendar is not null&&owner.CommonCavHours is null,
            "synchronized CAV requires explicit interval rows, not duration alone");
        Require(definitions.Count>=2&&definitions.All(d=>d.SystemKind==H5057SystemKind.ConstantVolumeProcess&&
            !string.IsNullOrWhiteSpace(d.SourceId)),"synchronized CAV physical definition required");
        Require(result.ExecutionProfileId==H5057ExecutionProfiles.ReconciledProduction.ProfileId,
            "comparative execution profile is not a synchronized CAV source");
        var candidate=Evaluate(owner,project,definitions,result);
        var calendar=owner.CommonCavCalendar!;
        var roster=definitions.OrderBy(d=>d.VentilationId.Value,StringComparer.Ordinal).Select(d=>
        {
            var v=project.VentilationDefinitions.Single(x=>x.Id==d.VentilationId);
            Require(v.Mode==VentilationMode.Mechanical,"fully mechanical CAV branches required");
            var z=result.Zones.Single(x=>x.VentilationId==d.VentilationId);
            var p=result.OperatingPeriods.Single(x=>x.ZoneId==z.ZoneId);
            Require(!string.IsNullOrWhiteSpace(p.SourceNote),"missing typed period provenance");
            return (Definition:d,Zone:z,Period:p,Calendar:calendar.Branches.Single(b=>b.ZoneId==z.ZoneId.Value));
        }).ToArray();
        var ss=Sfp(roster[0].Definition,false);var se=Sfp(roster[0].Definition,true);
        Require(ss>0&&se>0,"positive declared/resolved supply and extract SFP required");
        for(int m=0;m<12;m++)
        {
            var first=roster[0];var slots=first.Calendar.Months[m].OrderBy(x=>x.StartHour).ToArray();
            var h=first.Zone.DailyRltRuntimeHours[m]*first.Period.Months[m].UsageDaysHeating!.Value;
            var c=first.Zone.DailyRltRuntimeHours[m]*first.Period.Months[m].UsageDaysCooling!.Value;
            var month=candidate.Months[m];
            Require(month.CommonCavHours.HasValue&&Close(month.CommonCavHours.Value,h+c),
                "common CAV duration does not equal synchronized branch duration");
            foreach(var row in roster)
            {
                Require(row.Calendar.Months[m].OrderBy(x=>x.StartHour).SequenceEqual(slots),
                    "noncoincident intervals require a different common fan allocation authority");
                var rh=row.Zone.DailyRltRuntimeHours[m]*row.Period.Months[m].UsageDaysHeating!.Value;
                var rc=row.Zone.DailyRltRuntimeHours[m]*row.Period.Months[m].UsageDaysCooling!.Value;
                Require(Close(rh,h)&&Close(rc,c),"noncoincident heating/cooling period shares");
                var q=row.Definition.MaximumVolumeFlowCubicMetresPerHour!.Value;
                var ps=H5057EquationKernel.Eq36To37FanPowerKilowatts(q,ss);
                var pe=H5057EquationKernel.Eq36To37FanPowerKilowatts(q,se);
                var original=row.Zone.MonthlyFanReceipts[m];
                Require(Close(original.SupplyEnergy,ps*(h+c))&&Close(original.ExtractEnergy,pe*(h+c))&&
                    Close(original.SupplyHeatingEnergy,ps*h)&&Close(original.SupplyCoolingEnergy,ps*c),
                    "branch rated fan receipt inconsistent with synchronized period: "+row.Zone.ZoneId.Value);
                var allocation=month.Branches.Single(b=>b.VentilationId==row.Definition.VentilationId.Value);
                Require(Close(allocation.HeatingKwh,(ps+pe)*h)&&Close(allocation.CoolingKwh,(ps+pe)*c),
                    "branch common fan allocation inconsistent with rated power");
            }
            Require(Close(month.SupplyKwh,H5057EquationKernel.Eq36To37FanPowerKilowatts(owner.DesignFlow,ss)*(h+c))&&
                Close(month.ExtractKwh,H5057EquationKernel.Eq36To37FanPowerKilowatts(owner.DesignFlow,se)*(h+c)),
                "single physical owner fan balance");
        }
        // The frozen Candidate contract remains explicitly nonposting: the method proves
        // fan arithmetic and input consistency, not closure of the complete air-side service.
        return candidate;
    }

    internal static H5057RltResult Complete(EawProject project,IReadOnlyList<H5057RltDefinition> definitions,H5057RltResult raw,ClimateResult climate,IUsageProfileService profiles,IVANCALC.Eaw.Core.Calculation.Demand.MonthlyDemandResult demand)
    {
        var shared=definitions.Where(d=>d.SharedFanOwner is not null).ToArray();
        if(shared.Length==0)return raw;
        var candidates=new List<Candidate>();var treatment=new List<H5057CommonAirTreatmentSettlement.Candidate>();var diagnostics=raw.Diagnostics.ToList();
        foreach(var g in shared.GroupBy(d=>d.SharedFanOwner!.OwnerKey,StringComparer.Ordinal))
        {
            try{
                var fan=Evaluate(g.First().SharedFanOwner!,project,g.ToArray(),raw);candidates.Add(fan);
                try{
                    var definitionsForOwner=g.ToArray();
                    var first=definitionsForOwner[0];
                    if(first.SystemKind==H5057SystemKind.ConstantVolumeProcess&&first.Humidifier is
                        {Kind:H5057HumidifierKind.Steam,Requirement:H5057HumidityRequirement.WithTolerance,
                         SteamTechnology:H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance,SourceInputsClosed:true}&&
                        first.SharedFanOwner!.CommonCavCalendar is not null&&first.UseLoadResolvedKvsCharacteristics&&first.UseCatalogSiteClimateConversion)
                        treatment.Add(H5057SynchronizedSteamCav.Evaluate(first.SharedFanOwner!,project,definitionsForOwner,raw,demand,climate,profiles));
                    else treatment.Add(H5057CommonAirTreatmentSettlement.Evaluate(fan,definitionsForOwner,raw,climate.Basis));
                }
                catch(InvalidOperationException ex){diagnostics.Add(new("HF2A_HF2_COMMON_TREATMENT_INPUT_HOLD",DiagnosticSeverity.Warning,ex.Message,g.Key));}
                catch(ArgumentException ex){diagnostics.Add(new("HF2A_HF2_COMMON_TREATMENT_INPUT_HOLD",DiagnosticSeverity.Warning,ex.Message,g.Key));}
            }
            catch(InvalidOperationException ex){diagnostics.Add(new("HF2A_HF1_COMMON_FAN_INPUT_HOLD",DiagnosticSeverity.Warning,ex.Message,g.Key));}
            catch(ArgumentException ex){diagnostics.Add(new("HF2A_HF1_COMMON_FAN_INPUT_HOLD",DiagnosticSeverity.Warning,ex.Message,g.Key));}
        }
        var ids=shared.Select(d=>d.VentilationId).ToHashSet();
        diagnostics.Add(new("HF2A_HF1_COMMON_FAN_NONPOSTING",DiagnosticSeverity.Error,"Shared fan candidate is non-statutory: no independent branch fan energy posting; common air treatment and carrier settlement remain open."));
        return raw with {SharedFanCandidates=candidates.ToArray(),SharedTreatmentCandidates=treatment.ToArray(),SourceSurfaceClosed=false,H5057_2NumericallyAccepted=false,
            Diagnostics=diagnostics.ToArray(),Zones=raw.Zones.Select(z=>!ids.Contains(z.VentilationId)?z:z with{
                FanFinalEnergyHeating=MonthlyValues<EnergyKWh>.Zero,FanFinalEnergyCooling=MonthlyValues<EnergyKWh>.Zero,
                UsefulHeatingAirRenewal=MonthlyValues<EnergyKWh>.Zero,UsefulCoolingAirRenewal=MonthlyValues<EnergyKWh>.Zero,
                UsefulHeatingConditioning=MonthlyValues<EnergyKWh>.Zero,UsefulCoolingConditioning=MonthlyValues<EnergyKWh>.Zero,
                UsefulHumidification=MonthlyValues<EnergyKWh>.Zero,AirHeatingDemandCorrection=MonthlyValues<EnergyKWh>.Zero,SourceInputsClosed=false,
                CoverageNote=z.CoverageNote+"; common fan candidate only, branch final-energy and air-treatment posting disabled."}).ToArray()};
    }
}
