using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.BuildingIntegration;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>EN 15316-2:2017 Clause 6.4 selected heating monthly/yearly numerical path.
/// Research normative PERFORMANCE projection ONLY; not physical C.4 output, H5056 losses,
/// or additional purchased energy. User-supplied v0.8 Python package is the reference.
/// No default Annex B data or missing monthly temperature values are fabricated.</summary>
public static class En15316Part2MonthlyHeatingRuntime
{
    public const string Method = "EN15316-2:2017-6.4-HEATING-4B1";
    public const string Boundary = "NORMATIVE_PERFORMANCE_SEPARATE_FROM_STAGE3C_PHYSICAL_AND_H5056_FINAL_ENERGY";
    static readonly string[] Keys = { "str", "ctr", "emb", "rad", "im_ctr", "im_emit", "hydr", "aut" };
    static double Numeric(string value, string context)
    {
        if(!double.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out var x)||!double.IsFinite(x))
            throw new InvalidOperationException("EN15316-2-4B1-001: invalid finite invariant numeric value: "+context);
        return x;
    }
    public sealed record Components(double StratificationK,double ControlK,double EmbeddedK,double RadiationK,
        double IntermittentControlK,double IntermittentEmitterK,double HydraulicK,double AutomationK)
    {
        public double IntermittentK => IntermittentControlK+IntermittentEmitterK;
        public double TotalK => StratificationK+ControlK+EmbeddedK+RadiationK+IntermittentK+HydraulicK+AutomationK;
        public double EmitterSystemK=>StratificationK+EmbeddedK+RadiationK+IntermittentEmitterK;
        public double ControlSystemK=>ControlK+IntermittentControlK+AutomationK;
    }
    public static Components ParseComponents(string declaration)
    {
        if(string.IsNullOrWhiteSpace(declaration))
            throw new InvalidOperationException("EN15316-2-4B1-002: all eight signed monthly variations must be explicitly declared.");
        var d=new Dictionary<string,double>(StringComparer.Ordinal);
        foreach(var entry in declaration.Split(';',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries))
        {
            var parts=entry.Split('=',StringSplitOptions.TrimEntries);
            if(parts.Length!=2||!Keys.Contains(parts[0],StringComparer.Ordinal)||
                !d.TryAdd(parts[0],Numeric(parts[1],parts[0])))
                throw new InvalidOperationException("EN15316-2-4B1-003: unsupported, duplicated or malformed temperature component.");
        }
        if(d.Count!=8)throw new InvalidOperationException("EN15316-2-4B1-002: all eight signed monthly variations must be explicitly declared.");
        foreach(var (key,v) in d)
        {
            var low=key=="hydr"?0d:-5d;var high=key=="hydr"?1d:5d;
            if(v<low||v>high)throw new InvalidOperationException("EN15316-2-4B1-005: outside declared component domain: "+key);
        }
        var c=new Components(d["str"],d["ctr"],d["emb"],d["rad"],d["im_ctr"],d["im_emit"],d["hydr"],d["aut"]);
        if(c.TotalK< -5||c.TotalK>40)
            throw new InvalidOperationException("EN15316-2-4B1-006: total temperature variation outside -5..40 K.");
        if(Math.Abs(c.TotalK-(c.EmitterSystemK+c.ControlSystemK+c.HydraulicK))>1e-11)
            throw new InvalidOperationException("EN15316-2-4B1-007: Clause 6.4 Eq (2)/(5) decomposition mismatch.");
        return c;
    }
    public sealed record PeriodInput(string ZoneId,int Month,double UsefulHeatingOutputKwh,
        double InitialIndoorHeatingTemperatureC,double MeanOutdoorTemperatureC,
        string UsefulOutputSource,string IndoorSource,string OutdoorSource);
    public sealed record MonthResult(string ZoneId,int Month,double UsefulOutputKwh,double TotalVariationK,
        double EquivalentIndoorTemperatureC,double CombinedOutdoorTemperatureC,
        double AdditionalNormativeEmissionRequirementKwh,double NormativeEmissionInputKwh,
        double EmitterSystemVariationK,double ControlSystemVariationK,string Source);
    public sealed record ZoneResult(string ZoneId,IReadOnlyList<MonthResult> Months,
        double AnnualUsefulOutputKwh,double AnnualAdditionalRequirementKwh,
        double AnnualNormativeEmissionInputKwh,double? AnnualExpenditureFactor,string Source);
    public sealed record Projection(string Method,string Boundary,IReadOnlyList<ZoneResult> Zones,
        double AnnualUsefulOutputKwh,double AnnualAdditionalRequirementKwh,
        double AnnualNormativeEmissionInputKwh,double? AnnualExpenditureFactor,
        string Status,IReadOnlyList<string> Diagnostics)
    {
        /// <summary>Number of unique zones in the frozen executable normative scope.</summary>
        public int DeclaredZoneCount { get; init; }
        /// <summary>Only these zone totals are numerically known; partial totals are not annual building totals.</summary>
        public int CalculatedZoneCount { get; init; }
        public bool CompleteZoneCoverage => DeclaredZoneCount>0 && DeclaredZoneCount==CalculatedZoneCount && Diagnostics.Count==0;
        /// <summary>Exclusive EN15316-2-owned devices only. This is research electricity,
        /// NEVER H5056/H5050 purchased energy or an additive physical heating loss.</summary>
        public IReadOnlyList<En15316Part2AuxiliaryRuntime.AuxiliarySystemResult> AuxiliaryDevices { get; init; }
            = Array.Empty<En15316Part2AuxiliaryRuntime.AuxiliarySystemResult>();
        public int DeclaredAuxiliaryDeviceCount { get; init; }
        public int CalculatedAuxiliaryDeviceCount => AuxiliaryDevices.Count;
        public bool CompleteAuxiliaryCoverage => DeclaredAuxiliaryDeviceCount==CalculatedAuxiliaryDeviceCount;
        public double? AnnualAuxiliaryElectricityKwh => CompleteAuxiliaryCoverage
            ? AuxiliaryDevices.Sum(a=>a.AnnualEnergyKwh) : null;
        public string AuxiliaryEnergyBoundary => "EN15316_2_RESEARCH_ONLY_NOT_H505X_OR_STAGE3C_ENERGY";
    }

    /// <summary>Only this typed method executes the selected Clause 6.4 heating equations.
    /// All three dynamic period fields and their independent provenance are mandatory.</summary>
    public static MonthResult Compute(EawFrozenEn15316Part2Emission snapshot,PeriodInput input)
    {
        ArgumentNullException.ThrowIfNull(snapshot);ArgumentNullException.ThrowIfNull(input);
        if(snapshot.ExecutionMode!="HEATING_MONTHLY"||snapshot.Service!="HEATING"||snapshot.Method!="MONTHLY_YEARLY"||
            !snapshot.ZoneHeights.Any(z=>z.ZoneId==input.ZoneId))
            throw new InvalidOperationException("EN15316-2-4B1-010: heating monthly method and assigned zone required.");
        if(snapshot.MonthlyHeatingNumericReadiness!="EIGHT_VARIATIONS_FROZEN_REQUIRES_DYNAMIC_MONTHLY_INPUTS")
            throw new InvalidOperationException("EN15316-2-4B1-011: frozen monthly heating components and provenance unavailable.");
        if(input.Month is <1 or >12)throw new InvalidOperationException("EN15316-2-4B1-012: month must be 1..12.");
        if(string.IsNullOrWhiteSpace(input.UsefulOutputSource)||string.IsNullOrWhiteSpace(input.IndoorSource)||
            string.IsNullOrWhiteSpace(input.OutdoorSource))
            throw new InvalidOperationException("EN15316-2-4B1-013: all dynamic sources must be independently identified.");
        var q=input.UsefulHeatingOutputKwh;
        var ti=input.InitialIndoorHeatingTemperatureC;
        var te=input.MeanOutdoorTemperatureC;
        if(!double.IsFinite(q)||q<0||!double.IsFinite(ti)||ti<0||ti>50||!double.IsFinite(te))
            throw new InvalidOperationException("EN15316-2-4B1-014: finite useful heating energy, indoor [0,50] and outdoor temperature required.");
        var c=ParseComponents(snapshot.MonthlyHeatingComponentsK);
        if(snapshot.DeclaredTemperatureVariationK is { } v && Math.Abs(c.TotalK-v)>1e-9*Math.Max(1,Math.Abs(v)))
            throw new InvalidOperationException("EN15316-2-4B1-004: frozen total variation mismatch.");
        var equivalent=ti+c.TotalK; // Eq (1a)
        var denominator=equivalent-te; // Eq (9a) theta_e,comb = mean outdoor temperature
        // Eq (8) denominator is singular at balance point. In a heating-only performance model
        // negative temperature driving force is not silently treated as a valid extra heat loss.
        // With no heating output there is no emission service for this month. Do not
        // demand a fictitious positive heating gradient for a summer month; Eq (8)
        // is inactive, and its zero numerator must not be treated as physical heat.
        if(q>0 && (!double.IsFinite(denominator)||denominator<=0))
            throw new InvalidOperationException("EN15316-2-4B1-015: positive heating load with nonpositive temperature driving force.");
        var extra=q==0 ? 0 : q*c.TotalK/denominator; // Eq (8) only while heating is active
        var nominal=q+extra;
        if(!double.IsFinite(extra)||!double.IsFinite(nominal)||nominal< -1e-9)
            throw new InvalidOperationException("EN15316-2-4B1-016: invalid normative heating energy balance.");
        return new MonthResult(input.ZoneId,input.Month,q,c.TotalK,equivalent,te,extra,nominal,
            c.EmitterSystemK,c.ControlSystemK,snapshot.AuthorityReference+" / "+snapshot.VariationSourceReference);
    }

    public static ZoneResult CalculateYear(EawFrozenEn15316Part2Emission snapshot,IReadOnlyList<PeriodInput> periods)
    {
        ArgumentNullException.ThrowIfNull(periods);
        if(periods.Count!=12||!periods.Select(p=>p.Month).OrderBy(x=>x).SequenceEqual(Enumerable.Range(1,12))||
            periods.Select(p=>p.ZoneId).Distinct(StringComparer.Ordinal).Count()!=1)
            throw new InvalidOperationException("EN15316-2-4B1-020: exactly twelve distinct months for one zone required.");
        var months=periods.OrderBy(p=>p.Month).Select(p=>Compute(snapshot,p)).ToArray();
        var output=months.Sum(m=>m.UsefulOutputKwh);var loss=months.Sum(m=>m.AdditionalNormativeEmissionRequirementKwh);
        var inp=months.Sum(m=>m.NormativeEmissionInputKwh);
        if(Math.Abs(output+loss-inp)>1e-9*Math.Max(1,Math.Abs(inp)))
            throw new InvalidOperationException("EN15316-2-4B1-021: yearly monthly-sum energy consistency failed.");
        return new ZoneResult(periods[0].ZoneId,Array.AsReadOnly(months),output,loss,inp,
            output>0?(output+loss)/output:null,snapshot.AuthorityReference);
    }

    /// <summary>Post-solve Calculate seam for a full EPW year and constant profile heating
    /// set point; does not infer indoor temperatures from building geometry or use energy ratios.
    /// Unavailable complete weather/provenance returns explicit unresolved, not zero kWh.</summary>
    public static Projection? TryFromCalculate(EawModel model,EpbThermalBalanceResult thermal)
    {
        if(model.Systems is not { } systems || thermal.Method!=EpbThermalBalanceMethod.Monthly)return null;
        var active=systems.Heating.Where(h=>h.Data?.Emission?.FrozenEn15316Part2Emission is
            { Service:"HEATING",Method:"MONTHLY_YEARLY",ExecutionMode:"HEATING_MONTHLY" }).ToArray();
        if(active.Length==0)return null;
        Projection Unresolved(string cause) => new(Method,Boundary,Array.Empty<ZoneResult>(),0,0,0,null,
            "UNRESOLVED_NO_NORMATIVE_ENERGY_COMPUTED",new[]{cause})
            {DeclaredZoneCount=active.Sum(x=>x.Data!.Emission!.FrozenEn15316Part2Emission!.ZoneHeights.Count)};
        var resolved=model.ResolvedEpbModel;
        if(resolved is null)
        {
            // Native AT monthly already materializes BOTH reference and site B8110-5 series.
            // Reuse exactly the selected native model basis; do not approximate AT temperatures
            // from EPW or substitute a site series for a reference calculation.
            try{return FromNativeAtMonthly(model,thermal,active);}
            catch(InvalidOperationException ex){return Unresolved(ex.Message);}
            catch(ArgumentException ex){return Unresolved("EN2-4B2-NATIVE-SOURCE: "+ex.Message);}
            catch(KeyNotFoundException ex){return Unresolved("EN2-4B2-NATIVE-SOURCE: "+ex.Message);}
            catch(System.IO.InvalidDataException ex){return Unresolved("EN2-4B2-NATIVE-SOURCE: "+ex.Message);}
        }
        var samples=resolved.Climate.Samples;
        if(samples.Count is not (8760 or 8784) || samples.Any(x=>!double.IsFinite(x.DryBulbTemperatureC)))
            return Unresolved("EN15316-2-4B1: a fully finite source-owned 8760/8784-hour weather year is required.");
        var outdoor=new Dictionary<int,double>();
        var group=samples.GroupBy(x=>x.Timestamp.Month).ToDictionary(x=>x.Key,x=>x.ToArray());
        if(group.Count!=12)return Unresolved("EN15316-2-4B1: cannot establish twelve complete calendar months from climate timestamps.");
        for(var month=1;month<=12;month++)
        {
            var days=DateTime.DaysInMonth(samples[0].Timestamp.Year,month);
            if(!group.TryGetValue(month,out var rows)||rows.Length!=days*24)
                return Unresolved("EN15316-2-4B1: ambiguous/non-complete EPW clock-month boundary: month "+month);
            outdoor[month]=rows.Average(x=>x.DryBulbTemperatureC);
        }
        var inputs=new Dictionary<string,IReadOnlyList<PeriodInput>>(StringComparer.Ordinal);
        foreach(var sys in active)
            foreach(var zh in sys.Data!.Emission!.FrozenEn15316Part2Emission!.ZoneHeights)
            {
                if(!resolved.UseByZoneId.TryGetValue(zh.ZoneId,out var use)||
                    !double.IsFinite(use.HeatingSetpointCelsius)||use.HeatingSetpointCelsius<0||use.HeatingSetpointCelsius>50||
                    string.IsNullOrWhiteSpace(use.Source))continue;
                var zone=thermal.Zones.SingleOrDefault(z=>z.ZoneId==zh.ZoneId);
                if(zone is null)continue;
                inputs[zh.ZoneId]=Array.AsReadOnly(zone.Months.OrderBy(m=>m.Month).Select(m=>new PeriodInput(
                    zh.ZoneId,m.Month,m.HeatingNeedKilowattHours,use.HeatingSetpointCelsius,outdoor[m.Month],
                    "M2:"+thermal.MethodOwner,"USE:"+use.Source,"CLIMATE:"+resolved.Climate.Id+":"+monthLabel(m.Month))).ToArray());
            }
        try{return CalculateAll(systems,thermal,inputs);}
        catch(InvalidOperationException ex){return Unresolved(ex.Message);}
        static string monthLabel(int m)=>m.ToString("D2",CultureInfo.InvariantCulture);
    }

    /// <summary>Native Austrian monthly climate owner and effective zone profile seam.
    /// No duplicate climate calculation, no hard-coded indoor setpoint, no site/reference swap.
    /// Profile overrides are applied by the same EawUseZone.ResolveUsageProfile used in B8110.
    /// Source-provenance is recorded independently for each field and month.</summary>
    public static Projection FromNativeAtMonthly(EawModel model,EpbThermalBalanceResult thermal,
        IReadOnlyList<EawHeatingSystem> active)
    {
        if(model.AuthoringRoute!="AT_NORMATIVE" || model.ClimateContext is not { } climateContext ||
            climateContext.Mode!=EawClimateModeKind.AtNormative || model.CoreProject is not { } project)
            throw new InvalidOperationException("EN2-4B2-NATIVE-001: exact native AT authoring, CoreProject and climate context required.");
        if(!climateContext.HasNormativeComparisonPair)
            throw new InvalidOperationException("EN2-4B2-NATIVE-002: BOTH site/reference B8110 climate series required for source-preserving selection.");
        var climate=model.ClimateBasis switch {
            ClimateBasis.Site=>climateContext.SiteMonthlyAt2025,
            ClimateBasis.Reference=>climateContext.ReferenceMonthlyAt2025,
            _=>null };
        if(climate is null||climate.Basis!=model.ClimateBasis)
            throw new InvalidOperationException("EN2-4B2-NATIVE-003: climate basis does not match selected B8110 monthly dataset.");
        var values=climate.MonthlyOutdoorTemperatureCelsius.ToArray();
        if(values.Length!=12||values.Any(x=>!double.IsFinite(x)))
            throw new InvalidOperationException("EN2-4B2-NATIVE-004: exact twelve monthly outdoor temperatures missing.");
        if(string.IsNullOrWhiteSpace(climate.Provenance.PackageRelease)||climate.Provenance.DatasetIds.Count==0)
            throw new InvalidOperationException("EN2-4B2-NATIVE-005: B8110 climate source provenance missing.");
        var repo=new At2025ClimateDataRepository();
        var profiles=new At2025UsageProfileService(repo);
        var inputs=new Dictionary<string,IReadOnlyList<PeriodInput>>(StringComparer.Ordinal);
        foreach(var zh in active.SelectMany(s=>s.Data!.Emission!.FrozenEn15316Part2Emission!.ZoneHeights))
        {
            var use=project.UseZones.SingleOrDefault(u=>u.Id.Value==zh.ZoneId);
            var thermalZone=thermal.Zones.SingleOrDefault(z=>z.ZoneId==zh.ZoneId);
            if(use is null||thermalZone is null)continue;
            var profile=use.ResolveUsageProfile(profiles); // includes project profile overrides
            var theta=profile.HeatingSetpointCelsius;
            if(!double.IsFinite(theta)||theta<0||theta>50 || string.IsNullOrWhiteSpace(profile.DatasetId.Value))
                throw new InvalidOperationException("EN2-4B2-NATIVE-006: sourced effective zone heating setpoint invalid: "+zh.ZoneId);
            inputs.Add(zh.ZoneId,Array.AsReadOnly(thermalZone.Months.OrderBy(m=>m.Month).Select(m=>
                new PeriodInput(zh.ZoneId,m.Month,m.HeatingNeedKilowattHours,theta,values[m.Month-1],
                    "NATIVE_AT_M2:"+thermal.MethodOwner+"/"+zh.ZoneId,
                    "B8110-5_EFFECTIVE_PROFILE:"+profile.Id.Value+"/"+profile.DatasetId.Value+
                        (use.ProfileOverrides is null?"":"/PROJECT_PROFILE_OVERRIDES"),
                    "B8110-5_"+model.ClimateBasis+":"+climate.Provenance.PackageRelease+
                        "/"+string.Join(",",climate.Provenance.DatasetIds.Select(x=>x.Value))+
                        "/MONTH:"+m.Month.ToString("D2",CultureInfo.InvariantCulture))).ToArray()));
        }
        return CalculateAll(model.Systems!,thermal,inputs);
    }

    public static Projection CalculateAll(EawBuildingSystems systems,EpbThermalBalanceResult thermal,
        IReadOnlyDictionary<string,IReadOnlyList<PeriodInput>> inputsByZone)
    {
        ArgumentNullException.ThrowIfNull(systems);ArgumentNullException.ThrowIfNull(thermal);ArgumentNullException.ThrowIfNull(inputsByZone);
        if(thermal.Method!=EpbThermalBalanceMethod.Monthly)
            throw new InvalidOperationException("EN15316-2-4B1-030: monthly M2 result required, hourly M2-2 is not substituted.");
        thermal.Validate();
        var normalized=thermal.Zones.ToDictionary(z=>z.ZoneId,StringComparer.Ordinal);
        if(inputsByZone.Keys.Except(normalized.Keys,StringComparer.Ordinal).Any())
            throw new InvalidOperationException("EN15316-2-4B1-031: dynamic period inputs outside M2 zone topology.");
        var output=new List<ZoneResult>();var diag=new List<string>();var visited=new HashSet<string>(StringComparer.Ordinal);
        var auxiliaries=new List<En15316Part2AuxiliaryRuntime.AuxiliarySystemResult>();
        var deviceIds=new HashSet<string>(StringComparer.Ordinal);
        int declaredAux=0;
        // A hardware device may not be claimed by different heating/cooling emission
        // contracts; we must not silently add duplicated electrical energy.
        foreach(var f in systems.Heating.Select(h=>h.Data?.Emission?.FrozenEn15316Part2Emission)
            .Concat(systems.Cooling.Select(c=>c.Data?.FrozenEn15316Part2Emission)).OfType<EawFrozenEn15316Part2Emission>())
        {
            if(!string.IsNullOrWhiteSpace(f.AuxiliaryDeviceId) && !deviceIds.Add(f.AuxiliaryDeviceId))
                throw new InvalidOperationException("EN2-4B3-AUX-027: duplicated emission auxiliary device ID across heating/cooling systems: "+f.AuxiliaryDeviceId);
        }
        foreach(var system in systems.Heating)
        {
            if(system.Data?.Emission?.FrozenEn15316Part2Emission is not { } frozen)continue;
            if(frozen.ExecutionMode!="HEATING_MONTHLY"||frozen.Service!="HEATING"||frozen.Method!="MONTHLY_YEARLY")continue;
            foreach(var zone in frozen.ZoneHeights)
            {
                if(!visited.Add(zone.ZoneId))throw new InvalidOperationException("EN15316-2-4B1-032: duplicate heating EN2 owner: "+zone.ZoneId);
                if(!normalized.TryGetValue(zone.ZoneId,out var thermalZone))
                    throw new InvalidOperationException("EN15316-2-4B1-033: heating EN2 frozen zone absent from monthly M2: "+zone.ZoneId);
                if(!inputsByZone.TryGetValue(zone.ZoneId,out var inputs))
                {diag.Add("UNRESOLVED: "+zone.ZoneId+" has no fully sourced monthly indoor/outdoor temperature series.");continue;}
                if(inputs.Count!=12 || inputs.Any((p)=>p.ZoneId!=zone.ZoneId))
                    throw new InvalidOperationException("EN15316-2-4B1-034: invalid per-zone input period topology.");
                foreach(var p in inputs)
                {
                    var monthly=thermalZone.Months.Single(m=>m.Month==p.Month);
                    if(Math.Abs(monthly.HeatingNeedKilowattHours-p.UsefulHeatingOutputKwh)>1e-8*Math.Max(1,monthly.HeatingNeedKilowattHours))
                        throw new InvalidOperationException("EN15316-2-4B1-035: useful heating output must match actual M2 month exactly.");
                }
                output.Add(CalculateYear(frozen,inputs));
            }
            if(frozen.AuxiliaryOwnership=="EN15316_2")
            {
                declaredAux++;
                if(frozen.Auxiliary is null)
                    diag.Add("UNRESOLVED_AUXILIARY: "+frozen.AuxiliaryDeviceId+" lacks explicitly sourced B.13/B.14/PRODUCT fan power and twelve monthly running hours.");
                else
                {
                    if(frozen.Auxiliary.DeviceId!=frozen.AuxiliaryDeviceId)
                        throw new InvalidOperationException("EN2-4B3-AUX-028: frozen auxiliary owner/device mismatch");
                    auxiliaries.Add(global::IVANCALC.Eaw.Grasshopper.Runtime.Emission.En15316EmissionAuxiliaryEnergyModel.Compute(frozen.Auxiliary));
                }
            }
        }
        var annual=output.Sum(x=>x.AnnualUsefulOutputKwh);
        var lossSum=output.Sum(x=>x.AnnualAdditionalRequirementKwh);
        var normative=output.Sum(x=>x.AnnualNormativeEmissionInputKwh);
        var status=visited.Count==0?"NOT_APPLICABLE_NO_EXECUTABLE_HEATING_SCOPE":
            diag.Count==0?"NORMATIVE_HEATING_RESEARCH_ONLY":
            output.Count<visited.Count?"PARTIAL_UNRESOLVED_MISSING_DYNAMIC_INPUTS":
            "THERMAL_HEATING_ONLY_UNRESOLVED_AUXILIARIES";
        return new Projection(Method,Boundary,Array.AsReadOnly(output.ToArray()),annual,lossSum,normative,
            annual>0?normative/annual:null,status,Array.AsReadOnly(diag.ToArray()))
            {DeclaredZoneCount=visited.Count,CalculatedZoneCount=output.Count,
                DeclaredAuxiliaryDeviceCount=declaredAux,AuxiliaryDevices=Array.AsReadOnly(auxiliaries.ToArray())};
    }
}
