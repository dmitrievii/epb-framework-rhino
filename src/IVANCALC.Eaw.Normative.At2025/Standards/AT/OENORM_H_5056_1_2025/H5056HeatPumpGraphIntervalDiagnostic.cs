using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Normative.At2025.Climate;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Opt-in national diagnostic. No postings to the physical or statutory ledgers.</summary>
public static class H5056HeatPumpGraphIntervalDiagnostic
{
    public const string Profile = "E5D4C2-EXPLICIT-HEATING-MEMBERSHIP-INTERVAL-GRAPH-DIAGNOSTIC-v1";
    private const EawTechnicalService H = EawTechnicalService.SpaceHeating;
    private const EawTechnicalService W = EawTechnicalService.DomesticHotWater;
    public enum Mode { Monovalent, Alternative, Parallel }
    public sealed record EmitterEvidence(string EmissionId, bool LargeArea, double Exponent, string SourceId);
    public sealed record CircuitControl(string CircuitId, bool Sliding, double IndoorCelsius,
        double HeatingLimitCelsius, double DesignOutdoorCelsius, string SourceId);
    public sealed record Equipment(string GeneratorId, string CircuitId, string[] EmissionIds,
        string? BufferId, double BufferLitres, bool LargeArea, double Exponent, double DesignSupplyCelsius,
        double NominalKilowatts, double? MaxSupplyCelsius, string? BackupGeneratorId, double? BackupKilowatts,
        double? BackupMaxSupplyCelsius, Mode Mode, double? BivalenceCelsius, bool SharedDhw, bool Sliding,
        double IndoorCelsius, double HeatingLimitCelsius, double DesignOutdoorCelsius,
        double? DhwMaxSupplyCelsius, string GraphSourceId, string CircuitControlSourceId, IReadOnlyList<string> EmitterEvidenceSourceIds);
    public sealed record TemperatureClass(int Celsius, int HeatingDays, int MonthHours, double ClassDegreeDays);
    public sealed record MonthClasses(int CalendarDays, int HeatingDays, int MonthHours, double ActualDegreeDays,
        double ClassDegreeDays, IReadOnlyList<TemperatureClass> Classes);
    public sealed record Interval(int Celsius, double HeatingHours, int MonthHours, double HeatingSinkCelsius,
        double HpHeatingKWh, double BackupHeatingKWh, double DhwKWh, double HpHeatingCapacityKW,
        double HpDhwCapacityKW, double HeatingFullPowerHours, double DhwFullPowerHours,
        double BackupRequiredKW, double? HeatingCop, double? DhwCop, double? DriveKWh,
        double? EnvironmentalKWh, bool Adequate, string Finding);
    public sealed record Result(string ProfileId, bool EquipmentAdequate, bool StatutoryAdmitted,
        double RequestedHeatingKWh, double RequestedDhwKWh, double HpHeatingKWh, double BackupHeatingKWh,
        double? DriveKWh, double? EnvironmentalKWh, IReadOnlyList<Interval> Intervals);

    /// <summary>Uses actual daily membership and independent hourly class counts. No fractional day redistribution.
    /// Integer bins use the existing nearest-integer, midpoint-away convention (a declared edge policy).</summary>
    public static IReadOnlyList<bool> WholeMonthMembership(int calendarDays, double heatingDays)
    {
        if (calendarDays is <28 or >31 || (heatingDays!=0 && heatingDays!=calendarDays))
            throw Fail("CLIMATE", "A fractional/partial heating month requires explicit daily membership; no proportional spreading.");
        return Enumerable.Repeat(heatingDays>0,calendarDays).ToArray();
    }

