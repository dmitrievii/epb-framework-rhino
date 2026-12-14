using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

using IVANCALC.Eaw.Grasshopper.Runtime;
using PointResult = global::IVANCALC.Eaw.Grasshopper.Runtime.En15316Part42HeatPumpNumericalRuntime.PointResult;
using VerifiedBin = global::IVANCALC.Eaw.Grasshopper.Runtime.En15316Part42HeatPumpNumericalRuntime.VerifiedBin;
using SeriesResult = global::IVANCALC.Eaw.Grasshopper.Runtime.En15316Part42HeatPumpNumericalRuntime.SeriesResult;
using PlantResult = global::IVANCALC.Eaw.Grasshopper.Runtime.En15316Part42HeatPumpNumericalRuntime.PlantResult;
using Result = global::IVANCALC.Eaw.Grasshopper.Runtime.En15316Part42HeatPumpNumericalRuntime.Result;

namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

/// <summary>
/// EN 15316-4-2:2017 Clause 6 (Method A), Clause 7 (Method B) selected physically
/// closed compressor-only performance route: Eq (5),(6),(8),(9),(21),(22) and
/// Eq (56) when EXTERNALLY verified Method B bin weights exist. No executable
/// repair of source-open Eqs (17),(19),(28),(55),(58),(D.5). No H5056/H5050
/// electricity postings, extra dispatch, inferred source/sink temperatures,
/// cycling, standby, backup or generator losses. Product COP boundary is frozen.
/// </summary>
public static class En15316HeatPumpPerformanceCalculator
{
    public const string Boundary="EN15316_4_2_ELECTRIC_COMPRESSOR_ONLY; " +
        "generator auxiliary electricity separately owned; no standby/cycling/defrost/backup inference; " +
        "NO_H5056_H5050_ELECTRICITY_POSTING; no duplicate dispatch";






    private static void Require(bool ok,string code,string reason)
    {
        if(!ok)throw new InvalidOperationException($"EN4-6B2-{code}: {reason}");
    }
    private static bool Finite(double v)=>double.IsFinite(v);
    private static bool Nonnegative(double v)=>Finite(v)&&v>=0;

