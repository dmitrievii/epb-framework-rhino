using System.Collections.ObjectModel;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// Source-verified zone-side vapor/liquid phase transfer and its SAME-HOUR
/// thermal boundary for ISO 52016. The AHU cooling-coil condensate is upstream:
/// NEVER add AHU coil latent removal here. No latent heat is added without a
/// real zone surface phase-change event and a verified heat-transfer destination.
/// Surface fluxes must originate from a physical hygrothermal/metered solver;
/// this bridge does not invent a sorption law or a condensation coefficient.
/// </summary>
public sealed class ZoneLatentSurfaceCoupling
{
    public sealed record ZoneFlux(string ZoneId,string Scenario,int YearHour,
        string SurfaceId,double SignedWaterToVaporKg,
        double VaporizationEnthalpyKwhKg,double HeatToZoneConvectiveFraction,
        string ExecutedPhysicalSource);
    public sealed record Impact(string ZoneId,int YearHour,string SurfaceId,
        double SignedWaterToVaporKg,double HeatToZoneKwh,
        double ConvectiveWatts,double RadiantWatts,
        double LiquidFilmKgAfter,string Evidence)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<LocalImpact>? LocalSurfaces {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public BulkAirReceipt? BulkAir {get;init;}
    }
    public sealed record SurfaceModel(string ZoneId,string SurfaceId,double AreaM2,
        double VaporTransferKgPerM2HourPa,double VaporizationEnthalpyKwhKg,double InitialFilmKg,string Evidence)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public MixedPhaseModel? MixedPhase {get;init;}
    }
    // Explicit regularization of the pure-water melting point: liquid at 0 C,
    // ice at -FreezingIntervalK, linear ice fraction in between. No runoff.
    public sealed record MixedPhaseModel(double FreezingIntervalK,double InitialLiquidTemperatureC,string Evidence);
    public sealed record SurfaceInventory(double LiquidKg,double IceKg,double EnthalpyKwh);
    public sealed record MixedPhaseReceipt(SurfaceInventory Before,SurfaceInventory After,double VaporEnthalpyKwhKg,
        double HeatToSurfaceKwh,double EquilibriumIceFraction,double FreezingIntervalK);
    private readonly Dictionary<string,SurfaceInventory> _mixed=new(StringComparer.Ordinal);
    public const double HeatToleranceWatts=1e-5;
    public static double IceFraction(double t,double width)=>Math.Clamp(-t/width,0,1);
    public static SurfaceInventory Inventory(double total,double t,double width)
    {
        double f=IceFraction(t,width),ice=total*f,liquid=total-ice;
        return new(liquid,ice,liquid*4.186*t/3600+ice*E4E3D3RecoveryFrost.IceEnthalpy(t));
    }
    public static double SurfaceSaturationPressure(double t,double p,double width)
    {
        double f=IceFraction(t,width);
        double water=En16798Part51ClosedLoop.SaturationHumidityRatio(t,p);
        if(f==0)return p*water/(.62198+water);
        double ice=E4E3D3RecoveryFrost.SaturationOverIce(t,p);
        return (1-f)*p*water/(.62198+water)+f*p*ice/(.62198+ice);
    }
    public static MixedPhaseReceipt MixedProposal(SurfaceInventory before,double q,double t,double width,double hv)
    {
        var after=Inventory(before.LiquidKg+before.IceKg-q,t,width);
        // Reference: liquid water at 0 C. Vapor enthalpy uses authored L_v plus
        // liquid sensible heat at the interface (constant-L_v approximation).
        double vapor=hv+4.186*t/3600;
        return new(before,after,vapor,before.EnthalpyKwh-after.EnthalpyKwh-q*vapor,IceFraction(t,width),width);
    }
    public sealed record LocalImpact(string SurfaceId,double SurfaceTemperatureCelsius,double ZoneVaporPressurePa,
        double SignedWaterToVaporKg,double HeatToSurfaceWatts,double LiquidFilmKgAfter,string Evidence)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public MixedPhaseReceipt? MixedPhase {get;init;}
    }
    // Explicitly admitted end-hour equilibrium reservoir at room air temperature.
    // No droplet advection, drainage, ice, or unaccounted disposal. Vapor transfer
    // uses the same constant-in-hour source convention as J2 surface transport.
    public sealed record BulkAirModel(string ZoneId,double MaximumLiquidKg,double VaporizationEnthalpyKwhKg,string Evidence);
    public sealed record BulkInventory(double LiquidKg,double EnthalpyKwh);
    public sealed record BulkAirReceipt(BulkInventory Before,BulkInventory After,double AirTemperatureCelsius,
        double SaturationRatio,double EndHumidityRatio,double SignedWaterToVaporKg,double VaporEnthalpyKwhKg,double HeatToZoneKwh,string Evidence);
    private readonly Dictionary<string,BulkAirModel> _bulkModels=new(StringComparer.Ordinal);
    private readonly Dictionary<string,BulkInventory> _bulk=new(StringComparer.Ordinal);
    private readonly Dictionary<string,(double Temperature,double Residual)> _bulkResiduals=new(StringComparer.Ordinal);
    public IReadOnlyDictionary<string,BulkInventory> FinalBulkInventory=>new ReadOnlyDictionary<string,BulkInventory>(_bulk);
    private readonly SurfaceModel[]? _predictive;
    private readonly string[]? _zoneIds;
    private int _predictiveConvergedStep=-1;
    // Trial-only temperature residual history. A proposal is always recomputed
    // from committed inventory and the implicit vapor equation, never blended
    // independently in heat, water or enthalpy space.
    private readonly Dictionary<string,(double Temperature,double Residual)> _surfaceResiduals=new(StringComparer.Ordinal);
    private readonly HashSet<string> _surfaceStabilized=new(StringComparer.Ordinal);
    public bool IsPredictive=>_predictive is not null;
    public const double FluxToleranceKg=1e-8;
    public ZoneLatentSurfaceCoupling(IReadOnlyList<SurfaceModel> surfaces,IReadOnlyCollection<string> isoZoneIds,int initializationHours,int annualHours,IReadOnlyList<BulkAirModel>? bulkAir=null)
    {
        Need(annualHours is 8760 or 8784 && initializationHours>=0,"invalid predictive calendar");
        Need((surfaces.Count>0||bulkAir is {Count:>0})&&isoZoneIds.Count>0&&isoZoneIds.Distinct(StringComparer.Ordinal).Count()==isoZoneIds.Count,"empty/duplicate predictive roster");
        _annual=annualHours;_initial=initializationHours;_sources=new Dictionary<string,IReadOnlyList<ZoneFlux>>();
        _zoneIds=isoZoneIds.ToArray();_predictive=surfaces.ToArray();_film=new(StringComparer.Ordinal);
        foreach(var b in bulkAir??[])
        {
            Need(_zoneIds.Contains(b.ZoneId,StringComparer.Ordinal)&&Valid(b.MaximumLiquidKg)&&b.MaximumLiquidKg>0&&
                Valid(b.VaporizationEnthalpyKwhKg)&&b.VaporizationEnthalpyKwhKg is >=0.5 and <=0.85&&
                !string.IsNullOrWhiteSpace(b.Evidence)&&(b.Evidence.StartsWith("MODEL:EXECUTED:",StringComparison.Ordinal)||b.Evidence.StartsWith("MEASURED:",StringComparison.Ordinal))&&
                _bulkModels.TryAdd(b.ZoneId,b),"invalid/duplicate bulk-air model: "+b.ZoneId);
            _bulk.Add(b.ZoneId,new(0,0));
        }
        foreach(var s in _predictive)
        {
            Need(_zoneIds.Contains(s.ZoneId,StringComparer.Ordinal)&&!string.IsNullOrWhiteSpace(s.SurfaceId)&&
                Valid(s.AreaM2)&&s.AreaM2>0&&Valid(s.VaporTransferKgPerM2HourPa)&&s.VaporTransferKgPerM2HourPa>0&&
                Valid(s.VaporizationEnthalpyKwhKg)&&s.VaporizationEnthalpyKwhKg is >=0.5 and <=0.85&&Valid(s.InitialFilmKg)&&s.InitialFilmKg>=0&&
                !string.IsNullOrWhiteSpace(s.Evidence)&&(s.Evidence.StartsWith("MODEL:EXECUTED:",StringComparison.Ordinal)||s.Evidence.StartsWith("MEASURED:",StringComparison.Ordinal)),"invalid predictive surface contract: "+s.SurfaceId);
            Need(_film.TryAdd(s.SurfaceId,s.InitialFilmKg),"duplicate predictive surface: "+s.SurfaceId);
            if(s.MixedPhase is {} m)
            {
                Need(Valid(m.FreezingIntervalK)&&m.FreezingIntervalK is >=.1 and <=1&&Valid(m.InitialLiquidTemperatureC)&&m.InitialLiquidTemperatureC is >=0 and <=50&&
                    !string.IsNullOrWhiteSpace(m.Evidence)&&(m.Evidence.StartsWith("MODEL:",StringComparison.Ordinal)||m.Evidence.StartsWith("MEASURED:",StringComparison.Ordinal)),"invalid mixed-phase contract: "+s.SurfaceId);
                _mixed.Add(s.SurfaceId,Inventory(s.InitialFilmKg,m.InitialLiquidTemperatureC,m.FreezingIntervalK));
            }
        }
    }
    public void ValidateGeometry(IReadOnlyDictionary<string,IReadOnlyDictionary<string,double>> geometry)
    {
        if(_predictive is null)return;
        foreach(var s in _predictive)
            Need(geometry.TryGetValue(s.ZoneId,out var faces)&&faces.TryGetValue(s.SurfaceId,out var a)&&Math.Abs(a-s.AreaM2)<=1e-8*Math.Max(1,a),"surface owner/area mismatch: "+s.SurfaceId);
    }
    // Implicit end-hour mass-transfer law with a common zone vapor pressure.
    // The supplied affine response is derived from the same J2 causal transport equation.
    public bool Refine(int step,double hours,IReadOnlyDictionary<string,double> surfaceC,
        Func<string,(double BaseRatio,double RatioPerKg,double PressurePa)> humidityBoundary,IReadOnlyDictionary<string,double>? airC=null)
    {
        Need(_predictive is not null&&step==_next&&Valid(hours)&&hours>0,"invalid predictive trial");
        _predictiveConvergedStep=-1;
        var previous=Pending(step);
        // First evaluate the unmodified constitutive law at the actual thermal
        // trial. This is the only convergence/acceptance test.
        var output=Evaluate(surfaceC,airC,out bool converged);
        if(converged){foreach(var z in _bulkModels.Keys)Need(previous[z].BulkAir!.After.LiquidKg<=_bulkModels[z].MaximumLiquidKg,"bulk-air capacity HOLD: "+z);_predictiveConvergedStep=step;return true;}
        var nextTemperatures=new Dictionary<string,double>(surfaceC,StringComparer.Ordinal);
        bool adjusted=false;
        foreach(var s in _predictive!)
        {
            if(s.MixedPhase is null)continue;
            var old=previous[s.ZoneId].LocalSurfaces?.SingleOrDefault(r=>r.SurfaceId==s.SurfaceId);
            if(old is null)continue;
            double t=old.SurfaceTemperatureCelsius,actual=surfaceC[s.SurfaceId],r=actual-t;
            double next=actual;
            if(_surfaceResiduals.TryGetValue(s.SurfaceId,out var last))
            {
                double delta=t-last.Temperature;
                double slope=Math.Abs(delta)>1e-12?(r-last.Residual)/delta:double.NaN;
                // A negative residual slope is the physically stable direction
                // (added surface heat raises temperature; phase enthalpy opposes it).
                // Activate only after a detected oscillation or a steep negative slope.
                if(r*last.Residual<0||double.IsFinite(slope)&&slope< -1.5)_surfaceStabilized.Add(s.SurfaceId);
                if(_surfaceStabilized.Contains(s.SurfaceId)&&Math.Abs(r)>1e-12)
                {
                    // Safeguarded diagonal secant, bounded to the current
                    // residual step. When the slope is unreliable, damp the
                    // temperature update rather than extrapolating enthalpy.
                    double factor=double.IsFinite(slope)&&slope< -0.25?Math.Clamp(-1/slope,0.01,1.0):0.25;
                    next=t+factor*r;
                }
            }
            _surfaceResiduals[s.SurfaceId]=(t,r);
            if(next!=actual){nextTemperatures[s.SurfaceId]=next;adjusted=true;}
        }
        var nextAir=airC is null?null:new Dictionary<string,double>(airC,StringComparer.Ordinal);
        foreach(var z in _bulkModels.Keys)
        {
            var old=previous[z].BulkAir;
            if(old is null||old.Before.LiquidKg==0&&old.After.LiquidKg==0&&output[z].BulkAir!.After.LiquidKg==0)continue;
            double t=old.AirTemperatureCelsius,actual=airC![z],r=actual-t,next=actual;
            if(_bulkResiduals.TryGetValue(z,out var last))
            {
                double delta=t-last.Temperature;
                double slope=Math.Abs(delta)>1e-12?(r-last.Residual)/delta:double.NaN;
                if(r*last.Residual<0||double.IsFinite(slope)&&slope< -1.5)
                    next=t+(double.IsFinite(slope)&&slope<-.25?Math.Clamp(-1/slope,.01,1):.25)*r;
            }
            _bulkResiduals[z]=(t,r);
            if(next!=actual){nextAir![z]=next;adjusted=true;}
        }
        if(adjusted)output=Evaluate(nextTemperatures,nextAir,out _);
        _pending[step]=new ReadOnlyDictionary<string,Impact>(output);
        return false;

        Dictionary<string,Impact> Evaluate(IReadOnlyDictionary<string,double> trialTemperatures,IReadOnlyDictionary<string,double>? trialAir,out bool isConverged)
        {
        var output=new Dictionary<string,Impact>(StringComparer.Ordinal);bool converged=true;
        foreach(var z in _zoneIds!)
        {
            var models=_predictive!.Where(s=>s.ZoneId==z).ToArray();
            var hasBulk=_bulkModels.TryGetValue(z,out var bm);
            if(models.Length==0&&!hasBulk){output.Add(z,previous[z]);continue;}
            var (x0,k,p)=humidityBoundary(z);
            Need(Valid(x0)&&x0>=0&&x0<.1&&Valid(k)&&k>0&&Valid(p)&&p>=30000&&p<=115000,"invalid predictive humidity response");
            var temperatures=models.Select(s=>trialTemperatures.TryGetValue(s.SurfaceId,out var t)&&Valid(t)&&t>=(s.MixedPhase is null?0:-20)&&t<=50?t:throw new InvalidOperationException("STAGEJ6-LATENT-HOLD: predictive "+(s.MixedPhase is null?"liquid surface outside 0..50 C: ":"mixed surface outside -20..50 C: ")+s.SurfaceId)).ToArray();
            var saturation=temperatures.Select((t,i)=>{if(models[i].MixedPhase is {} m)return SurfaceSaturationPressure(t,p,m.FreezingIntervalK);var x=En16798Part51ClosedLoop.SaturationHumidityRatio(t,p);return p*x/(.62198+x);}).ToArray();
            double Pressure(double x)=>p*x/(.62198+x);
            double Available(int i)=>_mixed.TryGetValue(models[i].SurfaceId,out var v)?v.LiquidKg+v.IceKg:_film[models[i].SurfaceId];
            double Flux(int i,double pv)=>Math.Min(Available(i),models[i].VaporTransferKgPerM2HourPa*models[i].AreaM2*hours*(saturation[i]-pv));
            double SurfaceSum(double pv){double q=0;for(int i=0;i<models.Length;i++)q+=Flux(i,pv);return q;}
            double availableBulk=hasBulk?_bulk[z].LiquidKg:0;
            double Residual(double x)=>x-x0-k*(SurfaceSum(Pressure(x))+availableBulk);
            double lo=0,hi=.099999999999;
            Need(Residual(lo)<=0&&Residual(hi)>=0,"predictive vapor root outside admitted domain: "+z);
            for(int j=0;j<64;j++){double mid=(lo+hi)/2;if(Residual(mid)<0)lo=mid;else hi=mid;}
            double solved=(lo+hi)/2;
            BulkAirReceipt? bulk=null;
            if(hasBulk)
            {
                Need(trialAir is not null&&trialAir.ContainsKey(z),"bulk-air temperature absent: "+z);
                double ta=trialAir![z];Need(Valid(ta)&&ta>=0&&ta<=50,"bulk-air liquid domain 0..50 C: "+z);
                double sat=En16798Part51ClosedLoop.SaturationHumidityRatio(ta,p);
                // Complementarity: either all previously retained liquid evaporates,
                // or liquid remains and the end-hour vapor ratio is saturated.
                // This is a solved signed source, not a clamp on accepted humidity.
                double qb=availableBulk;
                if(solved>sat){solved=sat;qb=Math.Min(availableBulk,(solved-x0)/k-SurfaceSum(Pressure(solved)));}
                var before=_bulk[z];double mass=availableBulk-qb;
                Need(Valid(mass)&&mass>=0,"bulk-air inventory invalid: "+z);
                double hl=4.186*ta/3600,hv=bm!.VaporizationEnthalpyKwhKg+hl;
                var after=new BulkInventory(mass,mass*hl);
                double energy=before.EnthalpyKwh-after.EnthalpyKwh-qb*hv;
                Need(Valid(energy)&&Valid(qb),"bulk-air enthalpy invalid: "+z);
                bulk=new(before,after,ta,sat,solved,qb,hv,energy,bm.Evidence);
                var old=previous[z].BulkAir;
                converged &= old is not null&&Math.Abs(old.SignedWaterToVaporKg-qb)<=FluxToleranceKg&&
                    Math.Abs(old.After.LiquidKg-mass)<=FluxToleranceKg&&Math.Abs(old.HeatToZoneKwh-energy)*1000/hours<=HeatToleranceWatts;
            }
            double pv=Pressure(solved),sum=0,heat=0,film=0;var rows=new List<LocalImpact>();
            for(int i=0;i<models.Length;i++)
            {
                var s=models[i];double q=Flux(i,pv),f=Available(i)-q,energy=-q*s.VaporizationEnthalpyKwhKg;
                MixedPhaseReceipt? mixed=null;
                if(s.MixedPhase is {} m)
                {
                    mixed=MixedProposal(_mixed[s.SurfaceId],q,temperatures[i],m.FreezingIntervalK,s.VaporizationEnthalpyKwhKg);
                    f=mixed.After.LiquidKg;energy=mixed.HeatToSurfaceKwh;
                    Need(Valid(mixed.After.IceKg)&&mixed.After.IceKg>=0&&Valid(mixed.After.EnthalpyKwh),"invalid ice trial: "+s.SurfaceId);
                }
                Need(Valid(q)&&Valid(f)&&f>=0&&Valid(energy),"invalid liquid-film trial: "+s.SurfaceId);
                rows.Add(new LocalImpact(s.SurfaceId,temperatures[i],pv,q,energy*1000/hours,f,s.Evidence){MixedPhase=mixed});sum+=q;heat+=energy;film+=f;
                var old=previous[z].LocalSurfaces?.SingleOrDefault(r=>r.SurfaceId==s.SurfaceId);
                converged &= old is not null&&Math.Abs(old.SignedWaterToVaporKg-q)<=FluxToleranceKg;
                if(mixed is not null)converged &= old?.MixedPhase is {} prior&&Math.Abs(prior.After.IceKg-mixed.After.IceKg)<=FluxToleranceKg&&Math.Abs(prior.After.LiquidKg-mixed.After.LiquidKg)<=FluxToleranceKg&&Math.Abs(old.HeatToSurfaceWatts-energy*1000/hours)<=HeatToleranceWatts;
            }
            if(bulk is not null){sum+=bulk.SignedWaterToVaporKg;heat+=bulk.HeatToZoneKwh;}
            output.Add(z,new Impact(z,previous[z].YearHour,"PREDICTIVE:"+z,sum,heat,bulk is null?0:bulk.HeatToZoneKwh*1000/hours,0,film,"MODEL:EXECUTED:STAGEJ6-LOCAL-MASS-TRANSFER"){LocalSurfaces=rows.AsReadOnly(),BulkAir=bulk});
        }
        isConverged=converged;return output;
        }
    }
    private readonly IReadOnlyDictionary<string,IReadOnlyList<ZoneFlux>> _sources;
    private readonly Dictionary<string,double> _film;
    private readonly Dictionary<int,IReadOnlyDictionary<string,Impact>> _pending=new();
    private int _next;
    private readonly int _annual,_initial;
    private static void Need(bool ok,string reason)
    {if(!ok)throw new InvalidOperationException("STAGEJ6-LATENT-HOLD: "+reason);}
    private static bool Valid(double x)=>double.IsFinite(x);
    public ZoneLatentSurfaceCoupling(
        IReadOnlyDictionary<string,IReadOnlyList<ZoneFlux>> annualSurfaceFlux,
        IReadOnlyDictionary<string,double> initialLiquidFilmKg,
        IReadOnlyCollection<string> isoZoneIds,int initializationHours,int annualHours)
    {
        ArgumentNullException.ThrowIfNull(annualSurfaceFlux);
        ArgumentNullException.ThrowIfNull(initialLiquidFilmKg);
        ArgumentNullException.ThrowIfNull(isoZoneIds);
        Need(annualHours is 8760 or 8784 && initializationHours>=0,"ISO annual/preparation axis invalid");
        _annual=annualHours;_initial=initializationHours;
        Need(annualSurfaceFlux.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(isoZoneIds) &&
             initialLiquidFilmKg.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(isoZoneIds),
             "independent surface and film state must cover each ISO zone exactly once");
        _sources=annualSurfaceFlux;
        _film=new Dictionary<string,double>(initialLiquidFilmKg,StringComparer.Ordinal);
        foreach(var (z,series) in _sources)
        {
            Need(!string.IsNullOrWhiteSpace(z) && series.Count==annualHours &&
                 _film.TryGetValue(z,out var liquid)&&Valid(liquid)&&liquid>=0,
                 "zone liquid storage / physical flux year unavailable: "+z);
            for(int h=0;h<annualHours;h++)
            {
                var f=series[h];
                Need(f.ZoneId==z && f.YearHour==h && f.Scenario is "SITE" or "REFERENCE" &&
                     !string.IsNullOrWhiteSpace(f.SurfaceId) &&
                     f.ExecutedPhysicalSource is { Length:>0 } &&
                     (f.ExecutedPhysicalSource.StartsWith("MODEL:EXECUTED:",StringComparison.Ordinal)||
                      f.ExecutedPhysicalSource.StartsWith("MEASURED:",StringComparison.Ordinal)) &&
                     Valid(f.SignedWaterToVaporKg)&&Valid(f.VaporizationEnthalpyKwhKg)&&
                     f.VaporizationEnthalpyKwhKg is >=0.5 and <=0.85 &&
                     Valid(f.HeatToZoneConvectiveFraction)&& f.HeatToZoneConvectiveFraction is >=0 and <=1,
                     "invalid independently executed surface phase-change entry: "+z+"/"+h);
            }
            Need(series.All(f=>f.Scenario==series[0].Scenario),"mixed surface climate");
        }
    }
    /// <summary>
    /// Flux is signed: evaporation +kg adds zone vapor and REMOVES heat from zone;
    /// condensation -kg removes vapor and RELEASES latent heat to zone surfaces.
    /// Only the independently sourced zone-side heat portions are passed to ISO.
    /// </summary>
    public IReadOnlyDictionary<string,Impact> PrepareHour(int step,double durationHours)
    {
        Need(step==_next && !_pending.ContainsKey(step),"noncausal source-step invocation");
        Need(Valid(durationHours)&&durationHours>0,"invalid ISO time step");
        var yearHour=(step-_initial+_annual)%_annual;
        var output=new Dictionary<string,Impact>(StringComparer.Ordinal);
        if(_predictive is not null)
        {
            _surfaceResiduals.Clear();_surfaceStabilized.Clear();_bulkResiduals.Clear();
            foreach(var z in _zoneIds!)output.Add(z,new Impact(z,yearHour,"PREDICTIVE:"+z,0,0,0,0,_predictive.Where(s=>s.ZoneId==z).Sum(s=>_film[s.SurfaceId]),"MODEL:EXECUTED:STAGEJ6-LOCAL-MASS-TRANSFER"));
            var prepared=new ReadOnlyDictionary<string,Impact>(output);_pending.Add(step,prepared);return prepared;
        }
        foreach(var (z,series) in _sources)
        {
            var f=series[yearHour];
            var film=_film[z]-f.SignedWaterToVaporKg;
            Need(Valid(film)&&film>=-1e-10,"evaporation exceeds measured available liquid-film inventory: "+z);
            var heat=-f.SignedWaterToVaporKg*f.VaporizationEnthalpyKwhKg;
            var impact=new Impact(z,yearHour,f.SurfaceId,f.SignedWaterToVaporKg,heat,
                 heat*f.HeatToZoneConvectiveFraction*1000/durationHours,
                 heat*(1-f.HeatToZoneConvectiveFraction)*1000/durationHours,
                 Math.Max(0,film),f.ExecutedPhysicalSource);
            Need(output.TryAdd(z,impact),"duplicate zone latent flux");
        }
        var readOnly=new ReadOnlyDictionary<string,Impact>(output);
        _pending.Add(step,readOnly);
        return readOnly;
    }
    public IReadOnlyDictionary<string,Impact> Pending(int step)
    {
        Need(_pending.TryGetValue(step,out var impact),"unprepared zone surface hour");
        return impact!;
    }
    public void ConfirmHour(int step)
    {
        Need(step==_next,"noncausal surface commit");
        var impact=Pending(step);
        if(_predictive is null)foreach(var (zone,r) in impact)_film[zone]=r.LiquidFilmKgAfter;
        else
        {
            Need(_predictiveConvergedStep==step,"predictive surface trial not converged");
            Need(_predictive.All(s=>impact[s.ZoneId].LocalSurfaces?.Any(r=>r.SurfaceId==s.SurfaceId)==true),"predictive surface trial not solved");
            // Validate the final proposal before mutating any committed inventory.
            foreach(var z in _bulkModels.Keys)
            {
                var b=impact[z].BulkAir;
                Need(b is not null&&b.Before==_bulk[z]&&b.After.LiquidKg<=_bulkModels[z].MaximumLiquidKg,"bulk-air capacity/chronology HOLD: "+z);
            }
            foreach(var z in _bulkModels.Keys)_bulk[z]=impact[z].BulkAir!.After;
            foreach(var r in impact.Values.SelectMany(r=>r.LocalSurfaces??Array.Empty<LocalImpact>()))
            { _film[r.SurfaceId]=r.LiquidFilmKgAfter;if(r.MixedPhase is {} m)_mixed[r.SurfaceId]=m.After; }
        }
        _pending.Remove(step);_next++;
    }
    public IReadOnlyDictionary<string,SurfaceInventory> FinalMixedInventory=>new ReadOnlyDictionary<string,SurfaceInventory>(_mixed);
    public IReadOnlyDictionary<string,double> FinalFilmKg=>new ReadOnlyDictionary<string,double>(_film);
}