    /// <summary>Uses the existing Annex-C materializer and the already resolved whole-month heating-period receipt.
    /// This adapter does not adjudicate reference/site climate or the H5050 month-state interpretation.</summary>
    public static MonthClasses BuildAnnexCMonth(B8110_5SemiSyntheticTemperatureMonth climate,
        H5056HeatingPeriodMonthResult period, double indoorCelsius)
    {
        if (climate.MonthNumber!=period.MonthNumber || climate.CalendarDays!=period.CalendarDays ||
            climate.DailyMeanOutdoorTemperatureCelsius.Count!=period.CalendarDays || period.HeatingDays is not double days ||
            Math.Abs(climate.MonthlyMeanOutdoorTemperatureCelsius-period.MonthlyMeanOutdoorTemperatureCelsius)>1e-9)
            throw Fail("CLIMATE","Climate and heating-period receipts do not match or heating-day state is unresolved.");
        if (period.DailyMeanOutdoorTemperatureCelsius is { } existing &&
            (existing.Count!=period.CalendarDays || existing.Zip(climate.DailyMeanOutdoorTemperatureCelsius).Any(p=>Math.Abs(p.First-p.Second)>1e-9)))
            throw Fail("CLIMATE","Daily temperature receipts disagree.");
        var hourly=climate.DailyMeanOutdoorTemperatureCelsius.Select(t=>(IReadOnlyList<double>)Enumerable.Range(1,24)
            .Select(h=>B8110_5SemiSyntheticTemperatureCalculator.HourlyMeanOutdoorTemperatureCelsius(t,climate.DailyAmplitudeKelvin,h)).ToArray()).ToArray();
        return BuildClasses(hourly,WholeMonthMembership(period.CalendarDays,days),indoorCelsius);
    }

    public static MonthClasses BuildClasses(IReadOnlyList<IReadOnlyList<double>> hourlyDays,
        IReadOnlyList<bool> heatingMembership, double indoorCelsius)
    {
        ArgumentNullException.ThrowIfNull(hourlyDays); ArgumentNullException.ThrowIfNull(heatingMembership);
        Finite(indoorCelsius);
        if (hourlyDays.Count is < 28 or > 31 || heatingMembership.Count != hourlyDays.Count)
            throw Fail("CLIMATE", "A complete calendar month and one explicit heating-membership flag per day are required.");
        var daily = new Dictionary<int,int>(); var hourly = new Dictionary<int,int>(); double actualHgt = 0;
        for (int d=0; d<hourlyDays.Count; d++)
        {
            var values=hourlyDays[d];
            if (values.Count != 24) throw Fail("CLIMATE", "Every day must have 24 temperatures (standard time).");
            foreach (double t in values) { Finite(t); var k=Bin(t); hourly[k]=hourly.GetValueOrDefault(k)+1; }
            if (!heatingMembership[d]) continue;
            var mean=values.Average(); var bin=Bin(mean);
            if (mean > indoorCelsius || bin > indoorCelsius) throw Fail("HGT", "Heating-day mean/class exceeds setpoint; signed HGT interpretation unresolved.");
            actualHgt += indoorCelsius-mean; daily[bin]=daily.GetValueOrDefault(bin)+1;
        }
        var classes=daily.Keys.Union(hourly.Keys).Order().Select(k=>new TemperatureClass(k,daily.GetValueOrDefault(k),hourly.GetValueOrDefault(k),
            daily.GetValueOrDefault(k)==0?0:(indoorCelsius-k)*daily[k])).ToArray();
        return new(hourlyDays.Count, heatingMembership.Count(x=>x), hourlyDays.Count*24, actualHgt,classes.Sum(x=>x.ClassDegreeDays),classes);
    }