    /// <summary>Check a complete rectangular manufacturer temperature grid. Any
    /// interior operating point must have four surrounding source test points.</summary>
    public static void ValidateMap(EawEn15316Part42PerformanceMap map)
    {
        if(map is null || map.Points is not {Count:>=4})
            throw new InvalidOperationException("EN4-6B2-001: full-load rectangular performance map required");
        Require(map.CompressorElectricityBoundary=="COMPRESSOR_ELECTRICITY_ONLY", "002",
            "COP must exclude separately owned generator pumps/fans; EN14511 whole-device COP is not interchangeable");
        Require(!string.IsNullOrWhiteSpace(map.EvidenceReference),"003","traceable map evidence missing");
        Require(Finite(map.MinimumContinuousLoadFraction)&&map.MinimumContinuousLoadFraction>0 &&
            map.MinimumContinuousLoadFraction<1,"004","valid minimum continuous modulation required");
        Require(map.MinimumContinuousNetCopFactor is null ||
            (Finite(map.MinimumContinuousNetCopFactor.Value)&&map.MinimumContinuousNetCopFactor.Value>0),
            "005","measured or source-backed net COP factor must be positive");
        Require(Nonnegative(map.GeneratorAuxiliaryPowerKilowatts),"006","auxiliary power must be nonnegative and independently owned");
        Require(map.MinimumContinuousNetCopFactor is null ||
            (!string.IsNullOrWhiteSpace(map.MinimumContinuousFactorEvidenceReference) &&
             (map.MinimumContinuousFactorEvidenceReference.StartsWith("PRODUCT:",StringComparison.Ordinal) ||
              map.MinimumContinuousFactorEvidenceReference.StartsWith("MEASUREMENT:",StringComparison.Ordinal))),
            "032","part-load COP correction requires independent product/measurement evidence, not Eq (19)");
        Require(map.GeneratorAuxiliaryPowerKilowatts<=0 ||
            (!string.IsNullOrWhiteSpace(map.AuxiliaryPowerEvidenceReference) &&
             (map.AuxiliaryPowerEvidenceReference.StartsWith("PRODUCT:",StringComparison.Ordinal) ||
              map.AuxiliaryPowerEvidenceReference.StartsWith("MEASUREMENT:",StringComparison.Ordinal))),
            "033","independent auxiliary power requires independent evidence outside COP test boundary");
        Require(map.OffStandbyAuxiliaryPowerKilowatts is null ||
            (Nonnegative(map.OffStandbyAuxiliaryPowerKilowatts.Value) &&
            !string.IsNullOrWhiteSpace(map.OffStandbyEvidenceReference) &&
            (map.OffStandbyEvidenceReference.StartsWith("PRODUCT:",StringComparison.Ordinal) ||
             map.OffStandbyEvidenceReference.StartsWith("MEASUREMENT:",StringComparison.Ordinal))),
            "034","OFF standby consumption requires independent source, including evidenced zero");
        var x=map.Points.Select(p=>p.SourceTemperatureCelsius).Distinct().OrderBy(v=>v).ToArray();
        var y=map.Points.Select(p=>p.SinkTemperatureCelsius).Distinct().OrderBy(v=>v).ToArray();
        Require(x.Length>=2 && y.Length>=2 && x.Length*y.Length==map.Points.Count &&
            x.All(Finite)&&y.All(Finite),"007","rectangular finite source/sink temperature grid required");
        var keys=new HashSet<(double,double)>();
        foreach(var p in map.Points)
        {
            Require(Nonnegative(p.AvailableThermalPowerKilowatts) && p.AvailableThermalPowerKilowatts>0 &&
                Finite(p.CompressorOnlyCop)&&p.CompressorOnlyCop>=1,"008",
                "physical compressor-only COP >=1 and positive thermal capacity required");
            Require(keys.Add((p.SourceTemperatureCelsius,p.SinkTemperatureCelsius)),"009",
                "duplicate manufacturer operating point");
        }
    }
    private static (double low,double high) Bracket(double temperature,double[] coordinates)
    {
        Require(Finite(temperature),"010","source/sink operating temperature must be explicit and finite");
        // Exact upper or lower endpoint is allowed, but NO extrapolation or defaulting.
        Require(temperature>=coordinates[0]-1e-9 && temperature<=coordinates[^1]+1e-9,"011",
            "source/sink point falls outside source-backed manufacturer matrix");
        if(temperature<=coordinates[0])return(coordinates[0],coordinates[1]);
        for(int i=0;i<coordinates.Length-1;i++)
            if(temperature<=coordinates[i+1])return(coordinates[i],coordinates[i+1]);
        return(coordinates[^2],coordinates[^1]);
    }
    /// <summary>2017 Eq (5),(6),(8),(9): bilinear interpolation of manufacturer
    /// COP and capacity within one bracketing cell. No Carnot/COP extrapolation.</summary>
    public static (double compressorCop,double capacityKw) FullLoadAt(
        EawEn15316Part42PerformanceMap map,double sourceCelsius,double sinkCelsius)
    {
        ValidateMap(map);
        var xs=map.Points.Select(v=>v.SourceTemperatureCelsius).Distinct().OrderBy(v=>v).ToArray();
        var ys=map.Points.Select(v=>v.SinkTemperatureCelsius).Distinct().OrderBy(v=>v).ToArray();
        var (x0,x1)=Bracket(sourceCelsius,xs);
        var (y0,y1)=Bracket(sinkCelsius,ys);
        var cx=Math.Clamp((sourceCelsius-x0)/(x1-x0),0,1);
        var cy=Math.Clamp((sinkCelsius-y0)/(y1-y0),0,1);
        var points=map.Points.ToDictionary(z=>(z.SourceTemperatureCelsius,z.SinkTemperatureCelsius));
        var p00=points[(x0,y0)];var p10=points[(x1,y0)];
        var p01=points[(x0,y1)];var p11=points[(x1,y1)];
        double Bilinear(double v00,double v10,double v01,double v11)=>
            (1-cx)*(1-cy)*v00+cx*(1-cy)*v10+(1-cx)*cy*v01+cx*cy*v11;
        var cop=Bilinear(p00.CompressorOnlyCop,p10.CompressorOnlyCop,p01.CompressorOnlyCop,p11.CompressorOnlyCop);
        var capacity=Bilinear(p00.AvailableThermalPowerKilowatts,p10.AvailableThermalPowerKilowatts,
            p01.AvailableThermalPowerKilowatts,p11.AvailableThermalPowerKilowatts);
        Require(cop>=1 && capacity>0 && Finite(cop) && Finite(capacity),"012",
            "interpolated COP/capacity nonphysical");
        return(cop,capacity);
    }
    private static PointResult Hold(EawEn15316Part42FrozenHeatPump hp,int index,string status,
        double q,double duration,double? source,double? sink,double? rated=null,double? cop=null,double? beta=null)=>
        new(hp.GeneratorId,index,status,duration,q,source,sink,rated,cop,beta,null,null,null,null,null,
            hp.PerformanceEvidenceReference);

