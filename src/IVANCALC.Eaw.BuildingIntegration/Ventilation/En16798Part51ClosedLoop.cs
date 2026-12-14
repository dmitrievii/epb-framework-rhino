using IVANCALC.Epb.Core;
using System.Collections.ObjectModel;
using G = IVANCALC.Eaw.BuildingIntegration.En16798Part51SharedAhu;
using H = IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring;
using I = IVANCALC.Eaw.BuildingIntegration.En16798Part51Co2Transport;
using J = IVANCALC.Eaw.BuildingIntegration.En16798Part51AirNetwork;
using F = IVANCALC.Eaw.BuildingIntegration.En16798Part51StateChain;
using V = IVANCALC.Eaw.BuildingIntegration.En16798Part7Method1Expanded;
using C = IVANCALC.Eaw.BuildingIntegration.En16798Part7Iso52016Coupling;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// Stage J.2 optional source-owned closed-loop operator. Dispatch is causal:
/// previously completed temperature/CO2/humidity -> Stage H hysteresis ->
/// pressure network -> one shared AHU state -> same-hour EN7/ISO boundary ->
/// Stage I conservative CO2 transport and conservative dry-air humidity transport.
/// Source hours contain weather, equipment controls and pollutant/moisture generation,
/// NEVER precomputed fan flows or fan electricity. Fan electricity is read-only;
/// there is no H5050 posting until a canonical device allocator accepts its ID.
/// </summary>
public sealed class En16798Part51ClosedLoop
{
    public sealed record HourSource(string Scenario,int Hour,
        double OutdoorCo2Ppm,double OutdoorAmbientC,double OutdoorAmbientX,
        double AmbientPressurePa,double OutdoorPreconditionedC,double OutdoorPreconditionedX,
        double TemperatureRecoveryEfficiency,double MoistureRecoveryEfficiency,
        G.HeatRecoveryControl RecoveryControl,double RecoveryTemperatureLimitC,
        double VerifiedFrostInletC,double PostCoolingC,double PostCoolingX,
        double PostHumidifierX,bool SteamHumidifier,double HeatingCoilKwh,
        double HeatRecoveryAuxiliaryKwh,double FrostElectricKwh,double ControlElectricKwh,
        IReadOnlyList<I.ZoneCo2Source> ZoneCo2Generation,
        IReadOnlyDictionary<string,double> ZoneMoistureGenerationKgH,
        IReadOnlyList<I.InterzoneTransfer> InterzoneAir,
        string IndependentSource)
    { public bool PassiveAirTreatment {get;init;} public bool FullMoistAirChain {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public PhysicalOutdoorAirTreatment.GroundInput? PhysicalGround {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public PhysicalOutdoorAirTreatment.NightInput? PhysicalNight {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public bool ExecuteVerifiedFrostBypass {get;init;}
    }
    public sealed record SupplyState(string AhuId,int YearHour,
        double SupplyC,double SupplyX,double MixedC,double MixedX,
        double SupplyCo2Ppm,bool HighCo2Demand,
        double MinimumOutdoorFraction,double ActualOutdoorFraction,
        double CoolingCoilKwh,double HeatingCoilKwh,double HumidifierWaterKg,
        double RecoverySensibleKwh,double RecoveryMoistureKg,
        double AuxiliaryElectricKwh,string Evidence)
    { public double? ExecutedPostCoolingC {get;init;} public double? ExecutedPostCoolingX {get;init;} public bool? ExecutedSteam {get;init;} public double? CondensateDrainCelsius {get;init;} public double? HumidifierFeedWaterCelsius {get;init;} public bool FullMoistAirChain {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public bool HumidifierAfterHeating {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public bool CalendarOff {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public bool PhysicalNightPurge {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public PhysicalOutdoorAirTreatment.GroundReceipt? Ground {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public G.HeatRecoveryControl? ExecutedRecoveryControl {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public double HumidifierPreheatElectricKwh {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public double DefrostElectricKwh {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public HighPressureHumidifierPump.Receipt? AtomizationPump {get;init;}
    }
    /// <summary>ONE executed AHU physical boundary, useful loads only. No carrier/fuel
    /// or generator efficiency is calculated here. Cooling includes latent removal;
    /// condensate is NOT an independently charged electrical energy.</summary>
    public sealed record ThermalOperation(string AhuId, string Scenario, int YearHour,
        double HeatingUsefulKwh, double CoolingUsefulKwh,
        double CoolingCondensateKg, double HumidifierWaterKg,
        double SteamHumidificationUsefulKwh, double EvaporativeHumidityHeatKwh,
        double RecoveredSensibleKwh, double RecoveredMoistureKg,
        double FanHeatIntoSupplyKwh, string PhysicalEvidence);

    public sealed record HourReceipt(int PreparedStep,int YearHour,
        IReadOnlyDictionary<string,SupplyState> SupplyByAhu,
        IReadOnlyDictionary<string,double> EndCo2Ppm,
        IReadOnlyDictionary<string,double> EndHumidityRatio,
        double FanElectricKwh,double CoilHeatingKwh,double CoilCoolingKwh,
        double AuxiliaryElectricKwh,double MaximumCo2ResidualKg,
        double MaximumHumidityResidualKg,string Status)
    {
        /// <summary>Device identity is the existing frozen graph fan ID scoped by AHU.
        /// Read-only physical receipt: no second H5057/H5050 entry is made.</summary>
        /// <summary>Read-only source-equivalent useful service receipts; these
        /// cannot be posted as final energy. An existing H5056/H5058 generator
        /// must claim the exact demand and its own source/carrier losses.</summary>
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyDictionary<string,ZoneLatentSurfaceCoupling.Impact>? SurfacePhaseChangeByZone {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyDictionary<string,double>? FanCoilCondensateByZoneKg {get;init;}
        public IReadOnlyDictionary<string,G.MoistAirBalance> MoistAirByAhu {get;init;}=new ReadOnlyDictionary<string,G.MoistAirBalance>(new Dictionary<string,G.MoistAirBalance>());
        public IReadOnlyDictionary<string,ThermalOperation> ThermalByAhu {get;init;}
            = new ReadOnlyDictionary<string,ThermalOperation>(new Dictionary<string,ThermalOperation>(StringComparer.Ordinal));
        /// <summary>Zone vapor inventory changes, not sensible heat gains.
        /// ISO 52016 zone temperature is already independently executed.</summary>
        public IReadOnlyDictionary<string,double> ZoneVaporStorageChangeKg {get;init;}
            = new ReadOnlyDictionary<string,double>(new Dictionary<string,double>(StringComparer.Ordinal));
        public IReadOnlyDictionary<string,double> FanElectricityByDeviceKwh {get;init;}
            = new ReadOnlyDictionary<string,double>(new Dictionary<string,double>(StringComparer.Ordinal));
    }

    private static void Hold(bool condition,string why)
    { if(!condition)throw new InvalidOperationException("EN16798-STAGE-J2 HOLD: "+why); }
    private static void Valid(double value,string what,bool positive=false)
    { Hold(double.IsFinite(value)&&(positive?value>0:value>=0),what); }
    private static void Fraction(double value,string what)
    { Valid(value,what); Hold(value<=1,what); }
    private static void Evidence(string value,string what)
    { Hold(!string.IsNullOrWhiteSpace(value) &&
        (value.StartsWith("MODEL:",StringComparison.Ordinal)||
         value.StartsWith("MEASURED:",StringComparison.Ordinal)||
         value.StartsWith("PRODUCT:",StringComparison.Ordinal)),what); }
    // Buck (liquid-water) saturation-pressure approximation; fail closed rather
    // than numerically condense moisture without a physical condensate owner.
    public static double SaturationHumidityRatio(double tC,double ambientPressurePa)
    {
        Hold(tC>=-20&&tC<=50,"saturation verification outside correlation range");
        Valid(ambientPressurePa,"source atmospheric pressure",true);
        Hold(ambientPressurePa>=30000&&ambientPressurePa<=115000,"atmospheric pressure outside physical model");
        var es=611.21*Math.Exp((18.678-tC/234.5)*(tC/(257.14+tC)));
        Hold(es<ambientPressurePa,"saturation pressure must be below atmospheric pressure");
        return .62198*es/(ambientPressurePa-es);
    }
    private static void CheckUnsaturated(double tempC,double x,double p,string what)
    {
        double saturation=SaturationHumidityRatio(tempC,p);
        if(!(x<=saturation+1e-8))Hold(false,FormattableString.Invariant($"{what} exceeds saturation without condensate model; temperatureC={tempC:R}; humidityRatio={x:R}; saturationRatio={saturation:R}; pressurePa={p:R}"));
    }
    // Use the explicitly verified inlet threshold, not a guessed frost curve.
    // Legacy source-owned controls still have to supply their executed bypass.
    public static G.HeatRecoveryControl ResolveRecoveryControl(H.FrozenAhu a,HourSource s)
    {
        if(!s.ExecuteVerifiedFrostBypass)return s.RecoveryControl;
        Hold(s.FullMoistAirChain&&a.Frost==H.FrostStrategy.VerifiedBypass&&
             double.IsFinite(s.VerifiedFrostInletC)&&double.IsFinite(a.FrostInletThresholdC),"automatic frost bypass requires a verified threshold and exact moist-air chain");
        return s.VerifiedFrostInletC<a.FrostInletThresholdC?G.HeatRecoveryControl.Bypassed:s.RecoveryControl;
    }
    private static bool Close(double a,double b) => Math.Abs(a-b)<=1e-6*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));

    private readonly IReadOnlyDictionary<string,H.FrozenAhu> _ahu;
    private readonly IReadOnlyDictionary<string,IReadOnlyList<HourSource>> _sources;
    private readonly IReadOnlyDictionary<string,I.ZonePassport> _zones;
    private readonly Dictionary<string,double> _ppm=new(StringComparer.Ordinal),_x=new(StringComparer.Ordinal);
    private readonly Dictionary<string,E4E3D3RecoveryFrost.Inventory> _ice=new(StringComparer.Ordinal);
    private readonly Dictionary<string,bool> _high=new(StringComparer.Ordinal);
    // A failed global multi-physics hour must never mutate the accepted CO2
    // hysteresis. Commands are proposed and held until native J2 ConfirmHour.
    private readonly Dictionary<int,IReadOnlyDictionary<string,bool>> _pendingHigh=new();
    private readonly Dictionary<int,IReadOnlyDictionary<string,SupplyState>> _pending=new();
    private AcceptedReceiptBuffer<HourReceipt> _completed=new();
    private readonly int _initialization,_annual;
    private int _next;

    /// <summary>Initial moisture comes from an existing independently sourced zone state,
    /// not from an arbitrary relative-humidity default.</summary>
    public En16798Part51ClosedLoop(IReadOnlyList<H.FrozenAhu> ahus,
        IReadOnlyList<I.ZonePassport> zonePassports,
        IReadOnlyDictionary<string,double> initialZoneHumidityKgKg,
        IReadOnlyDictionary<string,IReadOnlyList<HourSource>> annualSources,
        int initializationHours,int annualHours)
    {
        ArgumentNullException.ThrowIfNull(ahus);
        ArgumentNullException.ThrowIfNull(zonePassports);
        ArgumentNullException.ThrowIfNull(initialZoneHumidityKgKg);
        ArgumentNullException.ThrowIfNull(annualSources);
        H.ValidateFrozen(ahus);
        Hold(annualHours is 8760 or 8784 && initializationHours>=0,"invalid year/preparation axis");
        _initialization=initializationHours;_annual=annualHours;
        _ahu=ahus.ToDictionary(a=>a.Plant.AhuId,StringComparer.Ordinal);
        _sources=annualSources;
        _zones=zonePassports.ToDictionary(z=>z.ZoneId,StringComparer.Ordinal);
        Hold(_zones.Count==zonePassports.Count,"duplicate CO2 zone passports");
        Hold(_ahu.Count>0&&_ahu.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(annualSources.Keys),
            "AHU hourly-source roster missing or duplicated");
        Hold(_zones.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(initialZoneHumidityKgKg.Keys) &&
             _zones.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(ahus.SelectMany(a=>a.Plant.ZoneIds)),
            "initial humidity/CO2 passports must exactly cover AHU zones");
        foreach(var (zone,passport) in _zones)
        {
            Valid(passport.VolumeM3,"zone volume",true);
            Valid(passport.DryAirDensityKgM3,"zone dry-air density",true);
            Evidence(passport.IndependentSource,"zone passport provenance missing");
            Valid(passport.InitialCo2Ppm,"initial CO2");
            Hold(passport.InitialCo2Ppm<=1_000_000,"initial CO2 unphysical");
            Valid(initialZoneHumidityKgKg[zone],"initial humidity");
            Hold(initialZoneHumidityKgKg[zone]<.1,"initial humidity outside dry-air domain");
            _ppm.Add(zone,passport.InitialCo2Ppm);
            _x.Add(zone,initialZoneHumidityKgKg[zone]);
        }
        foreach(var (id,a) in _ahu)
        {
            _high.Add(id,false);
            Hold(_sources[id].Count==annualHours,"incomplete annual AHU boundary: "+id);
            foreach(var z in a.Plant.ZoneIds)
                Hold(Close(_zones[z].DryAirDensityKgM3,a.Plant.AirDensityKgM3),
                    "zone and AHU reference density do not match");
            var expectedZones=a.Plant.ZoneIds.ToHashSet(StringComparer.Ordinal);
            var actualZones=new HashSet<string>(StringComparer.Ordinal);
            for(var hour=0;hour<annualHours;hour++)
            {
                var s=_sources[id][hour];
                if(!(s is not null&&s.Hour==hour&&s.Scenario is "SITE" or "REFERENCE"))
                    Hold(false,"AHU boundary chronology invalid: "+id+":"+hour);
                Evidence(s!.IndependentSource,"AHU physical-hour source missing");
                Valid(s.OutdoorCo2Ppm,"outdoor CO2");
                Valid(s.OutdoorAmbientX,"ambient humidity ratio");
                Hold(Close(s.OutdoorAmbientX,s.OutdoorPreconditionedX),
                    "outdoor latent preconditioner requires separate validated energy/condensate owner");
                CheckUnsaturated(s.OutdoorAmbientC,s.OutdoorAmbientX,s.AmbientPressurePa,
                    "outdoor ambient");
                CheckUnsaturated(s.OutdoorPreconditionedC,s.OutdoorPreconditionedX,s.AmbientPressurePa,
                    "outdoor preconditioner");
                Hold(s.OutdoorCo2Ppm<=1_000_000,"outdoor CO2 unphysical");
                Hold(double.IsFinite(s.OutdoorAmbientC)&&double.IsFinite(s.OutdoorPreconditionedC)&&
                     double.IsFinite(s.VerifiedFrostInletC)&&double.IsFinite(s.RecoveryTemperatureLimitC)&&
                     double.IsFinite(s.PostCoolingC),"nonfinite weather/coil temperatures");
                Valid(s.OutdoorPreconditionedX,"outdoor humidity");
                Valid(s.PostCoolingX,"post cooling humidity");Valid(s.PostHumidifierX,"humidifier humidity");
                Valid(s.HeatingCoilKwh,"heating coil");Valid(s.HeatRecoveryAuxiliaryKwh,"recovery electricity");
                Valid(s.FrostElectricKwh,"frost electricity");Valid(s.ControlElectricKwh,"controls electricity");
                if(s.PhysicalGround is {} ground){PhysicalOutdoorAirTreatment.Validate(ground);Hold(s.PassiveAirTreatment&&s.FullMoistAirChain&&Close(s.OutdoorAmbientC,s.OutdoorPreconditionedC)&&plantSupportsPhysical(a),"ground source requires exact passive outdoor-air chain");}
                if(s.PhysicalNight is {} night){PhysicalOutdoorAirTreatment.Validate(night);Hold(s.PassiveAirTreatment&&s.FullMoistAirChain&&Close(s.OutdoorAmbientC,s.OutdoorPreconditionedC)&&plantSupportsPhysical(a)&&a.Plant.ZoneIds.Count==1&&s.InterzoneAir.Count==0&&s.HeatRecoveryAuxiliaryKwh==0&&s.ControlElectricKwh==0&&s.FrostElectricKwh==0&&(s.PhysicalGround is null||night.VerifiedGroundBypass),"night purge requires verified single-zone full-outdoor bypass path");}
                if(s.ExecuteVerifiedFrostBypass)_=ResolveRecoveryControl(a,s);
                if(a.Plant.PredictiveFrost is {} frost){E4E3D3RecoveryFrost.Validate(frost);Hold(a.Plant.RecoveryLiquidDrainVerified&&s.FullMoistAirChain&&s.PassiveAirTreatment&&s.MoistureRecoveryEfficiency==0&&s.RecoveryControl is G.HeatRecoveryControl.Uncontrolled or G.HeatRecoveryControl.Bypassed,"predictive frost requires exact passive sensible recovery with verified drainage");}
                Hold(!s.PassiveAirTreatment || (s.HeatingCoilKwh==0 && s.FrostElectricKwh==0 && Close(s.OutdoorAmbientC,s.OutdoorPreconditionedC)),"passive air treatment cannot own active conditioning");
                Fraction(s.TemperatureRecoveryEfficiency,"heat recovery effectiveness");
                Fraction(s.MoistureRecoveryEfficiency,"moisture recovery effectiveness");
                actualZones.Clear();
                if(s.ZoneCo2Generation is not null)foreach(var x in s.ZoneCo2Generation)actualZones.Add(x.ZoneId);
                Hold(s.ZoneCo2Generation is not null&&actualZones.Count==a.Plant.ZoneIds.Count&&actualZones.SetEquals(expectedZones),
                    "CO2 generation must cover each AHU zone");
                actualZones.Clear();
                if(s.ZoneMoistureGenerationKgH is not null)actualZones.UnionWith(s.ZoneMoistureGenerationKgH.Keys);
                Hold(s.ZoneMoistureGenerationKgH is not null&&actualZones.SetEquals(expectedZones),
                    "humidity generation must cover each AHU zone");
                foreach(var x in s.ZoneMoistureGenerationKgH!.Values)Valid(x,"zone humidity generation");
                foreach(var x in s.ZoneCo2Generation!){Valid(x.Co2KgPerHour,"CO2 generation");Evidence(x.IndependentSource,"CO2 source provenance missing");}
                Hold(s.InterzoneAir is not null,"interzone network not sourced");
            }
            Hold(_sources[id].All(s=>s.Scenario==_sources[id][0].Scenario),"mixed annual climate scenario");
        }
        Hold(_ahu.Values.All(a=>_sources[a.Plant.AhuId][0].Scenario==_sources.Values.First()[0].Scenario),
            "mixed AHU site/reference scenario");
    }

    public IReadOnlyDictionary<string,double> PreviousPpm => new ReadOnlyDictionary<string,double>(_ppm);
    public IReadOnlyDictionary<string,double> PreviousHumidityRatio => new ReadOnlyDictionary<string,double>(_x);
    public void UseAcceptedEvidenceArchive(AcceptedEvidenceArchive archive)
    {
        if(_completed.Count!=0)throw new InvalidOperationException("E4E2B: controller history must be fresh");
        _completed=new(archive);
    }
    public IReadOnlyList<HourReceipt> Completed => _completed.AsReadOnly();
    public IReadOnlyDictionary<string,double> RequiredOutdoorFractions(int preparedStep)
    {
        Hold(preparedStep==_next && !_pending.ContainsKey(preparedStep) &&
             !_pendingHigh.ContainsKey(preparedStep),"noncausal CO2 command read");
        var proposed=new Dictionary<string,bool>(StringComparer.Ordinal);
        var fraction=new Dictionary<string,double>(StringComparer.Ordinal);
        foreach(var (id,a) in _ahu)
        {
            var high=_high[id];
            if(a.Demand==H.DemandMode.SensorCo2Hysteresis)
            {
                if(a.Plant.ZoneIds.Any(z=>_ppm[z]>=a.Co2EnablePpm))high=true;
                else if(a.Plant.ZoneIds.All(z=>_ppm[z]<=a.Co2DisablePpm))high=false;
            }
            else high=false;
            proposed.Add(id,high);
            fraction.Add(id,high?a.DemandOutdoorFraction:a.Plant.MinimumOutdoorAirFraction);
        }
        // Do not commit _high here: downstream ISO / lighting convergence may fail.
        _pendingHigh.Add(preparedStep,proposed);
        return fraction;
    }

    private static bool plantSupportsPhysical(H.FrozenAhu a)=>a.Demand==H.DemandMode.SourceVerified&&a.Plant.MinimumOutdoorAirFraction==1&&a.Plant.PredictiveFrost is null&&a.Frost==H.FrostStrategy.SourceVerified;
    public (J.Demand Demand,bool Night) ResolvePhysicalNight(int yearHour,string id,J.Demand demand,IReadOnlyDictionary<string,double> previousAirC)
    {
        var s=_sources[id][yearHour];if(s.PhysicalNight is not {} p)return(demand,false);
        Hold((demand.FixedCavCalendar||demand.PhysicalVav is not null&&demand.VavAvailability is not null)&&demand.ZoneMinimumSupplyM3H.Count==1&&demand.RequiredOutdoorFraction==1,"night purge requires explicit single-zone CAV or VAV availability");
        var z=_ahu[id].Plant.ZoneIds.Single();
        if(!PhysicalOutdoorAirTreatment.NightActive(p,previousAirC[z],s.OutdoorAmbientC,demand.RequiredTotalSupplyM3H>0))return(demand,false);
        if(demand.PhysicalVav is not null)Hold(p.SupplyM3H<=demand.PhysicalVav[z].Control.MaximumSupplyM3H,"night flow exceeds VAV physical maximum");
        return(demand with{RequiredTotalSupplyM3H=p.SupplyM3H,ZoneMinimumSupplyM3H=new Dictionary<string,double>{{z,p.SupplyM3H}},VavAvailability=demand.PhysicalVav is null?null:new Dictionary<string,bool>{{z,true}}},true);
    }
    private static (HourSource Source,PhysicalOutdoorAirTreatment.GroundReceipt? Ground) ExecuteOutdoor(H.FrozenAhu a,HourSource s,J.Result n,double hours)
    {
        if(n.PhysicalNightPurge){Hold(s.PhysicalNight is {Available:true,VerifiedRecoveryBypass:true}&&(s.PhysicalGround is null||s.PhysicalNight.VerifiedGroundBypass)&&!n.CalendarOff&&n.RecirculationM3H==0&&Math.Abs(n.SupplyM3H-s.PhysicalNight.SupplyM3H)<=1e-3,"unverified night bypass or flow");return(s with{RecoveryControl=G.HeatRecoveryControl.Bypassed},null);}
        if(s.PhysicalGround is not {} p||n.CalendarOff)return(s,null);
        Hold(n.RecirculationM3H==0,"ground exchanger requires full outdoor-air path");
        var ground=PhysicalOutdoorAirTreatment.Ground(p,s.OutdoorAmbientC,s.OutdoorAmbientX,s.AmbientPressurePa,n.OutdoorIntakeM3H*a.Plant.AirDensityKgM3*hours,hours,a.Plant.AirSpecificHeatKwhKgK);
        return(s with{OutdoorPreconditionedC=ground.OutletC,VerifiedFrostInletC=ground.OutletC},ground);
    }

    public IReadOnlyDictionary<string,SupplyState> PrepareHour(int step,
        IReadOnlyDictionary<string,double> previousAirTemperatureC,
        IReadOnlyDictionary<string,J.Result> network,
        IReadOnlyDictionary<string,double> commandedFraction,double durationHours)
    {
        Hold(step==_next&&!_pending.ContainsKey(step),"noncausal AHU hour");
        Hold(network.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(_ahu.Keys) &&
             commandedFraction.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(_ahu.Keys),
             "incomplete coupled AHU network");
        Hold(previousAirTemperatureC.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(_zones.Keys),
            "previous-hour ISO temperature missing");
        Valid(durationHours,"ISO duration",true);
        var hour=(step-_initialization+_annual)%_annual;
        var output=new Dictionary<string,SupplyState>(StringComparer.Ordinal);
        foreach(var (id,a) in _ahu)
        {
            var plant=a.Plant;var (s,ground)=ExecuteOutdoor(a,_sources[id][hour],network[id],durationHours);var actual=network[id];
            var recoveryControl=ResolveRecoveryControl(a,s);
            if(actual.PhysicalNightPurge)Hold(PhysicalOutdoorAirTreatment.NightActive(s.PhysicalNight!,previousAirTemperatureC[a.Plant.ZoneIds.Single()],s.OutdoorAmbientC,false),"night purge outside accepted thermal criteria");
            Hold(actual.AhuId==id&&actual.Hour==hour&&actual.Scenario==s.Scenario,
                "network and AHU provenance mismatch");
            if(actual.CalendarOff)
            {
                Hold(a.Demand==H.DemandMode.SourceVerified&&plant.PredictiveFrost is null&&s.PassiveAirTreatment&&s.InterzoneAir.Count==0&&s.HeatingCoilKwh==0&&s.FrostElectricKwh==0&&s.HeatRecoveryAuxiliaryKwh==0&&s.ControlElectricKwh==0,"calendar OFF requires passive full-stop source, no standby, predictive frost or interzone transfer");
                Hold(actual.SupplyM3H==0&&actual.ExtractM3H==0&&actual.OutdoorIntakeM3H==0&&actual.RecirculationM3H==0&&actual.ExhaustM3H==0&&actual.TotalFanElectricKwh==0&&actual.Paths.Count==0,"invalid OFF network receipt");
                // Coordinates are weather reference only; no physical supply exists.
                output.Add(id,new SupplyState(id,hour,s.OutdoorAmbientC,s.OutdoorAmbientX,s.OutdoorAmbientC,s.OutdoorAmbientX,s.OutdoorCo2Ppm,false,0,0,0,0,0,0,0,0,"MODEL:STAGEJ2:CAV_CALENDAR_OFF"){CalendarOff=true,FullMoistAirChain=s.FullMoistAirChain});
                continue;
            }
            Hold(actual.OutdoorFraction+1e-7>=commandedFraction[id],"CO2 outdoor-air demand not executed");
            Hold(a.Frost!=H.FrostStrategy.VerifiedBypass ||
                 s.VerifiedFrostInletC>=a.FrostInletThresholdC ||
                 recoveryControl==G.HeatRecoveryControl.Bypassed,
                 "frost bypass not enforced");
            var q=actual.SupplyM3H;var qe=actual.ExtractM3H;var qo=actual.OutdoorIntakeM3H;
            var qex=actual.ExhaustM3H;
            Hold(q>0&&qe>0&&qo>=0,"invalid fan flow");
            var netTemperature=0d;var netHumidity=0d;var netH=0d;
            // Return plenum weights are the physical return flows, not the number of zones.
            var graph=CurrentNetworks[id] ?? throw new InvalidOperationException("EN16798-STAGE-J2 HOLD: network not registered");
            foreach(var zone in plant.ZoneIds)
            {
                var node=graph.Nodes.Single(n=>n.Kind==J.NodeKind.Zone&&n.ZoneId==zone);
                var r=graph.Ducts.Where(d=>d.Kind==J.PathKind.Return&&d.From==node.Id).Sum(d=>Math.Max(0,actual.Flow(d.Id)));
                CheckUnsaturated(previousAirTemperatureC[zone],_x[zone],s.AmbientPressurePa,
                    "previous zone air "+zone);
                netTemperature+=r*previousAirTemperatureC[zone];
                netHumidity+=r*_x[zone];
                netH+=r*G.MoistEnthalpy(plant.AirSpecificHeatKwhKgK,previousAirTemperatureC[zone],_x[zone]);
            }
            netTemperature/=qe;netHumidity/=qe;
            if(s.FullMoistAirChain){Hold(s.PassiveAirTreatment&&Math.Abs(s.OutdoorAmbientX-s.OutdoorPreconditionedX)<1e-10,"Exact chain requires passive outdoor inlet");netTemperature=G.TemperatureFromEnthalpy(plant.AirSpecificHeatKwhKgK,netH/qe,netHumidity);CheckUnsaturated(netTemperature,netHumidity,s.AmbientPressurePa,"return plenum");}
            var frostPlan=plant.PredictiveFrost is {} fm?E4E3D3RecoveryFrost.Prepare(fm,_ice.GetValueOrDefault(id,E4E3D3RecoveryFrost.Empty),s.TemperatureRecoveryEfficiency,s.OutdoorPreconditionedC,recoveryControl==G.HeatRecoveryControl.Bypassed):null;
            if(frostPlan?.Bypassed==true)recoveryControl=G.HeatRecoveryControl.Bypassed;
            var eta=frostPlan?.EffectiveEfficiency??s.TemperatureRecoveryEfficiency;
            var tRecovery=recoveryControl switch
            {
                G.HeatRecoveryControl.Bypassed=>s.OutdoorPreconditionedC,
                G.HeatRecoveryControl.Uncontrolled=>F.RecoveryUncontrolledC(s.OutdoorPreconditionedC,eta,netTemperature),
                G.HeatRecoveryControl.HeatingLimited=>F.RecoveryHeatingLimitedC(s.RecoveryTemperatureLimitC,s.OutdoorPreconditionedC,eta,netTemperature,s.VerifiedFrostInletC),
                G.HeatRecoveryControl.CoolingLimited=>F.RecoveryCoolingLimitedC(s.RecoveryTemperatureLimitC,s.OutdoorPreconditionedC,eta,netTemperature,s.VerifiedFrostInletC),
                _=>throw new InvalidOperationException("EN16798-STAGE-J2 HOLD: unsupported recovery mode")
            };
            var xRecovery=recoveryControl==G.HeatRecoveryControl.Bypassed?s.OutdoorPreconditionedX:
                F.RecoveryHumidity(s.OutdoorPreconditionedX,s.MoistureRecoveryEfficiency,netHumidity);
            var rho=plant.AirDensityKgM3;var cp=plant.AirSpecificHeatKwhKgK;
            var transferred=rho*cp*qo*(tRecovery-s.OutdoorPreconditionedC)*durationHours;
            var transferredMoisture=rho*qo*(xRecovery-s.OutdoorPreconditionedX)*durationHours;
            Hold(Math.Abs(transferred)<=rho*cp*Math.Min(qo,qex)*Math.Abs(netTemperature-s.OutdoorPreconditionedC)*durationHours+1e-8&&
                 Math.Abs(transferredMoisture)<=rho*Math.Min(qo,qex)*Math.Abs(netHumidity-s.OutdoorPreconditionedX)*durationHours+1e-8,
                 "passive heat/moisture recovery violates conservation");
            CheckUnsaturated(tRecovery,xRecovery,s.AmbientPressurePa,"heat/moisture recovery output");
            var mixT=F.MixTemperature(actual.OutdoorFraction,netTemperature,tRecovery);
            var mixX=F.MixHumidity(actual.OutdoorFraction,netHumidity,xRecovery);
            E4E3D3RecoveryFrost.Result? frostResult=null;
            if(s.FullMoistAirChain){mixT=G.TemperatureFromEnthalpy(cp,actual.OutdoorFraction*G.MoistEnthalpy(cp,tRecovery,xRecovery)+(1-actual.OutdoorFraction)*G.MoistEnthalpy(cp,netTemperature,netHumidity),mixX);if(frostPlan is not null)frostResult=E4E3D3RecoveryFrost.Execute(plant.PredictiveFrost!,frostPlan,cp,rho*qo*durationHours,rho*qex*durationHours,s.OutdoorPreconditionedC,s.OutdoorPreconditionedX,tRecovery,xRecovery,netTemperature,netHumidity,s.AmbientPressurePa,durationHours);else G.ExhaustWithDrain(cp,rho*qo*durationHours,rho*qex*durationHours,s.OutdoorPreconditionedC,s.OutdoorPreconditionedX,tRecovery,xRecovery,netTemperature,netHumidity,s.AmbientPressurePa,plant.RecoveryLiquidDrainVerified);}
            CheckUnsaturated(mixT,mixX,s.AmbientPressurePa,"mixed air");
            if(!s.PassiveAirTreatment)CheckUnsaturated(s.PostCoolingC,s.PostCoolingX,s.AmbientPressurePa,"post-cooling coil");
            Hold(s.PassiveAirTreatment || (s.PostCoolingC<=mixT+1e-8&&s.PostCoolingX<=mixX+1e-10&&
                 s.PostHumidifierX>=s.PostCoolingX-1e-10),
                 "cooling/dehumidification/humidification control infeasible");
            var postC=s.PassiveAirTreatment?mixT:s.PostCoolingC;
            var postX=s.PassiveAirTreatment?mixX:s.PostCoolingX;
            var humidX=s.PassiveAirTreatment?mixX:s.PostHumidifierX;
            var cool=En16798Part51NativeHourlyAhuEnergy.CoolingCoilKwh(rho,cp,q,mixT,postC,
                plant.EvaporationEnthalpyKwhKg,mixX,postX,durationHours);
            var water=En16798Part51NativeHourlyAhuEnergy.HumidificationWaterKg(q,rho,humidX,postX,durationHours);
            var humidDelta=s.SteamHumidifier?0:F.NonSteamHumidifierTemperatureChangeK(
                plant.EvaporationEnthalpyKwhKg,cp,humidX,postX);
            var fanRise=actual.SupplyFanKwh*plant.SupplyFanHeatToAirFraction/(rho*(s.FullMoistAirChain?G.MoistCp(cp,humidX):cp)*q*durationHours);
            var supplyT=postC+s.HeatingCoilKwh/(rho*cp*q*durationHours)-humidDelta+fanRise;
            CheckUnsaturated(supplyT,humidX,s.AmbientPressurePa,"supply to ISO52016");
            var co2Return=0d;
            foreach(var zone in plant.ZoneIds)
            {
                var node=graph.Nodes.Single(n=>n.Kind==J.NodeKind.Zone&&n.ZoneId==zone);
                var r=graph.Ducts.Where(d=>d.Kind==J.PathKind.Return&&d.From==node.Id).Sum(d=>Math.Max(0,actual.Flow(d.Id)));
                co2Return+=r*_ppm[zone];
            }
            co2Return/=qe;
            var co2Supply=actual.OutdoorFraction*s.OutdoorCo2Ppm+(1-actual.OutdoorFraction)*co2Return;
            Hold(double.IsFinite(supplyT)&&double.IsFinite(co2Supply),"nonfinite mixed supply");
            output.Add(id,new SupplyState(id,hour,supplyT,humidX,mixT,mixX,
                co2Supply,_pendingHigh[step][id],commandedFraction[id],actual.OutdoorFraction,cool,s.HeatingCoilKwh,water,
                transferred,transferredMoisture,
                s.HeatRecoveryAuxiliaryKwh+s.FrostElectricKwh+s.ControlElectricKwh+(frostResult?.Frost.DefrostElectricKwh??0),
                "MODEL:STAGEJ2:PHYSICAL_NETWORK_AHU"){FullMoistAirChain=s.FullMoistAirChain,Ground=ground,PhysicalNightPurge=actual.PhysicalNightPurge,ExecutedRecoveryControl=recoveryControl!=_sources[id][hour].RecoveryControl?recoveryControl:null,DefrostElectricKwh=frostResult?.Frost.DefrostElectricKwh??0});
        }
        _pending.Add(step,new ReadOnlyDictionary<string,SupplyState>(output));
        return output;
    }

    // Resolved graph identity is attached once by the bridge; never dynamically authored.
    private readonly Dictionary<string,J.FrozenNetwork> CurrentNetworks=new(StringComparer.Ordinal);
    public void BindNetworks(IReadOnlyList<J.FrozenNetwork> networks)
    {
        Hold(_next==0&&CurrentNetworks.Count==0,"network identities already bound");
        Hold(networks.Select(n=>n.AhuId).ToHashSet(StringComparer.Ordinal).SetEquals(_ahu.Keys),"network AHU identities mismatch");
        foreach(var n in networks)
        {
            J.Validate(n);
            Hold(_ahu[n.AhuId].Plant.EquipmentSource==n.EquipmentSource &&
                 n.Nodes.Where(x=>x.Kind==J.NodeKind.Zone).Select(x=>x.ZoneId!).ToHashSet(StringComparer.Ordinal)
                    .SetEquals(_ahu[n.AhuId].Plant.ZoneIds),"frozen Zone Manager AHU topology differs");
            CurrentNetworks.Add(n.AhuId,n);
        }
    }

    /// <summary>Noncommitting same-hour vapor transport preview. The AHU has already
    /// been prepared from the causal controller state; the supply moisture ratio
    /// includes physical recovery, recirculation and humidification. This method
    /// uses exactly the same analytic well-mixed dry-air transport equation as
    /// ConfirmHour. No state is changed during thermohygrometric iteration.</summary>
    public double SourceAtmosphericPressurePa(int step,string zone)
    {
        Hold(step==_next && _pending.ContainsKey(step) && _zones.ContainsKey(zone),
            "source atmospheric pressure requested outside a pending zone hour");
        var id=_ahu.Single(k=>k.Value.Plant.ZoneIds.Contains(zone)).Key;
        return _sources[id][(step-_initialization+_annual)%_annual].AmbientPressurePa;
    }

    public double PreviewAuthoredHumidityRatio(int step,string zone,C.HourBoundary executed,double hours)=>PreviewAuthoredHumidityRatio(step,zone,executed,hours,0);
    public double PreviewAuthoredHumidityRatio(int step,string zone,C.HourBoundary executed,double hours,double signedSurfaceVaporKg)
    {
        Hold(step==_next && _pending.ContainsKey(step),"missing pending humidity source");
        var id=_ahu.Single(k=>k.Value.Plant.ZoneIds.Contains(zone)).Key;
        var source=_sources[id][(step-_initialization+_annual)%_annual];
        return PreviewZoneHumidityRatio(step,zone,executed,source.ZoneMoistureGenerationKgH[zone],hours,signedSurfaceVaporKg);
    }
    /// <summary>Trial with explicit recirculating-terminal condensate, not a negative occupancy
    /// generation or surface phase-change receipt. No state mutation.</summary>
    public double PreviewFanCoilHumidityRatio(int step,string zone,C.HourBoundary executed,double hours,double condensateKg)
    {
        Valid(condensateKg,"fan coil condensate kg");
        return PreviewAuthoredHumidityRatio(step,zone,executed,hours,-condensateKg);
    }
    public (double BaseRatio,double RatioPerKg,double PressurePa) PredictiveSurfaceHumidityBoundary(int step,string zone,C.HourBoundary executed,double hours)
    {
        Hold(step==_next && _pending.ContainsKey(step),"missing pending predictive humidity source");
        var id=_ahu.Single(k=>k.Value.Plant.ZoneIds.Contains(zone)).Key;
        var source=_sources[id][(step-_initialization+_annual)%_annual];
        var x=PreviewZoneHumidityRatioCore(step,zone,executed,source.ZoneMoistureGenerationKgH[zone],hours,0,out var sensitivity);
        return (x,sensitivity,source.AmbientPressurePa);
    }
    public sealed record DryCoilBoundary(SupplyState Passive,double AirCapacityKwhPerK,double DewPointC)
    { public double DryMassKg {get;init;} public double EvaporationKwhKg {get;init;} public double PressurePa {get;init;} public double SensibleCapacityKwhPerK=>Passive.CalendarOff?0:Passive.FullMoistAirChain?DryMassKg*G.MoistCp(AirCapacityKwhPerK/DryMassKg,Passive.MixedX):AirCapacityKwhPerK; }
    public bool ServesZone(string ahu,string zone)=>_ahu.TryGetValue(ahu,out var a)&&a.Plant.ZoneIds.Contains(zone);
    public double DryAirSpecificHeatJPerKgK(string zone)=>_ahu.Single(x=>x.Value.Plant.ZoneIds.Contains(zone)).Value.Plant.AirSpecificHeatKwhKgK*3600000;
    public double DryAirReferenceDensityKgM3(string zone)=>_ahu.Single(x=>x.Value.Plant.ZoneIds.Contains(zone)).Value.Plant.AirDensityKgM3;
    public IReadOnlyDictionary<string,DryCoilBoundary> DryCoilBoundaries(int step,IReadOnlyDictionary<string,J.Result> network,double hours)
    {
        Hold(_pending.ContainsKey(step),"Missing passive coil boundary");
        return _pending[step].ToDictionary(x=>x.Key,x=>new DryCoilBoundary(x.Value,_ahu[x.Key].Plant.AirDensityKgM3*_ahu[x.Key].Plant.AirSpecificHeatKwhKgK*network[x.Key].SupplyM3H*hours,DewPointCelsius(x.Value.MixedX,_sources[x.Key][(step-_initialization+_annual)%_annual].AmbientPressurePa)){DryMassKg=_ahu[x.Key].Plant.AirDensityKgM3*network[x.Key].SupplyM3H*hours,EvaporationKwhKg=_ahu[x.Key].Plant.EvaporationEnthalpyKwhKg,PressurePa=_sources[x.Key][(step-_initialization+_annual)%_annual].AmbientPressurePa},StringComparer.Ordinal);
    }
    public IReadOnlyDictionary<string,SupplyState> ApplyDryCoils(int step,IReadOnlyDictionary<string,DryCoilBoundary> baseline,IReadOnlyDictionary<string,double> signedKwh)
    {
        Hold(step==_next&&_pending.ContainsKey(step)&&baseline.Keys.ToHashSet().SetEquals(_ahu.Keys)&&signedKwh.Keys.All(baseline.ContainsKey),"Invalid dry coil trial");
        var result=baseline.ToDictionary(x=>x.Key,x=>{var b=x.Value;var q=signedKwh.GetValueOrDefault(x.Key);if(b.Passive.CalendarOff||b.Passive.PhysicalNightPurge){Hold(q==0,"nonzero coil energy while calendar OFF or night purge");return b.Passive;}var post=b.Passive.MixedC+Math.Min(0,q)/b.SensibleCapacityKwhPerK;var supply=b.Passive.SupplyC+q/b.SensibleCapacityKwhPerK;Hold(double.IsFinite(q)&&post>=b.DewPointC-1e-8,"Dry coil condensation limit");CheckUnsaturated(supply,b.Passive.MixedX,_sources[x.Key][(step-_initialization+_annual)%_annual].AmbientPressurePa,"dry coil supply");return b.Passive with {SupplyC=supply,HeatingCoilKwh=Math.Max(0,q),CoolingCoilKwh=Math.Max(0,-q),ExecutedPostCoolingC=b.Passive.FullMoistAirChain?post:null};},StringComparer.Ordinal);
        _pending[step]=new ReadOnlyDictionary<string,SupplyState>(result);return _pending[step];
    }
    // Only source-owned, explicitly computed treatment states. Native ConfirmHour
    // independently reconstructs sensible and latent loads from these coordinates.
    public IReadOnlyDictionary<string,SupplyState> ApplyMoistTreatment(int step,IReadOnlyDictionary<string,SupplyState> states)
    {
        Hold(step==_next&&_pending.ContainsKey(step)&&states.Keys.ToHashSet().SetEquals(_ahu.Keys),"Invalid moist treatment trial");
        foreach(var (id,v) in states){var original=_pending[step][id];Hold(original.CalendarOff==v.CalendarOff&&original.PhysicalNightPurge==v.PhysicalNightPurge&&original.Ground==v.Ground&&(!(original.CalendarOff||original.PhysicalNightPurge)||v==original),"cannot condition air while calendar OFF");CheckUnsaturated(v.SupplyC,v.SupplyX,_sources[id][(step-_initialization+_annual)%_annual].AmbientPressurePa,"moist supply");}
        _pending[step]=new ReadOnlyDictionary<string,SupplyState>(states.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.Ordinal));return _pending[step];
    }
    public void RequirePassiveHour(int step,double outdoorC)
    {
        Hold(step==_next && _pending.ContainsKey(step),"missing pending AHU source");
        foreach(var id in _ahu.Keys)
        {
            var s=_sources[id][(step-_initialization+_annual)%_annual];
            Hold(s.PassiveAirTreatment && s.InterzoneAir.Count==0 && Math.Abs(s.OutdoorAmbientC-outdoorC)<1e-8,"only explicitly passive AHU, matching weather and no advective interzone transfers admitted");
        }
    }
    public static double DewPointCelsius(double ratio,double pressure)
    {
        Hold(double.IsFinite(ratio)&&ratio>=0,"invalid humidity ratio");
        // Conservative lower correlation bound, never extrapolate to colder dew points.
        if(ratio<=SaturationHumidityRatio(-20,pressure))return -20;
        Hold(ratio<=SaturationHumidityRatio(50,pressure),"dew point outside correlation range");
        double lo=-20,hi=50;
        for(int i=0;i<60;i++){var mid=(lo+hi)/2;if(SaturationHumidityRatio(mid,pressure)<ratio)lo=mid;else hi=mid;}
        return hi;
    }

    public double PreviewZoneHumidityRatio(int step,string zone,C.HourBoundary executed,
        double replacementGenerationKgH,double durationHours,double signedSurfaceVaporKg=0d)
        =>PreviewZoneHumidityRatioCore(step,zone,executed,replacementGenerationKgH,durationHours,signedSurfaceVaporKg,out _);
    private double PreviewZoneHumidityRatioCore(int step,string zone,C.HourBoundary executed,
        double replacementGenerationKgH,double durationHours,double signedSurfaceVaporKg,out double ratioPerKg)
    {
        Hold(step==_next && _pending.ContainsKey(step),"no pending AHU state for humidity preview");
        Hold(_zones.ContainsKey(zone),"unknown zone in humidity preview");
        Hold(double.IsFinite(replacementGenerationKgH)&&replacementGenerationKgH>=0,
            "replacement moisture generation must be finite and non-negative");
        Valid(durationHours,"preview duration",true);
        Hold(double.IsFinite(signedSurfaceVaporKg),"surface vapor flux not finite");
        var id=_ahu.Single(k=>k.Value.Plant.ZoneIds.Contains(zone)).Key;
        var hour=(step-_initialization+_annual)%_annual;
        var s=_sources[id][hour];var supply=_pending[step][id];
        var incoming=executed.Airflow.Receipts.Sum(k=>Math.Max(0,k.SignedMassKgH));
        var outgoing=executed.Airflow.Receipts.Sum(k=>Math.Max(0,-k.SignedMassKgH));
        var interIn=0d;var interOut=0d;var interWater=0d;
        foreach(var edge in s.InterzoneAir)
        {
            if(edge.ToZone==zone){interIn+=edge.DryAirKgPerHour;interWater+=edge.DryAirKgPerHour*_x[edge.FromZone];}
            if(edge.FromZone==zone)interOut+=edge.DryAirKgPerHour;
        }
        Hold(Close(incoming+interIn,outgoing+interOut),"preview dry air mass nonconservation");
        var mechanical=executed.Airflow.Receipts.Where(k=>k.Category==V.PathCategory.MechanicalSupply)
            .Sum(k=>Math.Max(0,k.SignedMassKgH));
        var otherIn=incoming-mechanical;
        var airMass=_zones[zone].VolumeM3*_zones[zone].DryAirDensityKgM3;
        var forcing=mechanical*supply.SupplyX+otherIn*s.OutdoorAmbientX+interWater+
            replacementGenerationKgH+signedSurfaceVaporKg/durationHours;
        var totalOut=outgoing+interOut;
        var old=_x[zone];double next;ratioPerKg=1/airMass;
        if(totalOut>1e-12)
        {
            var x=totalOut*durationHours/airMass;
            var phi=x<1e-4?1-x/2+x*x/6-x*x*x/24+x*x*x*x/120:(1-Math.Exp(-x))/x;
            ratioPerKg=phi/airMass;
            next=old+(forcing-totalOut*old)/airMass*durationHours*phi;
        }
        else next=old+forcing/airMass*durationHours;
        Hold(double.IsFinite(next)&&next>=0&&next<.1,"preview humidity outside physical domain");
        return next;
    }

    public HourReceipt ConfirmHour(int step,IReadOnlyDictionary<string,J.Result> network,
        IReadOnlyDictionary<string,C.HourBoundary> executed,
        IReadOnlyDictionary<string,double> previousTemperatureC,double durationHours,
        IReadOnlyDictionary<string,double> currentAirTemperatureC,
        IReadOnlyDictionary<string,double>? zoneSurfaceWaterToVaporKg=null,
        IReadOnlyDictionary<string,double>? replacementZoneMoistureGenerationKgH=null) => ConfirmHour(step,network,executed,previousTemperatureC,durationHours,currentAirTemperatureC,zoneSurfaceWaterToVaporKg,replacementZoneMoistureGenerationKgH,null);
    public HourReceipt ConfirmHour(int step,IReadOnlyDictionary<string,J.Result> network,IReadOnlyDictionary<string,C.HourBoundary> executed,IReadOnlyDictionary<string,double> previousTemperatureC,double durationHours,IReadOnlyDictionary<string,double> currentAirTemperatureC,IReadOnlyDictionary<string,double>? zoneSurfaceWaterToVaporKg,IReadOnlyDictionary<string,double>? replacementZoneMoistureGenerationKgH,IReadOnlyDictionary<string,ZoneLatentSurfaceCoupling.Impact>? surfaceImpacts)
        =>ConfirmHour(step,network,executed,previousTemperatureC,durationHours,currentAirTemperatureC,zoneSurfaceWaterToVaporKg,replacementZoneMoistureGenerationKgH,surfaceImpacts,null);
    public HourReceipt ConfirmHour(int step,IReadOnlyDictionary<string,J.Result> network,IReadOnlyDictionary<string,C.HourBoundary> executed,IReadOnlyDictionary<string,double> previousTemperatureC,double durationHours,IReadOnlyDictionary<string,double> currentAirTemperatureC,IReadOnlyDictionary<string,double>? zoneSurfaceWaterToVaporKg,IReadOnlyDictionary<string,double>? replacementZoneMoistureGenerationKgH,IReadOnlyDictionary<string,ZoneLatentSurfaceCoupling.Impact>? surfaceImpacts,IReadOnlyDictionary<string,double>? fanCoilCondensateKg)
    {
        if(fanCoilCondensateKg is not null)
        {
            Hold(fanCoilCondensateKg.Keys.All(_zones.ContainsKey)&&zoneSurfaceWaterToVaporKg is null&&surfaceImpacts is null,"fan coil vapor sink requires known zone owners and no competing surface iteration");
            foreach(var mass in fanCoilCondensateKg.Values)Valid(mass,"fan coil condensate kg");
        }
        if(replacementZoneMoistureGenerationKgH is not null)
        {
            Hold(replacementZoneMoistureGenerationKgH.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(_zones.Keys),
                "human moisture replacement must cover each zone exactly once");
            foreach(var value in replacementZoneMoistureGenerationKgH.Values)
                Valid(value,"dynamic replaced zone moisture kg/h");
        }
        Hold(currentAirTemperatureC.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(_zones.Keys),
            "executed ISO current-hour zone temperature states missing");
        Hold(zoneSurfaceWaterToVaporKg is null ||
            zoneSurfaceWaterToVaporKg.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(_zones.Keys),
            "surface latent source missing ISO zone identities");
        if(step!=_next || !_pending.TryGetValue(step,out var supplies))
            throw new InvalidOperationException("EN16798-STAGE-J2 HOLD: no pending same-hour AHU state");
        Hold(executed.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(_zones.Keys),"executed zone receipts incomplete");
        var hour=(step-_initialization+_annual)%_annual;
        var ppmNext=new Dictionary<string,double>(StringComparer.Ordinal);
        var xNext=new Dictionary<string,double>(StringComparer.Ordinal);
        double maxCo2=0,maxX=0,fan=0,heat=0,cool=0,aux=0;
        var highNext=new Dictionary<string,bool>(StringComparer.Ordinal);
        var deviceFan=new Dictionary<string,double>(StringComparer.Ordinal);
        var thermal=new Dictionary<string,ThermalOperation>(StringComparer.Ordinal);
        var vaporStorage=new Dictionary<string,double>(StringComparer.Ordinal);
        var moistBalances=new Dictionary<string,G.MoistAirBalance>(StringComparer.Ordinal);
        foreach(var (id,a) in _ahu)
        {
            var plant=a.Plant;var n=network[id];var (s,ground)=ExecuteOutdoor(a,_sources[id][hour],n,durationHours);var supply=supplies![id];Hold(supply.Ground==ground&&supply.PhysicalNightPurge==n.PhysicalNightPurge,"outdoor treatment receipt changed");
            var zones=new List<G.ZoneHour>();
            var graph=CurrentNetworks[id];
            foreach(var zone in plant.ZoneIds)
            {
                var node=graph.Nodes.Single(x=>x.Kind==J.NodeKind.Zone&&x.ZoneId==zone);
                var supplied=graph.Ducts.Where(d=>d.Kind==J.PathKind.TerminalVav&&d.To==node.Id).Sum(d=>Math.Max(0,n.Flow(d.Id)));
                zones.Add(new G.ZoneHour(zone,executed[zone],previousTemperatureC[zone],_x[zone],
                    Math.Min(supplied,supply.MinimumOutdoorFraction*supplied),s.IndependentSource));
            }
            if(supply.CalendarOff)
            {
                Hold(n.CalendarOff&&n.TotalFanElectricKwh==0&&supply.HeatingCoilKwh==0&&supply.CoolingCoilKwh==0&&supply.HumidifierWaterKg==0,"nonzero treatment during calendar OFF");
                var offZones=I.TransportOff(plant.ZoneIds.Select(z=>_zones[z]).ToArray(),plant.ZoneIds.ToDictionary(z=>z,z=>_ppm[z],StringComparer.Ordinal),zones,s.ZoneCo2Generation,s.OutdoorCo2Ppm,durationHours,hour);
                foreach(var zr in offZones){ppmNext.Add(zr.ZoneId,zr.EndPpm);maxCo2=Math.Max(maxCo2,Math.Abs(zr.ResidualKg));}
                highNext.Add(id,false);
                foreach(var f in graph.Fans)Hold(deviceFan.TryAdd(id+"|"+f.Id,0),"duplicate fan device ledger identity");
                thermal.Add(id,new ThermalOperation(id,s.Scenario,hour,0,0,0,0,0,0,0,0,0,"MODEL:EN16798-5-1:J2:CALENDAR_OFF:"+id));
            }
            else
            {
            var hp=new G.PlantHour(id,plant.EquipmentSource,s.Scenario,hour,n.OutdoorIntakeM3H,
                n.RecirculationM3H,n.ExhaustM3H,s.OutdoorAmbientC,s.OutdoorPreconditionedC,
                s.OutdoorPreconditionedX,ground?.SignedHeatKwh??(plant.AirDensityKgM3*plant.AirSpecificHeatKwhKgK*
                    n.OutdoorIntakeM3H*(s.OutdoorPreconditionedC-s.OutdoorAmbientC)*durationHours),
                s.TemperatureRecoveryEfficiency,s.MoistureRecoveryEfficiency,ResolveRecoveryControl(a,s),
                s.RecoveryTemperatureLimitC,s.VerifiedFrostInletC,a.ControlEvidence,
                supply.ExecutedPostCoolingC??(s.PassiveAirTreatment?supply.MixedC-supply.CoolingCoilKwh/(plant.AirDensityKgM3*plant.AirSpecificHeatKwhKgK*n.SupplyM3H*durationHours):s.PostCoolingC),supply.ExecutedPostCoolingX??(s.PassiveAirTreatment?supply.MixedX:s.PostCoolingX),supply.SupplyX,supply.ExecutedSteam??s.SteamHumidifier,
                supply.HeatingCoilKwh,supply.CoolingCoilKwh,supply.HumidifierWaterKg,
                s.HeatRecoveryAuxiliaryKwh,s.FrostElectricKwh,s.ControlElectricKwh,
                n.SupplyFanKwh,n.ExtractFanKwh,s.IndependentSource){PhysicalGround=ground,CondensateDrainCelsius=supply.CondensateDrainCelsius,HumidifierFeedWaterCelsius=supply.HumidifierFeedWaterCelsius,HumidifierAfterHeating=supply.HumidifierAfterHeating,FullMoistAirChain=s.FullMoistAirChain,AmbientPressurePa=s.AmbientPressurePa,OutdoorAmbientX=s.OutdoorAmbientX,HumidifierPreheatElectricKwh=supply.HumidifierPreheatElectricKwh,AtomizationPump=supply.AtomizationPump,PreviousFrost=plant.PredictiveFrost is null?null:_ice.GetValueOrDefault(id,E4E3D3RecoveryFrost.Empty)};
            var hInput=new I.HourInput(hp,zones,s.ZoneCo2Generation,s.InterzoneAir,
                s.OutdoorCo2Ppm,durationHours,s.IndependentSource,n);
            // Stage I owns exactly the zones of this AHU, not the complete
            // building roster. Every AHU reads the same preceding accepted state.
            IReadOnlyDictionary<string,double> priorPpm=_ahu.Count==1?_ppm:
                plant.ZoneIds.ToDictionary(z=>z,z=>_ppm[z],StringComparer.Ordinal);
            var result=I.Step(a,plant.ZoneIds.Select(z=>_zones[z]).ToArray(),
                priorPpm,_high[id],hInput);
            if(result.PhysicalAhu.MoistBalance is { } balance){Hold(Close(balance.MixedC,supply.MixedC)&&Close(balance.MixedX,supply.MixedX),"Exact AHU mixed-state mismatch");Hold(Close(balance.Frost?.DefrostElectricKwh??0,supply.DefrostElectricKwh),"Defrost preview/accepted electricity mismatch");moistBalances.Add(id,balance);}
            highNext.Add(id,result.HighCo2Demand);
            Hold(result.HighCo2Demand==supply.HighCo2Demand&&
                 Close(result.PhysicalAhu.FinalSupplyC,supply.SupplyC)&&
                 Close(result.SupplyCo2Ppm,supply.SupplyCo2Ppm),
                 "executed CO2/plant state diverges from pre-ISO AHU state");
            foreach(var zr in result.Zones)
            {
                ppmNext.Add(zr.ZoneId,zr.EndPpm);
                maxCo2=Math.Max(maxCo2,Math.Abs(zr.ResidualKg));
            }
            foreach(var f in graph.Fans)
            {
                var q=n.Paths.Single(x=>x.Id==f.Id);
                Valid(q.ElectricKwh,"native fan device electricity");
                Hold(deviceFan.TryAdd(id+"|"+f.Id,q.ElectricKwh),
                    "duplicate fan device ledger identity");
            }
            Hold(Close(graph.Fans.Sum(f=>n.Paths.Single(x=>x.Id==f.Id).ElectricKwh),
                       n.TotalFanElectricKwh),
                 "fan device electricity differs from physical working point");
            fan+=n.TotalFanElectricKwh;
            // Coil service has one source: the already executed Stage G/J.2
            // thermodynamic chain. In particular, latent dehumidification is
            // ALREADY included in CoolingCoilKwh and must not be added again.
            var dryMass=n.SupplyM3H*plant.AirDensityKgM3*durationHours;
            var postCoolingX=supply.ExecutedPostCoolingX??(s.PassiveAirTreatment?supply.MixedX:s.PostCoolingX);
            var condensate=dryMass*Math.Max(0,supply.MixedX-postCoolingX);
            var fanHeat=n.SupplyFanKwh*plant.SupplyFanHeatToAirFraction;
            var evaporationEnergy=supply.HumidifierWaterKg*plant.EvaporationEnthalpyKwhKg;
            if(supply.HumidifierFeedWaterCelsius is double feed){var tHum=supply.SupplyC-fanHeat/(dryMass*G.MoistCp(plant.AirSpecificHeatKwhKgK,supply.SupplyX));evaporationEnergy=supply.HumidifierWaterKg*((supply.ExecutedSteam==true?G.SteamEnthalpy:(2501.0+1.86*tHum)/3600)-G.LiquidEnthalpy(feed));}
            Hold(Close(condensate,dryMass*(supply.MixedX-postCoolingX)) &&
                 (supply.CondensateDrainCelsius.HasValue||supply.CoolingCoilKwh+1e-8>=
                    condensate*plant.EvaporationEnthalpyKwhKg) &&
                 double.IsFinite(evaporationEnergy) && evaporationEnergy>=0,
                 "latent cooling/condensate balance not closed");
            var t=new ThermalOperation(id,s.Scenario,hour,
                supply.HeatingCoilKwh,supply.CoolingCoilKwh,condensate,
                supply.HumidifierWaterKg,(supply.ExecutedSteam??s.SteamHumidifier)?evaporationEnergy:0,
                (supply.ExecutedSteam??s.SteamHumidifier)?0:evaporationEnergy,
                supply.RecoverySensibleKwh,supply.RecoveryMoistureKg,fanHeat,
                "MODEL:EN16798-5-1:J2:EXECUTED:"+id);
            Hold(thermal.TryAdd(id,t),"duplicate AHU thermal operation");
            heat+=supply.HeatingCoilKwh;cool+=supply.CoolingCoilKwh;aux+=supply.AuxiliaryElectricKwh;
            }
            // Humidity mixing follows the SAME executed dry-air EN7 flows as CO2.
            foreach(var z in plant.ZoneIds)
            {
                var b=executed[z].Airflow;
                var incoming=b.Receipts.Sum(p=>Math.Max(0,p.SignedMassKgH));
                var outgoing=b.Receipts.Sum(p=>Math.Max(0,-p.SignedMassKgH));
                var interIn=0d;var interOut=0d;var interWater=0d;
                foreach(var edge in s.InterzoneAir)
                {
                    if(edge.ToZone==z){interIn+=edge.DryAirKgPerHour;interWater+=edge.DryAirKgPerHour*_x[edge.FromZone];}
                    if(edge.FromZone==z)interOut+=edge.DryAirKgPerHour;
                }
                Hold(Close(incoming+interIn,outgoing+interOut),"humidity network not mass-conserving: "+z);
                var mechanical=b.Receipts.Where(p=>p.Category==V.PathCategory.MechanicalSupply)
                    .Sum(p=>Math.Max(0,p.SignedMassKgH));
                var otherIn=incoming-mechanical;
                var airMass=_zones[z].VolumeM3*_zones[z].DryAirDensityKgM3;
                var latentKg=zoneSurfaceWaterToVaporKg?.GetValueOrDefault(z)??0d;
                Hold(double.IsFinite(latentKg),"surface vapor source not finite");
                var forcing=mechanical*supply.SupplyX+otherIn*s.OutdoorAmbientX+
                    interWater+(replacementZoneMoistureGenerationKgH?.GetValueOrDefault(z)??s.ZoneMoistureGenerationKgH[z])+latentKg/durationHours;
                if(fanCoilCondensateKg is not null)forcing-=fanCoilCondensateKg.GetValueOrDefault(z)/durationHours;
                var totalOut=outgoing+interOut;
                var old=_x[z];double next,integral;
                if(totalOut>1e-12)
                {
                    var x=totalOut*durationHours/airMass;
                    var phi=x<1e-4?1-x/2+x*x/6-x*x*x/24+x*x*x*x/120:(1-Math.Exp(-x))/x;
                    var psi=x<1e-4?.5-x/6+x*x/24-x*x*x/120+x*x*x*x/720:(1-phi)/x;
                    var slope=(forcing-totalOut*old)/airMass;
                    next=old+slope*durationHours*phi;
                    integral=old*durationHours+slope*durationHours*durationHours*psi;
                }
                else
                {
                    var slope=forcing/airMass;
                    next=old+slope*durationHours;
                    integral=old*durationHours+0.5*slope*durationHours*durationHours;
                }
                Hold(double.IsFinite(next)&&next>=0&&next<.1,"unphysical humidity ratio: "+z);
                CheckUnsaturated(currentAirTemperatureC[z],next,s.AmbientPressurePa,
                    "ISO executed zone air "+z);
                Hold(vaporStorage.TryAdd(z,airMass*(next-old)),"duplicate zone water inventory");
                var residual=airMass*(next-old)-(forcing*durationHours-totalOut*integral);
                Hold(Math.Abs(residual)<1e-8*Math.Max(1,Math.Abs(forcing*durationHours)),
                    "humidity mass residual: "+z);
                maxX=Math.Max(maxX,Math.Abs(residual));xNext.Add(z,next);
            }
        }
        foreach(var (id,mb) in moistBalances)if(mb.Frost is {} fr)_ice[id]=fr.After;
        foreach(var (z,c) in ppmNext)_ppm[z]=c;
        foreach(var (z,x) in xNext)_x[z]=x;
        foreach(var (id,high) in highNext)_high[id]=high;
        _pendingHigh.Remove(step);
        _pending.Remove(step);_next++;
        var receipt=new HourReceipt(step,hour,supplies!,new ReadOnlyDictionary<string,double>(ppmNext),
            new ReadOnlyDictionary<string,double>(xNext),fan,heat,cool,aux,maxCo2,maxX,
            "CO2_HUMIDITY_MASS_CLOSED; G_AHU_SAME_PHYSICAL_FAN; H5057_H5050_POSTING_HOLD")
        { FanElectricityByDeviceKwh=new ReadOnlyDictionary<string,double>(deviceFan),
          ThermalByAhu=new ReadOnlyDictionary<string,ThermalOperation>(thermal),
          MoistAirByAhu=new ReadOnlyDictionary<string,G.MoistAirBalance>(moistBalances),
          ZoneVaporStorageChangeKg=new ReadOnlyDictionary<string,double>(vaporStorage), SurfacePhaseChangeByZone=surfaceImpacts, FanCoilCondensateByZoneKg=fanCoilCondensateKg is null?null:new ReadOnlyDictionary<string,double>(fanCoilCondensateKg.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.Ordinal)) };
        _completed.Add(receipt);
        return receipt;
    }

    /// <summary>Annual physical fan electricity reconciled to a unique, frozen
    /// AHU|fan identity. Prepared initialization hours are excluded. No H5050
    /// national row is created by this diagnostic.</summary>
    public IReadOnlyDictionary<string,double> AnnualFanByPhysicalDeviceKwh()
    {
        Hold(CompletedAnnualHours==_annual,"annual physical fan reconciliation requires a completed year");
        var result=new Dictionary<string,double>(StringComparer.Ordinal);
        foreach(var receipt in _completed.Where(r=>r.PreparedStep>=_initialization))
        foreach(var (physical,kwh) in receipt.FanElectricityByDeviceKwh)
        {
            Valid(kwh,"reconciled device electricity");
            result[physical]=result.GetValueOrDefault(physical)+kwh;
        }
        Hold(result.Count==_ahu.Values.Sum(a=>CurrentNetworks[a.Plant.AhuId].Fans.Count),
            "physical fan roster differs from AHU graph");
        Hold(Close(result.Values.Sum(),AnnualFanKwh),"per-fan electricity does not close with AHU electricity");
        return new ReadOnlyDictionary<string,double>(result);
    }

    /// <summary>Map the independently frozen Zone Manager equipment identities to
    /// Stage J's measured/calculated physical IDs. This is an EXCLUSIVE identity
    /// reconciliation, not a national energy posting. The caller owns validation
    /// of the actual H5057 component and its H5050 carrier/energy method.</summary>
    public IReadOnlyDictionary<string,double> ReconcileFrozenFanDevices(
        IReadOnlyDictionary<string,string> canonicalDeviceIdByPhysicalFan)
    {
        ArgumentNullException.ThrowIfNull(canonicalDeviceIdByPhysicalFan);
        var physical=AnnualFanByPhysicalDeviceKwh();
        Hold(physical.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(canonicalDeviceIdByPhysicalFan.Keys),
            "missing, extra or multiply assigned frozen physical fan identity");
        Hold(canonicalDeviceIdByPhysicalFan.Values.All(v=>!string.IsNullOrWhiteSpace(v)) &&
             canonicalDeviceIdByPhysicalFan.Values.Distinct(StringComparer.Ordinal).Count()==physical.Count,
            "canonical device ID is missing or claimed by multiple fans");
        var byDevice=physical.ToDictionary(k=>canonicalDeviceIdByPhysicalFan[k.Key],v=>v.Value,
            StringComparer.Ordinal);
        Hold(Close(byDevice.Values.Sum(),AnnualFanKwh),"canonical fan-energy allocation is not conservative");
        return new ReadOnlyDictionary<string,double>(byDevice);
    }

    /// <summary>Native Stage J.3 calendar projection of actual per-motor electricity.
    /// The resolved ISO52016 calendar, not Timestamp.Month or an equal 1/12 split,
    /// owns the month. The values are PHYSICAL, not a second national posting.</summary>
    public IReadOnlyDictionary<string,IVANCALC.Eaw.Core.Primitives.MonthlyValues<IVANCALC.Eaw.Core.Primitives.EnergyKWh>>
        FanMonthsByCanonicalDevice(IReadOnlyDictionary<string,string> frozenDeviceByPhysicalFan,
            IReadOnlyList<int> monthIndexOneBasedByPreparedHour)
    {
        Hold(CompletedAnnualHours==_annual,"monthly fan receipt requires completed physical year");
        Hold(monthIndexOneBasedByPreparedHour.Count==_initialization+_annual &&
             monthIndexOneBasedByPreparedHour.All(m=>m is >=1 and <=12),
             "resolved ISO source calendar missing or invalid");
        var annual=AnnualFanByPhysicalDeviceKwh();
        Hold(annual.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(frozenDeviceByPhysicalFan.Keys),
             "monthly frozen fan roster mismatch");
        Hold(frozenDeviceByPhysicalFan.Values.All(x=>!string.IsNullOrWhiteSpace(x)) &&
             frozenDeviceByPhysicalFan.Values.Distinct(StringComparer.Ordinal).Count()==annual.Count,
             "multiple motors claim one canonical device");
        var sums=frozenDeviceByPhysicalFan.Values.ToDictionary(x=>x,_=>new double[12],StringComparer.Ordinal);
        foreach(var r in _completed.Where(x=>x.PreparedStep>=_initialization))
        {
            var m=monthIndexOneBasedByPreparedHour[r.PreparedStep]-1;
            Hold(r.FanElectricityByDeviceKwh.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(annual.Keys),
                 "same-hour fan receipt device roster incomplete");
            foreach(var (physical,kwh) in r.FanElectricityByDeviceKwh)
            {
                Valid(kwh,"monthly physical fan electricity");
                sums[frozenDeviceByPhysicalFan[physical]][m]+=kwh;
            }
        }
        Hold(Close(sums.Values.Sum(v=>v.Sum()),AnnualFanKwh),
             "monthly source calendar lost physical fan electricity");
        return new ReadOnlyDictionary<string,IVANCALC.Eaw.Core.Primitives.MonthlyValues<IVANCALC.Eaw.Core.Primitives.EnergyKWh>>(
            sums.ToDictionary(x=>x.Key,
                x=>new IVANCALC.Eaw.Core.Primitives.MonthlyValues<IVANCALC.Eaw.Core.Primitives.EnergyKWh>(x.Value),
                StringComparer.Ordinal));
    }

    /// <summary>Physical AHU operations for the exact executed calendar.
    /// Never equate these useful loads with H5056/H5058 carrier inputs.</summary>
    public IReadOnlyList<ThermalOperation> ExecutedAnnualThermalOperations()
    {
        Hold(CompletedAnnualHours==_annual,"annual AHU useful-energy source incomplete");
        var result=new List<ThermalOperation>(_annual*_ahu.Count);
        foreach(var receipt in _completed.Where(r=>r.PreparedStep>=_initialization))
        {
            Hold(receipt.ThermalByAhu.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(_ahu.Keys),
                 "hourly AHU thermal roster incomplete");
            result.AddRange(receipt.ThermalByAhu.Values);
        }
        Hold(result.Count==_annual*_ahu.Count,"annual AHU thermal count mismatch");
        return result.AsReadOnly();
    }

    public int CompletedAnnualHours=>_completed.Count(r=>r.PreparedStep>=_initialization);
    public double AnnualFanKwh=>_completed.Where(r=>r.PreparedStep>=_initialization).Sum(r=>r.FanElectricKwh);
    public double AnnualHeatingCoilKwh=>_completed.Where(r=>r.PreparedStep>=_initialization).Sum(r=>r.CoilHeatingKwh);
    public double AnnualCoolingCoilKwh=>_completed.Where(r=>r.PreparedStep>=_initialization).Sum(r=>r.CoilCoolingKwh);
}