    /// <summary>Resolve exactly one hydronic circuit and homogeneous emitter evidence. No plant-level storage inference.
    /// A buffer is counted only on an explicit HP-to-buffer-to-circuit path; bypass, shared charging and ambiguous layouts HOLD.</summary>
    public static Equipment ResolveEquipment(EawTechnicalSystemModel model, string generatorId,
        IReadOnlyList<EmitterEvidence> emitters, CircuitControl control, bool sharedDhw)
    {
        var resolved=EawTechnicalSystemTopologyResolver.Resolve(model);
        if (!resolved.IsCalculationReady) throw Fail("GRAPH", "Canonical topology is not calculation-ready.");
        var paths=resolved.Paths.Where(x=>x.Service==H && x.GeneratorUnitIds.Contains(generatorId)).ToArray();
        if (paths.Length==0 || paths.Any(x=>!x.IsComplete || x.CircuitIds.Count!=1 || x.PlantIds.Count!=1)) throw Fail("GRAPH", "Expected complete hydronic heating paths.");
        var circuitIds=paths.SelectMany(x=>x.CircuitIds).Distinct().ToArray();
        var plants=paths.SelectMany(x=>x.PlantIds).Distinct().ToArray();
        if (circuitIds.Length!=1 || plants.Length!=1 || control.CircuitId!=circuitIds[0] || string.IsNullOrWhiteSpace(control.SourceId)) throw Fail("GRAPH", "Multiple circuits/plants or mismatched circuit-control ownership.");
        var circuit=model.Circuits.Single(x=>x.Id==circuitIds[0]);
        if (circuit.Medium!=EawTransferMedium.Water || circuit.DesignSupplyTemperatureCelsius is not double design || !double.IsFinite(design) || design<=control.IndoorCelsius) throw Fail("FLOW", "Explicit hydronic design supply temperature required.");
        Finite(control.IndoorCelsius); Finite(control.HeatingLimitCelsius); Finite(control.DesignOutdoorCelsius);
        if (control.Sliding && control.HeatingLimitCelsius<=control.DesignOutdoorCelsius) throw Fail("FLOW", "Heating limit must exceed design outdoor temperature.");
        var ids=paths.Select(x=>x.EmissionId).Distinct().Order().ToArray();
        var evidence=ids.Select(id=>emitters.SingleOrDefault(x=>x.EmissionId==id) ?? throw Fail("EMITTER", $"Missing explicit evidence for {id}.")).ToArray();
        if (evidence.Any(x=>!double.IsFinite(x.Exponent)||x.Exponent<=0||string.IsNullOrWhiteSpace(x.SourceId)) || evidence.Any(x=>x.LargeArea!=evidence[0].LargeArea || x.Exponent!=evidence[0].Exponent)) throw Fail("EMITTER", "Mixed or unresolved emitter characteristics require separate circuit allocation.");
        foreach(var item in evidence)
        {
            var technology=model.Emissions.Single(x=>x.Id==item.EmissionId).TechnologyId;
            if ((technology=="AT.H5056.EMISSION.SURFACEHEATING"&&!item.LargeArea) ||
                (technology=="AT.H5056.EMISSION.RADIATORORINDIVIDUALHEATER"&&item.LargeArea))
                throw Fail("EMITTER","Explicit emitter evidence conflicts with known graph technology.");
        }
        var generator=model.GeneratorUnits.Single(x=>x.Id==generatorId);
        if (generator.TechnologyId.Split('.').Last().ToUpperInvariant() is not ("HEAT_PUMP" or "HEATPUMP")) throw Fail("GRAPH", "Selected generator is not explicitly identified as heat pump by its technology ID.");
        var hc=Capability(generator,H); var nominal=Power(hc);
        var plant=model.Plants.Single(x=>x.Id==plants[0]);
        double? dhwMax=null;
        if (sharedDhw)
        {
            var wc=Capability(generator,W);
            if (Math.Abs(Power(wc)-nominal)>1e-9) throw Fail("DHW","Separate DHW nameplate power needs a resolved rating basis for the shared compressor.");
            dhwMax=wc.MaximumSupplyTemperatureCelsius;
            var dhwDestinations=model.StorageUnits.Where(s=>plant.StorageUnitIds.Contains(s.Id)&&s.Services==W).ToArray();
            var links=model.Connections.Where(x=>(x.Services&W)!=0 && x.FromPortId==wc.OutputPortId && dhwDestinations.Any(s=>s.Ports.Any(p=>p.Id==x.ToPortId&&p.Role==EawEnergyPortRole.StorageCharge))).ToArray();
            if (links.Length!=1) throw Fail("DHW", "Shared DHW requires one explicit connection to dedicated DHW storage in the same plant.");
            if (model.Connections.Any(x=>(x.Services&W)!=0 && x.ToPortId==links[0].ToPortId&&x.FromPortId!=wc.OutputPortId)) throw Fail("DHW","Shared charging of DHW storage requires separate service allocation.");
        }
        var allGenerators=paths.SelectMany(x=>x.GeneratorUnitIds).Distinct().ToArray();
        if (paths.Any(x=>!x.GeneratorUnitIds.ToHashSet().SetEquals(allGenerators))) throw Fail("GRAPH", "Branches do not share the same generation set.");
        var mode=Mode.Monovalent; double? bp=null; string? backup=null; double? backupPower=null; double? backupMax=null;
        if (allGenerators.Length!=1)
        {
            if (allGenerators.Length!=2 || plant.DispatchPolicyId is null) throw Fail("BIVALENCE", "Exactly two connected generators and an explicit bivalence policy required.");
            var policy=model.DispatchPolicies.Single(x=>x.Id==plant.DispatchPolicyId);
            mode=policy.Mode switch { EawDispatchMode.BivalentAlternative=>Mode.Alternative,EawDispatchMode.BivalentParallel=>Mode.Parallel,_=>throw Fail("BIVALENCE","Unsupported dispatch policy.")};
            var priorities=policy.GeneratorPriorities.Where(x=>(x.Services&H)!=0).OrderBy(x=>x.Priority).ToArray();
            if (priorities.Length!=2 || priorities[0].GeneratorUnitId!=generatorId || priorities[1].Priority<=priorities[0].Priority || !allGenerators.Contains(priorities[1].GeneratorUnitId)) throw Fail("BIVALENCE","HP must be explicit first-priority generator and backup second.");
            var constraint=policy.Constraints.SingleOrDefault(x=>x.Kind==EawDispatchConstraintKind.BalancePointTemperature);
            bp=constraint?.Value;
            if (bp is not double b || !double.IsFinite(b)||b>=control.IndoorCelsius || constraint?.Unit is not ("°C" or "degC")) throw Fail("BIVALENCE","Explicit balance point in °C required.");
            backup=priorities[1].GeneratorUnitId;
            var bc=Capability(model.GeneratorUnits.Single(x=>x.Id==backup),H); backupPower=Power(bc); backupMax=bc.MaximumSupplyTemperatureCelsius;
        }
        var storageIds=paths.SelectMany(x=>x.StorageUnitIds).Distinct().ToArray();
        var plantHeatingStorage=plant.StorageUnitIds.Where(id=>(model.StorageUnits.Single(x=>x.Id==id).Services&H)!=0).ToArray();
        if (!storageIds.ToHashSet().SetEquals(plantHeatingStorage) || storageIds.Length>1) throw Fail("BUFFER","Heating storage routing/ownership unresolved or multiple buffers.");
        double volume=0; string? buffer=null;
        if (storageIds.Length==1)
        {
            buffer=storageIds[0]; var storage=model.StorageUnits.Single(x=>x.Id==buffer);
            if (storage.Services!=H || storage.VolumeLitres is not double v || !double.IsFinite(v)||v<=0) throw Fail("BUFFER","Dedicated heating buffer with declared volume required.");
            bool From(EawGeneratorUnit g,EawSystemConnection c)=>g.Ports.Any(p=>p.Id==c.FromPortId);
            var inputs=model.Connections.Where(c=>(c.Services&H)!=0 && storage.Ports.Any(p=>p.Id==c.ToPortId)).ToArray();
            var circuitInputs=model.Connections.Where(c=>(c.Services&H)!=0 && circuit.Ports.Any(p=>p.Id==c.ToPortId)).ToArray();
            if (inputs.Length!=1 || !From(generator,inputs[0]) || circuitInputs.Length!=1 || !storage.Ports.Any(p=>p.Id==circuitInputs[0].FromPortId) || mode!=Mode.Monovalent) throw Fail("BUFFER","Shared charging, bypass or bivalent buffer routing not adjudicated.");
            volume=v;
        }
        return new(generatorId,circuit.Id,ids,buffer,volume,evidence[0].LargeArea,evidence[0].Exponent,design,nominal,hc.MaximumSupplyTemperatureCelsius,backup,backupPower,backupMax,mode,bp,sharedDhw,control.Sliding,control.IndoorCelsius,control.HeatingLimitCelsius,control.DesignOutdoorCelsius,dhwMax,model.SourceId,control.SourceId,evidence.Select(x=>x.SourceId).ToArray());
    }