    /// <summary>One interval of ALREADY dispatched heat for an already frozen HP.
    /// Does not change generator output or dispatch a reserve generator.</summary>
    public static PointResult EvaluateInterval(EawEn15316Part42FrozenHeatPump hp,int index,
        double deliveredHeatKwh,double durationHours,double? sourceCelsius,double? sinkCelsius)
    {
        if(hp is null)throw new InvalidOperationException("EN4-6B2-013: frozen heat pump required");
        Require(hp.Method==EawEn15316Part42Method.MethodA,"014","Method A interval required");
        Require(index>=0 && Nonnegative(deliveredHeatKwh)&&Finite(durationHours)&&durationHours>0,
            "015","valid nonnegative heat and positive interval duration required");
        if(hp.PerformanceMap is not { } map)return Hold(hp,index,"HOLD_NO_FROZEN_PERFORMANCE_MATRIX",deliveredHeatKwh,durationHours,sourceCelsius,sinkCelsius);
        ValidateMap(map);
        if(map.EvidenceReference!=hp.PerformanceEvidenceReference)
            throw new InvalidOperationException("EN4-6B2-016: map source changed after freeze");
        if(deliveredHeatKwh<1e-10)
        {
            if(map.OffStandbyAuxiliaryPowerKilowatts is not { } standby)
                return Hold(hp,index,"HOLD_OFF_AND_STANDBY_AUXILIARIES_UNVERIFIED",deliveredHeatKwh,durationHours,sourceCelsius,sinkCelsius);
            return new(hp.GeneratorId,index,"CALCULATED_OFF_SOURCE_BACKED_STANDBY",durationHours,0,
                sourceCelsius,sinkCelsius,null,null,0,null,0,standby*durationHours,0,0,
                map.OffStandbyEvidenceReference!);
        }
        if(sourceCelsius is null || sinkCelsius is null)
            return Hold(hp,index,"HOLD_SOURCE_OR_SINK_TEMPERATURE_NOT_PROVEN",deliveredHeatKwh,durationHours,sourceCelsius,sinkCelsius);
        var xs=map.Points.Select(z=>z.SourceTemperatureCelsius).ToArray();
        var ys=map.Points.Select(z=>z.SinkTemperatureCelsius).ToArray();
        if(sourceCelsius<xs.Min()-1e-9 || sourceCelsius>xs.Max()+1e-9 ||
           sinkCelsius<ys.Min()-1e-9 || sinkCelsius>ys.Max()+1e-9)
            return Hold(hp,index,"HOLD_OUTSIDE_PERFORMANCE_MAP",deliveredHeatKwh,durationHours,sourceCelsius,sinkCelsius);
        var (fullCop,cap)=FullLoadAt(map,sourceCelsius.Value,sinkCelsius.Value);
        var beta=deliveredHeatKwh/(cap*durationHours);
        if(beta>1+1e-8)
            return Hold(hp,index,"HOLD_EXISTING_DISPATCH_EXCEEDS_PRODUCT_CAPACITY",deliveredHeatKwh,durationHours,sourceCelsius,sinkCelsius,cap,fullCop,beta);
        if(beta+1e-10<map.MinimumContinuousLoadFraction)
            return Hold(hp,index,"HOLD_EQ17_19_28_CYCLING_AND_TRANSIENTS",deliveredHeatKwh,durationHours,sourceCelsius,sinkCelsius,cap,fullCop,beta);
        if(beta<1-1e-10 && map.MinimumContinuousNetCopFactor is null)
            return Hold(hp,index,"HOLD_EQ19_MINIMUM_COP_FACTOR_NOT_SOURCE_BACKED",deliveredHeatKwh,durationHours,sourceCelsius,sinkCelsius,cap,fullCop,beta);
        // Eq (21) continuous part-load correction. Its f_min MUST be a product/measurement
        // input, not computed by the dimensionally inconsistent original Eq (19).
        var fmin=map.MinimumContinuousNetCopFactor??1d;
        var effectiveCop=fullCop*(1+(fmin-1)*(1-Math.Min(1,beta))/(1-map.MinimumContinuousLoadFraction));
        Require(Finite(effectiveCop) && effectiveCop>=1,"017","part-load COP cannot violate electric compressor first law");
        // Eq (22) compressor power integrated over the interval; external generator-only
        // auxiliaries are measured separately and excluded from product compressor COP.
        var compressor=deliveredHeatKwh/effectiveCop;
        var source=deliveredHeatKwh-compressor;
        var aux=map.GeneratorAuxiliaryPowerKilowatts*durationHours;
        var residual=source+compressor-deliveredHeatKwh;
        Require(source>=-1e-9 && Math.Abs(residual)<1e-8*Math.Max(1,deliveredHeatKwh),"018",
            "heat-pump compressor physical first-law closure failed");
        return new(hp.GeneratorId,index,"CALCULATED_CONTINUOUS_COMPRESSOR_ONLY",durationHours,deliveredHeatKwh,
            sourceCelsius,sinkCelsius,cap,fullCop,beta,effectiveCop,compressor,aux,source,residual,
            hp.PerformanceEvidenceReference);
    }
    public static SeriesResult EvaluateMethodA(EawEn15316Part42FrozenHeatPump hp,
        IReadOnlyList<(double heatKwh,double durationHours,double? sourceC,double? sinkC)> intervals)
    {
        Require(hp.Method==EawEn15316Part42Method.MethodA,"019","Path A contract expected");
        ArgumentNullException.ThrowIfNull(intervals);
        var rows=intervals.Select((t,i)=>EvaluateInterval(hp,i,t.heatKwh,t.durationHours,t.sourceC,t.sinkC)).ToArray();
        return BuildSeries(hp,rows);
    }
    private static SeriesResult BuildSeries(EawEn15316Part42FrozenHeatPump hp,IReadOnlyList<PointResult> rows)
    {
        var held=rows.Count(x=>!x.Status.StartsWith("CALCULATED_",StringComparison.Ordinal));
        var good=rows.Count-held;
        // Do not expose partial annual electricity as if it were complete.
        return new(hp.GeneratorId,hp.Method,held==0?"COMPLETE_PHYSICAL_DIAGNOSTIC_ONLY":"HOLD_INCOMPLETE_PERFORMANCE",
            Array.AsReadOnly(rows.ToArray()),held==0?rows.Sum(r=>r.CompressorElectricityKilowattHours!.Value):null,
            held==0?rows.Sum(r=>r.GeneratorAuxiliaryElectricityKilowattHours!.Value):null,
            held==0?rows.Sum(r=>r.SourceHeatKilowattHours!.Value):null,good,held,Boundary);
    }
    /// <summary>Physically unique increment rule for measured cumulative heating degree-hours.
    /// The printed Eq (55) is source-conflicted (lower bound subtracted from itself):
    /// this independent first-principles bin partition is NOT claimed as a verified
    /// literal EN 15316-4-2:2017 equation. Caller retains original climate provenance.
    /// Returns nonnegative dimensionless weights adding to 1, never fitted to energy.</summary>
    public static IReadOnlyList<double> PhysicalWeightsFromCumulativeDegreeHours(
        IReadOnlyList<double> cumulativeDegreeHours,string sourceReference)
    {
        Require(!string.IsNullOrWhiteSpace(sourceReference),"026","cumulative bin source evidence required");
        Require(cumulativeDegreeHours is {Count:>=2},"027","at least two cumulative boundaries required");
        Require(cumulativeDegreeHours.All(Nonnegative) &&
            Math.Abs(cumulativeDegreeHours[0])<1e-9 && cumulativeDegreeHours[^1]>0,"028",
            "finite nonnegative cumulative heating degree-hours starting at zero required");
        var increments=new double[cumulativeDegreeHours.Count-1];
        for(var i=0;i<increments.Length;i++)
        {
            Require(cumulativeDegreeHours[i+1]>=cumulativeDegreeHours[i],"029",
                "cumulative degree-hour histogram must be monotone");
            increments[i]=(cumulativeDegreeHours[i+1]-cumulativeDegreeHours[i])/cumulativeDegreeHours[^1];
        }
        Require(Math.Abs(increments.Sum()-1)<1e-9,"030","cumulative degree-hour histogram must conserve total");
        return Array.AsReadOnly(increments);
    }

    /// <summary>Physical time-accounting closure for Eq (58)'s self-referential
    /// effective duration: t_eff = t_bin - t_explicit_cutout. All inputs are HOURS.
    /// Not a silent normative source correction or inferred bivalence cutout.</summary>
    public static double PhysicalEffectiveBinHours(double actualBinHours,double verifiedCutoutHours)
    {
        Require(Finite(actualBinHours)&&actualBinHours>=0 && Finite(verifiedCutoutHours)&&
            verifiedCutoutHours>=0 && verifiedCutoutHours<=actualBinHours,"031",
            "cutout time must be independently verified and within actual bin hours");
        return actualBinHours-verifiedCutoutHours;
    }

    /// <summary>Method B: source-backed bin weighting factors replace NOT Eq (55), but
    /// are direct independently verified inputs. Eq (56) evaluates bin heating demand.
    /// Bin hours are durations, NOT multipliers of already integrated bin kWh.</summary>
    public static SeriesResult EvaluateMethodB(EawEn15316Part42FrozenHeatPump hp,
        IReadOnlyList<VerifiedBin> bins,double upstreamTotalHeatingKwh)
    {
        Require(hp.Method==EawEn15316Part42Method.MethodB,"020","Path B contract expected");
        Require(hp.PerformanceMap is not null,"021","Path B requires frozen performance matrix");
        Require(bins is {Count:>0} && Nonnegative(upstreamTotalHeatingKwh),"022","verified bins and total heating demand required");
        var sum=0d;var hours=0d;
        foreach(var bin in bins)
        {
            Require(!string.IsNullOrWhiteSpace(bin.BinId)&&!string.IsNullOrWhiteSpace(bin.Provenance)&&
                bin.BinClimateContractId==hp.MonthlyBinClimateContractId,"023","bin evidence must match frozen climate provenance");
            Require(Finite(bin.DurationHours)&&bin.DurationHours>0&&
                Finite(bin.HeatingRequirementWeight)&&bin.HeatingRequirementWeight>=0&&bin.HeatingRequirementWeight<=1&&
                Nonnegative(bin.ControlWeight)&&Nonnegative(bin.RecoveredHeatKilowattHours),"024","bin duration/weights/recoverable heat invalid");
            sum+=bin.HeatingRequirementWeight;hours+=bin.DurationHours;
        }
        Require(Math.Abs(sum-1)<1e-7 && hours<=8784+1e-7 &&
            bins.Select(b=>b.BinId).Distinct(StringComparer.Ordinal).Count()==bins.Count,
            "025","heating bin weights must sum to one, bin IDs unique, annual time at most 8784 hours");
        var rows=new List<PointResult>();
        for(int i=0;i<bins.Count;i++)
        {
            var b=bins[i];
            var demand=Math.Max(0,upstreamTotalHeatingKwh*b.HeatingRequirementWeight*b.ControlWeight-b.RecoveredHeatKilowattHours);
            // The numerical compressor kernel is shared between Path A and B; Method B
            // does NOT create a second energy algorithm (Clause 7.3.2, step 3).
            var interval=hp with {Method=EawEn15316Part42Method.MethodA};
            rows.Add(EvaluateInterval(interval,i,demand,b.DurationHours,b.SourceTemperatureCelsius,b.SinkTemperatureCelsius));
        }
        return BuildSeries(hp,rows);
    }