    public static double ResolveHeatingSink(Equipment e, int temperatureClass)
    {
        if (!e.Sliding) return e.DesignSupplyCelsius;
        var load=H5056NormativeEquationKernel.Eq5HeatingCircuitLoad(e.HeatingLimitCelsius,temperatureClass,e.DesignOutdoorCelsius);
        // No artificial clipping at design load. Substitution of class temperature into Eq.5 is a diagnostic interpretation.
        return H5056NormativeEquationKernel.Eq3Or4SlidingCircuitTemperature(load,e.Exponent,e.DesignSupplyCelsius,e.IndoorCelsius,e.IndoorCelsius);
    }

    /// <summary>Nonmodulating interval discriminator. Full-power hours expose infeasibility, with no unserved heat erased.
    /// Combined services use daily-class heating durations and hourly-class DHW durations: common denominator remains source-open.</summary>
    public static Result Calculate(Equipment e, MonthClasses month, double heatingKWh, double dhwKWh,
        double dailyHeatingHours, double dhwSinkCelsius, H5056HeatPumpSourceSinkFamily family, double quality)
    {
        Nonnegative(heatingKWh); Nonnegative(dhwKWh); Finite(dhwSinkCelsius);
        if (!double.IsFinite(dailyHeatingHours)||dailyHeatingHours<=0||dailyHeatingHours>24) throw Fail("RUNTIME","Heating hours must be in (0,24].");
        if (dhwKWh>0&&!e.SharedDhw) throw Fail("DHW","DHW is not owned by selected HP.");
        if (heatingKWh>0&&month.ClassDegreeDays<=0) throw Fail("HGT","Positive heat without allocatable class degree-days.");
        var rows=new List<Interval>();
        foreach (var c in month.Classes)
        {
            var requested=month.ClassDegreeDays>0?heatingKWh*c.ClassDegreeDays/month.ClassDegreeDays:0;
            var hp=requested;
            if (e.Mode==Mode.Alternative&&c.Celsius<e.BivalenceCelsius) hp=0;
            if (e.Mode==Mode.Parallel&&c.Celsius<e.BivalenceCelsius&&requested>0) hp=requested*(e.IndoorCelsius-e.BivalenceCelsius!.Value)/(e.IndoorCelsius-c.Celsius);
            var backup=requested-hp; var tw=dhwKWh*c.MonthHours/month.MonthHours;
            if (requested==0&&tw==0) continue;
            var heatHours=c.HeatingDays*dailyHeatingHours; var sink=ResolveHeatingSink(e,c.Celsius);
            var source=H5056HeatPumpTable45.SourceTemperatureCelsius(family,c.Celsius);
            double capH=0,capW=0,rtH=0,rtW=0,backupKW=backup>0?backup/heatHours:0;
            double? copH=null,copW=null,drive=null,env=null; var finding="PASS_DIAGNOSTIC";
            try
            {
                if (hp>0) { if (e.MaxSupplyCelsius is double max && sink>max) throw Fail("FLOW","Heating sink exceeds generator limit."); capH=H5056HeatPumpTable43.ThermalCapacityKilowatts(family,e.NominalKilowatts,sink,source); rtH=hp/capH; }
                if (tw>0) { if (e.DhwMaxSupplyCelsius is double max && dhwSinkCelsius>max) throw Fail("FLOW","DHW sink exceeds generator limit."); capW=H5056HeatPumpTable43.ThermalCapacityKilowatts(family,e.NominalKilowatts,dhwSinkCelsius,source); rtW=tw/capW; }
                if (backup>0 && (e.BackupKilowatts is not double p||backupKW>p+1e-10|| (e.BackupMaxSupplyCelsius is double bm&&sink>bm))) throw Fail("BACKUP","Backup thermal capacity/temperature inadequate.");
                if (hp>0 && rtH>=heatHours-1e-10) throw Fail("RUNTIME","Heating runtime exceeds or equals admitted duration.");
                if (e.SharedDhw && dhwKWh>0 && (c.MonthHours==0 || rtW>=c.MonthHours-1e-10||rtH+rtW>c.MonthHours+1e-10)) throw Fail("SHARED","Combined class runtime exceeds available hourly-class duration.");
                // A conservative common denominator only when DHW is part of this shared operating mode.
                var common=e.SharedDhw&&dhwKWh>0?(rtH+rtW)/c.MonthHours:0;
                double el=0;
                if (hp>0) { var en=H5056HeatPumpIntervalEquations.CalculateEnergy(hp,quality,sink,source,H5056HeatPumpIntervalEquations.Table44PartLoadFactor(e.LargeArea,e.SharedDhw&&dhwKWh>0?common:rtH/heatHours,e.BufferLitres,e.NominalKilowatts),1); copH=en.PartLoadCop; el+=en.DriveEnergyKilowattHours; }
                if (tw>0) { var en=H5056HeatPumpIntervalEquations.CalculateEnergy(tw,quality,dhwSinkCelsius,source,H5056HeatPumpIntervalEquations.Table44PartLoadFactor(e.LargeArea,common,e.BufferLitres,e.NominalKilowatts),1); copW=en.PartLoadCop; el+=en.DriveEnergyKilowattHours; }
                drive=el; env=hp+tw-el;
            }
            catch (InvalidOperationException ex) { finding=ex.Message; }
            rows.Add(new(c.Celsius,heatHours,c.MonthHours,sink,hp,backup,tw,capH,capW,rtH,rtW,backupKW,copH,copW,drive,env,drive.HasValue,finding));
        }
        var adequate=rows.All(x=>x.Adequate);
        return new(Profile,adequate,false,heatingKWh,dhwKWh,rows.Sum(x=>x.HpHeatingKWh),rows.Sum(x=>x.BackupHeatingKWh),adequate?rows.Sum(x=>x.DriveKWh!.Value):null,adequate?rows.Sum(x=>x.EnvironmentalKWh!.Value):null,rows);
    }
    private static EawGeneratorCapability Capability(EawGeneratorUnit g,EawTechnicalService service)=>g.Capabilities.SingleOrDefault(x=>(x.Services&service)!=0)??throw Fail("GRAPH",$"Missing {service} capability for {g.Id}.");
    private static double Power(EawGeneratorCapability c)=>c.NominalOutputKilowatts is double p&&double.IsFinite(p)&&p>0?p:throw Fail("GRAPH","Declared nominal output required.");
    private static int Bin(double t)=>checked((int)Math.Round(t,MidpointRounding.AwayFromZero));
    private static void Finite(double t) { if (!double.IsFinite(t)||t<=-273.15||t>200) throw Fail("INPUT","Temperature outside diagnostic input domain."); }
    private static void Nonnegative(double q) { if (!double.IsFinite(q)||q<0) throw Fail("INPUT","Nonnegative finite energy required."); }
    private static InvalidOperationException Fail(string code,string message)=>new($"EAW-H5056-C2-{code}: {message}");
}