    /// <summary>Read-only projection from the existing dispatch. Only air/water machines
    /// can bind source temperature directly to EPW outdoor dry bulb. Sink temperature
    /// must originate from the SAME resolved H5056 hourly circuit, not design default.
    /// All absent proofs produce HOLD, never another HP dispatch.</summary>
    public static Result FromCalculate(EawBuildingSystems? systems,
        HourlyGenerationProductionRuntime.Projection projection,
        IReadOnlyList<HourlyGenerationProductionRuntime.WeatherStep> weather,
        int? initializationHours=null)
    {
        if(systems is null)return new("NO_SYSTEMS",Array.Empty<PlantResult>(),0,0,Boundary);
        var output=new List<PlantResult>();
        for(int i=0;i<systems.Heating.Count;i++)
        {
            var data=systems.Heating[i].Data;
            if(data?.ResolvedGenerationPlant is not { } plant)continue;
            foreach(var gen in plant.Generators)
            {
                if(gen.En15316Part42HeatPump is not { } hp)continue;
                // Dispatch uses HeatingSystem-1; HEATING:0 is a historical authoring
                // contract alias, not a second heating system or second dispatch.
                var systemId=$"HeatingSystem-{i+1}";
                var legacyId=$"HEATING:{i}";
                var candidates=projection.Plants.Where(p=>p.SystemId==systemId || p.SystemId==legacyId).ToArray();
                if(candidates.Length>1)
                {
                    output.Add(new(systemId,gen.Id,"HOLD_AMBIGUOUS_DISPATCH_SYSTEM_ID",null,hp.PerformanceEvidenceReference));
                    continue;
                }
                var run=candidates.SingleOrDefault();
                if(run is null)
                {
                    output.Add(new(systemId,gen.Id,"HOLD_NO_EXISTING_DISPATCH",null,hp.PerformanceEvidenceReference));continue;
                }
                if(hp.Method!=EawEn15316Part42Method.MethodA)
                {
                    output.Add(new(systemId,gen.Id,"HOLD_PATH_B_VERIFIED_BIN_INPUT_MISSING",null,hp.PerformanceEvidenceReference));continue;
                }
                // Exact binding avoids silently using a different station or another
                // heating system's source/sink curve with otherwise plausible units.
                var sourceVerified=hp.Family==H5056HeatPumpSourceSinkFamily.OutdoorAirToWater &&
                    hp.SourceTemperatureContractId=="CLIMATE:CALCULATE_PREPARED_WEATHER/AIR_TEMPERATURE";
                var sinkVerified=data.ResolvedHourlyHeatingCircuit is not null &&
                    run.HeatingCircuitHours is { } curve && curve.Count==run.Hours.Count &&
                    (hp.SinkTemperatureContractId==$"HEATING_CURVE:{systemId}/SINK" ||
                     hp.SinkTemperatureContractId==$"HEATING_CURVE:{legacyId}/SINK");
                // ISO 52016 weather includes initialization hours; the existing
                // dispatcher excludes those hours. An explicit initialization count
                // is mandatory whenever the two array lengths differ.
                var init=initializationHours ?? 0;
                var aligned=init>=0 && weather.Count==init+run.Hours.Count &&
                    (initializationHours.HasValue || init==0);
                if(!aligned || !sourceVerified || !sinkVerified)
                {
                    output.Add(new(systemId,gen.Id,"HOLD_UNVERIFIED_SOURCE_SINK_OR_HOUR_ALIGNMENT",null,hp.PerformanceEvidenceReference));continue;
                }
                var points=new List<(double heatKwh,double durationHours,double? sourceC,double? sinkC)>();
                var otherService=false;
                for(int j=0;j<run.Hours.Count;j++)
                {
                    var genEnergy=run.Hours[j].ByGenerator.SingleOrDefault(x=>x.GeneratorId==gen.Id);
                    if(genEnergy is null){otherService=true;break;}
                    if(genEnergy.DhwHeatKilowattHours>1e-9){otherService=true;break;}
                    points.Add((genEnergy.HeatingHeatKilowattHours,weather[init+j].DurationHours,
                        weather[init+j].OutdoorTemperatureCelsius,run.HeatingCircuitHours![j].GeneratorRequiredSupplyTemperatureCelsius));
                }
                if(otherService)
                {
                    output.Add(new(systemId,gen.Id,"HOLD_COMBINED_DHW_OR_GENERATOR_LINEAGE_NOT_DECOMPOSED",null,hp.PerformanceEvidenceReference));continue;
                }
                var performance=EvaluateMethodA(hp,points);
                output.Add(new(systemId,gen.Id,performance.Status,performance,hp.PerformanceEvidenceReference));
            }
        }
        var good=output.Sum(x=>x.Performance?.CalculatedPoints??0);
        var held=output.Sum(x=>x.Performance?.HeldPoints??0);
        return new(output.Count==0?"NO_FROZEN_HP":output.All(x=>x.Status=="COMPLETE_PHYSICAL_DIAGNOSTIC_ONLY")?
            "COMPLETE_DIAGNOSTIC_ONLY":"HOLD_SOME_HP_PERFORMANCE",output.AsReadOnly(),good,held,Boundary);
    }
}
