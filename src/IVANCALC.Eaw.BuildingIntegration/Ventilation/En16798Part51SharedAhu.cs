using System.Collections.ObjectModel;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// Source-driven, one-physical-AHU plant operator for multiple thermal zones.
/// EN 16798-5-1: selected equations (39), (44), (36)-(38), (72), (80), (83), (84), (87).
/// EN 16798-7 remains the *only* owner of zone mechanical supply/extract receipts.
/// AHU outdoor intake, return-air recirculation, exhaust and equipment controls
/// MUST come independently from a frozen physical plant and hourly source.
/// Read-only energy provenance; no H5057/H5050 postings or inferred fan allocation.
/// This is NOT a multi-zone pressure-network or a full Annex C/D controller.
/// </summary>
public static class En16798Part51SharedAhu
{
    private static double Finite(double value,string label)
    { if(!double.IsFinite(value)) throw new ArgumentOutOfRangeException(label); return value; }
    private static double Nonneg(double value,string label)
    { if(!double.IsFinite(value)||value<0)throw new ArgumentOutOfRangeException(label); return value; }
    private static double Positive(double value,string label)
    { if(!double.IsFinite(value)||value<=0)throw new ArgumentOutOfRangeException(label); return value; }
    private static double Fraction(double value,string label)
    { if(!double.IsFinite(value)||value<0||value>1)throw new ArgumentOutOfRangeException(label); return value; }
    private static void Hold(bool ok,string reason)
    { if(!ok)throw new InvalidOperationException("HOLD: "+reason); }
    private static void Equal(double value,double expected,string label,double tolerance=1e-7)
    { Hold(double.IsFinite(value)&&Math.Abs(value-expected)<=tolerance*Math.Max(1,Math.Abs(expected)),label); }

    public enum HeatRecoveryControl { Uncontrolled, HeatingLimited, CoolingLimited, Bypassed }

    /// <summary>Static frozen AHU topology; no automatic ID invented from zone names.</summary>
    public sealed record Plant(string AhuId,string EquipmentSource,IReadOnlyList<string> ZoneIds,
        double AirDensityKgM3,double AirSpecificHeatKwhKgK,double EvaporationEnthalpyKwhKg,
        double SupplyFanPressurePa,double ExtractFanPressurePa,
        double SupplyFanEfficiency,double ExtractFanEfficiency,double SupplyFanHeatToAirFraction,
        double MinimumOutdoorAirFraction,bool VerifiedSharedReturnMixingPlenum=false)
    {
        // Explicit physical capability, not inferred from recovery efficiency.
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public bool RecoveryLiquidDrainVerified {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public E4E3D3RecoveryFrost.Model? PredictiveFrost {get;init;}
    }

    /// <summary>Source states: outside-air requirement comes from EN16798-1,
    /// physically supplied/extracted volume comes from EN16798-7 and executed ISO52016.
    /// Extract humidity and temperature must come from a known zone-air source.</summary>
    public sealed record ZoneHour(string ZoneId,En16798Part7Iso52016Coupling.HourBoundary Boundary,
        double ExtractAirTemperatureC,double ExtractHumidityRatioKgKg,
        double MinimumOutdoorVolumeM3H,string ZoneAirSource);

    /// <summary>One independently sourced plant hour, not a set of separate zone fan hours.
    /// SourceCoilHeat/Cool/Water and source electricity are check values, not new postings.
    /// OutdoorPreconditionerHeatKwh is thermal energy, not H5050 electricity.</summary>
    public sealed record PlantHour(string AhuId,string EquipmentSource,string Scenario,int Hour,
        double OutdoorIntakeM3H,double RecirculationM3H,double ExhaustM3H,
        double OutdoorAmbientC,double OutdoorPreconditionedC,double OutdoorPreconditionedX,
        double OutdoorPreconditionerHeatKwh,
        double TemperatureRecoveryEfficiency,double MoistureRecoveryEfficiency,
        HeatRecoveryControl RecoveryControl,double RecoveryTemperatureLimitC,
        double VerifiedFrostInletC,string ControlSource,
        double PostCoolingC,double PostCoolingX,double PostHumidifierX,
        bool SteamHumidifier,double ActualHeatingCoilKwh,
        double ActualCoolingCoilKwh,double ActualHumidifierWaterKg,
        double HeatRecoveryAuxiliaryKwh,double FrostElectricKwh,double ControlElectricKwh,
        double ActualSupplyFanElectricKwh,double ActualExtractFanElectricKwh,
        string HourSource) { [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public PhysicalOutdoorAirTreatment.GroundReceipt? PhysicalGround {get;init;} public double? CondensateDrainCelsius {get;init;} public double? HumidifierFeedWaterCelsius {get;init;} public bool FullMoistAirChain {get;init;} public double AmbientPressurePa {get;init;} public double OutdoorAmbientX {get;init;} [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public bool HumidifierAfterHeating {get;init;} [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public double HumidifierPreheatElectricKwh {get;init;} [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public E4E3D3RecoveryFrost.Inventory? PreviousFrost {get;init;} [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public HighPressureHumidifierPump.Receipt? AtomizationPump {get;init;} }
    public static double LiquidEnthalpy(double t)=>4.186/3600*t;
    public static double SteamEnthalpy=> (2501.0+1.86*100)/3600;
    public static double HumidifiedTemperature(double dryCp,double t,double x,double target,double feed,bool steam)=>(MoistEnthalpy(dryCp,t,x)+(target-x)*(steam?SteamEnthalpy:LiquidEnthalpy(feed))-2501.0/3600*target)/MoistCp(dryCp,target);
    public static double MoistCp(double dryCp,double x)=>dryCp+1.86/3600*x;
    public static double MoistEnthalpy(double dryCp,double t,double x)=>MoistCp(dryCp,x)*t+2501.0/3600*x;
    public static double WetCoolingKwh(double mass,double dryCp,double ti,double xi,double to,double xo,double drain)=>mass*(MoistEnthalpy(dryCp,ti,xi)-MoistEnthalpy(dryCp,to,xo)-(xi-xo)*4.186/3600*drain);

    public static double TemperatureFromEnthalpy(double cp,double h,double x)=>(h-2501.0/3600*x)/MoistCp(cp,x);
    public sealed record MoistAirBalance(double OutdoorDryKg,double ReturnDryKg,double SupplyDryKg,double ExhaustDryKg,
        double OutdoorC,double OutdoorX,double ReturnC,double ReturnX,double RecoveredC,double RecoveredX,double MixedC,double MixedX,
        double ExhaustC,double ExhaustX,double SupplyC,double SupplyX,double CondensateKg,double AddedWaterKg,
        double OutdoorKwh,double ReturnKwh,double SupplyKwh,double ExhaustKwh,double CondensateKwh,double FeedWaterKwh,
        double HeatingKwh,double CoolingKwh,double SteamElectricKwh,double SupplyFanHeatKwh,double UnallocatedFanAndAuxKwh,
        double DryAirResidualKg,double VaporResidualKg,double EnergyResidualKwh)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public RecoveryDrain? ExhaustRecoveryDrain {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public E4E3D3RecoveryFrost.Receipt? Frost {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public double HumidifierPreheatElectricKwh {get;init;}
    }
    public sealed record RecoveryDrain(double CondensateKg,double EnthalpyKwh,double DrainCelsius);
    public sealed record RecoveryExhaust(double C,double X,RecoveryDrain? Drain);
    // Exhaust-side equilibrium flash with no change to the authored recovered supply state.
    // Water removed from vapour leaves as liquid at the final exhaust temperature.
    // Subzero liquid/frost operation is deliberately not admitted.
    public static RecoveryExhaust ExhaustWithDrain(double cp,double outdoorMass,double exhaustMass,double outdoorC,double outdoorX,double recoveredC,double recoveredX,double returnC,double returnX,double pressure,bool verifiedLiquidDrain)
    {
        Hold(outdoorMass>=0&&exhaustMass>0,"Exact recovery requires positive exhaust mass");
        var x=returnX-outdoorMass/exhaustMass*(recoveredX-outdoorX);
        var h=MoistEnthalpy(cp,returnC,returnX)-outdoorMass/exhaustMass*(MoistEnthalpy(cp,recoveredC,recoveredX)-MoistEnthalpy(cp,outdoorC,outdoorX));
        var t=TemperatureFromEnthalpy(cp,h,x);
        Hold(double.IsFinite(x)&&x>=0,"Invalid exhaust vapour inventory");
        double Sat(double v)=>En16798Part51ClosedLoop.SaturationHumidityRatio(v,pressure);
        if(x<=Sat(t)+1e-8)return new(t,x,null);
        Hold(verifiedLiquidDrain,"Exhaust recovery requires explicit condensation/frost model");
        double Balance(double v){var xs=Math.Min(x,Sat(v));return MoistEnthalpy(cp,v,xs)+(x-xs)*LiquidEnthalpy(v)-h;}
        Hold(t>=0&&Balance(0)<=0,"Exhaust recovery frost model required: liquid drain cannot admit subzero exhaust");
        var lo=t;var hi=50d;
        Hold(Balance(lo)<=0&&Balance(hi)>=0,"Exhaust liquid equilibrium outside admitted correlation range");
        for(int i=0;i<80;i++){var mid=(lo+hi)/2;if(mid==lo||mid==hi)break;if(Balance(mid)>0)hi=mid;else lo=mid;}
        var end=(lo+hi)/2;var vapour=Math.Min(x,Sat(end));var mass=exhaustMass*(x-vapour);var drain=mass*LiquidEnthalpy(end);
        Hold(mass>=0&&Math.Abs(exhaustMass*h-exhaustMass*MoistEnthalpy(cp,end,vapour)-drain)<=1e-7,"Exhaust condensate enthalpy balance failed");
        return new(end,vapour,new(mass,drain,end));
    }
    public static (double C,double X) ExhaustState(double cp,double outdoorMass,double exhaustMass,double outdoorC,double outdoorX,double recoveredC,double recoveredX,double returnC,double returnX,double pressure)
    {
        Hold(outdoorMass>=0&&exhaustMass>0,"Exact recovery requires positive exhaust mass");
        var x=returnX-outdoorMass/exhaustMass*(recoveredX-outdoorX);
        var h=MoistEnthalpy(cp,returnC,returnX)-outdoorMass/exhaustMass*(MoistEnthalpy(cp,recoveredC,recoveredX)-MoistEnthalpy(cp,outdoorC,outdoorX));
        var t=TemperatureFromEnthalpy(cp,h,x);
        Hold(x>=0&&x<=En16798Part51ClosedLoop.SaturationHumidityRatio(t,pressure)+1e-8,"Exhaust recovery requires explicit condensation/frost model");return(t,x);
    }
    public sealed record Receipt(string AhuId,string Scenario,int Hour,
        double PlantSupplyM3H,double PlantExtractM3H,double OutdoorIntakeM3H,
        double RecirculationM3H,double ExhaustM3H,double OutdoorFraction,
        double ReturnC,double ReturnX,double RecoveredOutdoorC,double RecoveredOutdoorX,
        double MixedC,double MixedX,double FinalSupplyC,
        double FanSupplyElectricKwh,double FanExtractElectricKwh,
        double CoolingCoilKwh,double HeatingCoilKwh,double HumidifierWaterKg,
        double PreconditionerThermalKwh,double AuxiliaryElectricKwh,
        string Provenance)
    {
        public MoistAirBalance? MoistBalance {get;init;}
        public double TotalFanElectricKwh => FanSupplyElectricKwh+FanExtractElectricKwh;
    }

    public static Receipt Evaluate(Plant plant,PlantHour h,IReadOnlyList<ZoneHour> zones,double durationHours,
        En16798Part51AirNetwork.Result? physicalNetwork=null)
    {
        ArgumentNullException.ThrowIfNull(plant);ArgumentNullException.ThrowIfNull(h);
        ArgumentNullException.ThrowIfNull(zones);
        Hold(!string.IsNullOrWhiteSpace(plant.AhuId)&&!string.IsNullOrWhiteSpace(plant.EquipmentSource)&&
            (plant.EquipmentSource.StartsWith("MODEL:",StringComparison.Ordinal)||
             plant.EquipmentSource.StartsWith("MEASURED:",StringComparison.Ordinal)||
             plant.EquipmentSource.StartsWith("PRODUCT:",StringComparison.Ordinal)),
            "frozen plant identity and verified provenance required");
        Hold(plant.AhuId==h.AhuId&&plant.EquipmentSource==h.EquipmentSource,
            "plant identity/source mismatch");
        Hold(h.Hour>=0&&h.Hour<8784&&h.Scenario is "SITE" or "REFERENCE", "source hour/scenario invalid");
        Hold(!string.IsNullOrWhiteSpace(h.HourSource)&&!string.IsNullOrWhiteSpace(h.ControlSource),"physical/control sources required");
        Hold(plant.ZoneIds is {Count:>0}&&plant.ZoneIds.Distinct(StringComparer.Ordinal).Count()==plant.ZoneIds.Count,
            "AHU must have uniquely identified zones");
        Hold(zones.Count==plant.ZoneIds.Count&&zones.Select(z=>z.ZoneId).ToHashSet(StringComparer.Ordinal)
            .SetEquals(plant.ZoneIds),"incomplete or duplicate plant-zone topology");
        var rho=Positive(plant.AirDensityKgM3,nameof(plant.AirDensityKgM3));
        var cp=Positive(plant.AirSpecificHeatKwhKgK,nameof(plant.AirSpecificHeatKwhKgK));
        var evap=Positive(plant.EvaporationEnthalpyKwhKg,nameof(plant.EvaporationEnthalpyKwhKg));
        var duration=Positive(durationHours,nameof(durationHours));
        var supply=0d;var extract=0d;var returnTemperature=0d;var returnX=0d;var returnH=0d;var requiredOutside=0d;
        foreach(var zone in zones)
        {
            var b=zone.Boundary ?? throw new InvalidOperationException("HOLD: missing executed ISO air boundary");
            Hold(zone.ZoneId==b.Airflow.ZoneId&&h.Scenario==b.Airflow.Scenario&&h.Hour==b.Airflow.Hour,
                "zone/hour/scenario lineage differs from EN16798-7");
            Hold(!string.IsNullOrWhiteSpace(zone.ZoneAirSource),"independent return-zone air source missing");
            Equal(b.OutdoorTemperatureC,h.OutdoorAmbientC,"AHU outdoor climate vs executed ISO",1e-6);
            var qSlocal=Nonneg(b.Airflow.MechanicalSupplyM3H,"zone actual mechanical supply");
            var qElocal=Nonneg(b.Airflow.MechanicalExtractM3H,"zone actual mechanical extract");
            // Independently verify the EN7 local-state volume receipts.
            var receiptSupply=b.Airflow.Receipts.Where(r=>r.Category==En16798Part7Method1Expanded.PathCategory.MechanicalSupply)
                .Sum(r=>Math.Max(0,r.SignedVolumeM3H));
            var receiptExtract=b.Airflow.Receipts.Where(r=>r.Category==En16798Part7Method1Expanded.PathCategory.MechanicalExtract)
                .Sum(r=>Math.Max(0,-r.SignedVolumeM3H));
            Equal(receiptSupply,qSlocal,"zone physical supply category receipts");
            Equal(receiptExtract,qElocal,"zone physical extract category receipts");
            var massSupply=b.Airflow.Receipts.Where(r=>r.Category==En16798Part7Method1Expanded.PathCategory.MechanicalSupply)
                .Sum(r=>Math.Max(0,r.SignedMassKgH));
            var massExtract=b.Airflow.Receipts.Where(r=>r.Category==En16798Part7Method1Expanded.PathCategory.MechanicalExtract)
                .Sum(r=>Math.Max(0,-r.SignedMassKgH));
            // Stage J's hydraulic network expresses reference-volume flow at its
            // frozen density. EN7 reports local-state volumes that differ as zone
            // temperatures change. Dry-air MASS is authoritative; converting once
            // to common-reference volume avoids falsely equating local return m3
            // with network-reference m3. Legacy source-only mode remains unchanged.
            var qS=physicalNetwork is null?qSlocal:massSupply/rho;
            var qE=physicalNetwork is null?qElocal:massExtract/rho;
            Equal(massSupply,rho*qS,"mechanical supply dry-air mass: "+zone.ZoneId);
            Equal(massExtract,rho*qE,"mechanical extract dry-air mass: "+zone.ZoneId);
            supply+=qS;extract+=qE;
            returnTemperature+=qE*Finite(zone.ExtractAirTemperatureC,nameof(zone.ExtractAirTemperatureC));
            returnX+=qE*Nonneg(zone.ExtractHumidityRatioKgKg,nameof(zone.ExtractHumidityRatioKgKg));
            returnH+=qE*MoistEnthalpy(cp,zone.ExtractAirTemperatureC,zone.ExtractHumidityRatioKgKg);
            requiredOutside+=Nonneg(zone.MinimumOutdoorVolumeM3H,nameof(zone.MinimumOutdoorVolumeM3H));
        }
        Positive(supply,"physical plant supply");Positive(extract,"physical plant extract");
        returnTemperature/=extract;returnX/=extract;
        if(h.FullMoistAirChain)returnTemperature=TemperatureFromEnthalpy(cp,returnH/extract,returnX);
        var qO=Nonneg(h.OutdoorIntakeM3H,nameof(h.OutdoorIntakeM3H));
        var qR=Nonneg(h.RecirculationM3H,nameof(h.RecirculationM3H));
        var qEx=Nonneg(h.ExhaustM3H,nameof(h.ExhaustM3H));
        Hold(qR<=0 || zones.Count==1 || plant.VerifiedSharedReturnMixingPlenum,
            "multi-zone recirculation requires physically verified return-air mixing plenum");
        Equal(qO+qR,supply,"outdoor+recirculated flow must equal all zone supply");
        Equal(qEx+qR,extract,"exhaust+recirculated flow must equal all zone extract");
        Hold(qO+1e-7*Math.Max(1,supply)>=requiredOutside,"insufficient confirmed outdoor air for zones");
        var fraction=physicalNetwork?.CalendarIsolatedDuctIds is not null&&qR==0&&Math.Abs(qO-supply)<=1e-6?1:qO/supply;
        Hold(fraction+1e-8>=Fraction(plant.MinimumOutdoorAirFraction,nameof(plant.MinimumOutdoorAirFraction)),
            "minimum outdoor fraction not satisfied");
        var tOutdoor=Finite(h.OutdoorPreconditionedC,nameof(h.OutdoorPreconditionedC));
        var xOutdoor=Nonneg(h.OutdoorPreconditionedX,nameof(h.OutdoorPreconditionedX));
        var ambient=Finite(h.OutdoorAmbientC,nameof(h.OutdoorAmbientC));
        var preconditioning=rho*cp*qO*(tOutdoor-ambient)*duration;
        if(h.PhysicalGround is {} ground){
            Hold(h.FullMoistAirChain&&physicalNetwork is not null,"physical ground requires exact air chain");
            var independent=PhysicalOutdoorAirTreatment.Ground(new(ground.WallC,ground.UaWattsPerK,ground.Evidence),ambient,h.OutdoorAmbientX,h.AmbientPressurePa,rho*qO*duration,duration,cp);
            Equal(independent.OutletC,tOutdoor,"ground outlet");Equal(independent.HumidityRatio,xOutdoor,"ground humidity");Equal(independent.SignedHeatKwh,ground.SignedHeatKwh,"ground heat");
            preconditioning=independent.SignedHeatKwh;
        }
        Equal(h.OutdoorPreconditionerHeatKwh,preconditioning,"preconditioning heat receipt");
        var eta=Fraction(h.TemperatureRecoveryEfficiency,nameof(h.TemperatureRecoveryEfficiency));
        var etaX=Fraction(h.MoistureRecoveryEfficiency,nameof(h.MoistureRecoveryEfficiency));
        var verifiedFrost=Finite(h.VerifiedFrostInletC,nameof(h.VerifiedFrostInletC));
        var limit=Finite(h.RecoveryTemperatureLimitC,nameof(h.RecoveryTemperatureLimitC));
        var frostPlan=plant.PredictiveFrost is {} frostModel?E4E3D3RecoveryFrost.Prepare(frostModel,h.PreviousFrost??throw new InvalidOperationException("HOLD: missing previous frost inventory"),eta,tOutdoor,h.RecoveryControl==HeatRecoveryControl.Bypassed):null;
        Hold(frostPlan is null||h.FullMoistAirChain&&plant.RecoveryLiquidDrainVerified&&etaX==0&&h.RecoveryControl is HeatRecoveryControl.Uncontrolled or HeatRecoveryControl.Bypassed,"predictive frost requires exact sensible recovery and verified drainage");
        var executedControl=frostPlan?.Bypassed==true?HeatRecoveryControl.Bypassed:h.RecoveryControl;
        if(frostPlan is not null)eta=frostPlan.EffectiveEfficiency;
        double recovered=executedControl switch
        {
            HeatRecoveryControl.Uncontrolled=>En16798Part51StateChain.RecoveryUncontrolledC(tOutdoor,eta,returnTemperature),
            HeatRecoveryControl.HeatingLimited=>En16798Part51StateChain.RecoveryHeatingLimitedC(limit,tOutdoor,eta,returnTemperature,verifiedFrost),
            HeatRecoveryControl.CoolingLimited=>En16798Part51StateChain.RecoveryCoolingLimitedC(limit,tOutdoor,eta,returnTemperature,verifiedFrost),
            HeatRecoveryControl.Bypassed=>tOutdoor,
            _=>throw new InvalidOperationException("HOLD: unsupported heat recovery control branch")
        };
        // A passive heat/moisture exchanger cannot transfer more than the smaller
        // available outdoor/exhaust stream. Limit is a conservation check, not
        // a guessed correction to the normative recovery-efficiency formula.
        var maxSensible=rho*cp*Math.Min(qO,qEx)*Math.Abs(returnTemperature-tOutdoor)*duration;
        var actualSensible=rho*cp*qO*Math.Abs(recovered-tOutdoor)*duration;
        Hold(actualSensible<=maxSensible+1e-7*Math.Max(1,maxSensible),
            "HR temperature branch exceeds passive exchanger sensible capacity");
        var recoveredX=executedControl==HeatRecoveryControl.Bypassed ? xOutdoor:
            En16798Part51StateChain.RecoveryHumidity(xOutdoor,etaX,returnX);
        var maxMoisture=rho*Math.Min(qO,qEx)*Math.Abs(returnX-xOutdoor)*duration;
        var actualMoisture=rho*qO*Math.Abs(recoveredX-xOutdoor)*duration;
        Hold(actualMoisture<=maxMoisture+1e-7*Math.Max(1,maxMoisture),
            "HR moisture branch exceeds available exhaust-stream mass");
        var mixedC=En16798Part51StateChain.MixTemperature(fraction,returnTemperature,recovered);
        var mixedX=En16798Part51StateChain.MixHumidity(fraction,returnX,recoveredX);
        if(h.FullMoistAirChain){
            Hold(physicalNetwork is not null&&(h.PhysicalGround is not null||Math.Abs(tOutdoor-ambient)<1e-9)&&Math.Abs(xOutdoor-h.OutdoorAmbientX)<1e-10&&h.FrostElectricKwh==0,"Exact AHU chain requires passive outdoor inlet and physical network");
            mixedC=TemperatureFromEnthalpy(cp,fraction*MoistEnthalpy(cp,recovered,recoveredX)+(1-fraction)*MoistEnthalpy(cp,returnTemperature,returnX),mixedX);
        }
        var tCool=Finite(h.PostCoolingC,nameof(h.PostCoolingC));
        var xCool=Nonneg(h.PostCoolingX,nameof(h.PostCoolingX));
        var xHum=Nonneg(h.PostHumidifierX,nameof(h.PostHumidifierX));
        Hold(tCool<=mixedC+1e-8&&xCool<=mixedX+1e-10&&xHum>=xCool-1e-10,
            FormattableString.Invariant($"AHU coil direction or humidification inconsistent with calculated state: {h.AhuId}/{h.Hour}; dT={tCool-mixedC:R}; dX={xCool-mixedX:R}; dxHum={xHum-xCool:R}; terminalSupply={supply:R}; fanSupply={physicalNetwork?.SupplyM3H:R}"));
        Hold(h.CondensateDrainCelsius is null||(double.IsFinite(h.CondensateDrainCelsius.Value)&&h.CondensateDrainCelsius>=0&&h.CondensateDrainCelsius<=tCool+1e-8&&Math.Abs(xHum-xCool)<1e-10),"Invalid exact wet boundary");
        Hold(!h.FullMoistAirChain||h.CondensateDrainCelsius.HasValue||Math.Abs(xCool-mixedX)<1e-10,"Exact dehumidification requires liquid condensate enthalpy");
        var cooling=h.FullMoistAirChain||h.CondensateDrainCelsius.HasValue?WetCoolingKwh(rho*supply*duration,cp,mixedC,mixedX,tCool,xCool,h.CondensateDrainCelsius??tCool):En16798Part51NativeHourlyAhuEnergy.CoolingCoilKwh(rho,cp,supply,mixedC,tCool,evap,mixedX,xCool,duration);
        Hold(!h.HumidifierAfterHeating||(h.FullMoistAirChain&&h.HumidifierFeedWaterCelsius.HasValue&&h.HumidifierPreheatElectricKwh==0&&h.ActualCoolingCoilKwh==0&&Math.Abs(tCool-mixedC)<1e-8&&Math.Abs(xCool-mixedX)<1e-10),"Sequential humidification requires exact heating-only boundary");
        Hold(h.HumidifierFeedWaterCelsius is null||(double.IsFinite(h.HumidifierFeedWaterCelsius.Value)&&h.HumidifierFeedWaterCelsius>=0&&h.HumidifierFeedWaterCelsius<=100&&Math.Abs(tCool-mixedC)<1e-8&&Math.Abs(xCool-mixedX)<1e-10&&(h.HumidifierAfterHeating||h.CondensateDrainCelsius is null&&h.ActualHeatingCoilKwh==0)),"Exact humidification requires an isolated or explicitly sequential heating boundary");
        Hold(!h.FullMoistAirChain||h.HumidifierFeedWaterCelsius.HasValue||Math.Abs(xHum-xCool)<1e-10,"Exact humidification requires feed-water enthalpy");
        var postCp=h.FullMoistAirChain?MoistCp(cp,xHum):h.HumidifierFeedWaterCelsius.HasValue?MoistCp(cp,xHum):h.CondensateDrainCelsius.HasValue?MoistCp(cp,xCool):cp;
        var water=En16798Part51NativeHourlyAhuEnergy.HumidificationWaterKg(supply,rho,xHum,xCool,duration);
        Equal(h.ActualCoolingCoilKwh,cooling,"independent cooling-coil source");
        Equal(h.ActualHumidifierWaterKg,water,"independent humidifier water source");
        var humidDelta=h.SteamHumidifier?0:En16798Part51StateChain.NonSteamHumidifierTemperatureChangeK(evap,cp,xHum,xCool);
        var heating=Nonneg(h.ActualHeatingCoilKwh,nameof(h.ActualHeatingCoilKwh));
        var preheat=Nonneg(h.HumidifierPreheatElectricKwh,"humidifier preheat electricity");
        Hold(preheat==0||(h.FullMoistAirChain&&h.HumidifierFeedWaterCelsius.HasValue&&h.SteamHumidifier&&mixedC<0),"Preheat requires exact cold steam chain");
        var humidifierInlet=h.HumidifierAfterHeating?tCool+heating/(rho*supply*duration*MoistCp(cp,xCool)):preheat==0?tCool:tCool+preheat/(rho*supply*duration*MoistCp(cp,xCool));
        Hold(!h.HumidifierAfterHeating||humidifierInlet>=0&&humidifierInlet<=50,"Sequential humidifier inlet outside nonfreezing domain");
        Hold(preheat==0||humidifierInlet>=-1e-10&&humidifierInlet<=50,"Preheat inlet outside nonfreezing domain");
        var tPreFan=h.HumidifierFeedWaterCelsius is double feed?HumidifiedTemperature(cp,humidifierInlet,xCool,xHum,feed,h.SteamHumidifier):tCool+heating/(rho*postCp*supply*duration)-humidDelta;
        // Stage J: fan heat and electricity both originate from the exact
        // pressure-network working point. Older Stage G source-only callers
        // retain their original fixed-passport path unchanged.
        double fanSupply,fanExtract,fanRise;
        if(physicalNetwork is not null)
        {
            Hold(physicalNetwork.AhuId==plant.AhuId&&physicalNetwork.Scenario==h.Scenario&&
                 physicalNetwork.Hour==h.Hour&&
                 physicalNetwork.MaximumContinuityResidualM3H<=1e-4,
                 "Stage J physical network identity/conservation mismatch");
            Equal(physicalNetwork.SupplyM3H,supply,"Stage J supply vs executed EN16798-7");
            Equal(physicalNetwork.ExtractM3H,extract,"Stage J extract vs executed EN16798-7");
            Equal(physicalNetwork.OutdoorIntakeM3H,qO,"Stage J outdoor mixing");
            Equal(physicalNetwork.RecirculationM3H,qR,"Stage J recirculation");
            Equal(physicalNetwork.ExhaustM3H,qEx,"Stage J exhaust");
            fanSupply=Nonneg(physicalNetwork.SupplyFanKwh,"Stage J fan supply kWh");
            fanExtract=Nonneg(physicalNetwork.ExtractFanKwh,"Stage J fan extract kWh");
            fanRise=fanSupply*Fraction(plant.SupplyFanHeatToAirFraction,
                nameof(plant.SupplyFanHeatToAirFraction))/(rho*postCp*supply*duration);
        }
        else
        {
            fanRise=En16798Part51StateChain.FanTemperatureRiseK(
                Nonneg(plant.SupplyFanPressurePa,nameof(plant.SupplyFanPressurePa)),
                Fraction(plant.SupplyFanHeatToAirFraction,nameof(plant.SupplyFanHeatToAirFraction)),rho,cp,
                Positive(plant.SupplyFanEfficiency,nameof(plant.SupplyFanEfficiency)))*cp/postCp;
            fanSupply=En16798Part51NativeHourlyAhuEnergy.FanElectricKwh(supply,0,
                plant.SupplyFanPressurePa,0,plant.SupplyFanEfficiency,1,duration);
            fanExtract=En16798Part51NativeHourlyAhuEnergy.FanElectricKwh(0,extract,
                0,Nonneg(plant.ExtractFanPressurePa,nameof(plant.ExtractFanPressurePa)),1,
                Positive(plant.ExtractFanEfficiency,nameof(plant.ExtractFanEfficiency)),duration);
        }
        var finalC=tPreFan+fanRise;
        foreach(var z in zones)
            Equal(z.Boundary.MechanicalSupplyTemperatureC,finalC,"ISO52016 actual supply temperature: "+z.ZoneId,1e-6);
        Equal(h.ActualSupplyFanElectricKwh,fanSupply,"source supply fan electricity");
        Equal(h.ActualExtractFanElectricKwh,fanExtract,"source extract fan electricity");
        var pump=h.AtomizationPump;
        if(pump is not null){Hold(h.FullMoistAirChain&&h.HumidifierAfterHeating&&!h.SteamHumidifier&&h.HumidifierFeedWaterCelsius.HasValue,"Atomization pump outside exact evaporative chain");
            Equal(pump.WaterKg,water,"Atomization pump water");Equal(pump.NozzleCelsius,h.HumidifierFeedWaterCelsius!.Value,"Atomization nozzle temperature");
            Equal(Nonneg(pump.FluidKwh,"pump work"),water*(LiquidEnthalpy(pump.NozzleCelsius)-LiquidEnthalpy(pump.FeedCelsius)),"Atomization fluid work");
            Equal(Nonneg(pump.ElectricKwh,"pump electricity"),pump.FluidKwh+Nonneg(pump.ExternalMotorLossKwh,"pump external losses"),"Atomization electrical balance");}
        var aux=En16798Part51NativeHourlyAhuEnergy.AuxiliaryKwh(h.HeatRecoveryAuxiliaryKwh,h.FrostElectricKwh,h.ControlElectricKwh)+preheat+(pump?.ElectricKwh??0);
        MoistAirBalance? balance=null;
        if(h.FullMoistAirChain){
            var mo=rho*qO*duration;var mr=rho*extract*duration;var ms=rho*supply*duration;var me=rho*qEx*duration;
            var frost=frostPlan is null?null:E4E3D3RecoveryFrost.Execute(plant.PredictiveFrost!,frostPlan,cp,mo,me,tOutdoor,xOutdoor,recovered,recoveredX,returnTemperature,returnX,h.AmbientPressurePa,duration);
            var ex=frost is null?ExhaustWithDrain(cp,mo,me,tOutdoor,xOutdoor,recovered,recoveredX,returnTemperature,returnX,h.AmbientPressurePa,plant.RecoveryLiquidDrainVerified):new RecoveryExhaust(frost.C,frost.X,frost.Drain);
            aux+=frost?.Frost.DefrostElectricKwh??0;
            var cond=ms*Math.Max(0,mixedX-xCool);var drainH=cond*LiquidEnthalpy(h.CondensateDrainCelsius??tCool);
            var feedH=water*LiquidEnthalpy(h.HumidifierFeedWaterCelsius??0);
            var steam=h.SteamHumidifier?water*SteamEnthalpy-feedH:0;
            var fanHeat=fanSupply*plant.SupplyFanHeatToAirFraction;
            var ho=mo*MoistEnthalpy(cp,tOutdoor,xOutdoor);var hr=mr*MoistEnthalpy(cp,returnTemperature,returnX);
            var hs=ms*MoistEnthalpy(cp,finalC,xHum);var he=me*MoistEnthalpy(cp,ex.C,ex.X);
            var rm=mo+mr-ms-me;var rx=mo*xOutdoor+mr*returnX+water-ms*xHum-me*ex.X-cond;
            var re=ho+hr+heating-cooling+feedH+steam+fanHeat+preheat-hs-he-drainH;
            if(ex.Drain is {} recoveryDrain){rx-=recoveryDrain.CondensateKg;re-=recoveryDrain.EnthalpyKwh;}
            if(frost is not null){var fr=frost.Frost;rx-=fr.MeltwaterKg+fr.After.Kg-fr.Before.Kg;re+=fr.DefrostElectricKwh-(fr.After.EnthalpyKwh-fr.Before.EnthalpyKwh);}
            Hold(Math.Abs(rm)<=1e-6&&Math.Abs(rx)<=1e-7&&Math.Abs(re)<=1e-7,"Whole AHU dry-air, water or enthalpy balance failed");
            balance=new(mo,mr,ms,me,tOutdoor,xOutdoor,returnTemperature,returnX,recovered,recoveredX,mixedC,mixedX,ex.C,ex.X,finalC,xHum,cond,water,ho,hr,hs,he,drainH,feedH,heating,cooling,steam,fanHeat,fanSupply+fanExtract+aux-fanHeat-preheat-(frost?.Frost.DefrostElectricKwh??0)-(pump?.FluidKwh??0),rm,rx,re){ExhaustRecoveryDrain=ex.Drain,HumidifierPreheatElectricKwh=preheat,Frost=frost?.Frost};
        }
        return new Receipt(h.AhuId,h.Scenario,h.Hour,supply,extract,qO,qR,qEx,fraction,
            returnTemperature,returnX,recovered,recoveredX,mixedC,mixedX,finalC,
            fanSupply,fanExtract,cooling,heating,water,preconditioning,aux,
            "EN16798-7:ZONE_ACTUAL+EN16798-5-1:SHARED_AHU:ONE_FAN_OWNER:READ_ONLY:H5057_H5050_HOLD"){MoistBalance=balance};
    }

    public sealed record YearAudit(int Hours,int Plants,int Zones,double FanKwh,double CoolingCoilKwh,
        double HeatingCoilKwh,double AuxiliaryElectricKwh,
        IReadOnlyDictionary<string,double> FanByAhuKwh,string Status);

    public static YearAudit AuditYear(
        IReadOnlyDictionary<string,Plant> plants,
        IReadOnlyDictionary<string,IReadOnlyList<PlantHour>> hoursByAhu,
        IReadOnlyDictionary<string,IReadOnlyList<ZoneHour>> zonesByZone,
        IReadOnlyList<double> durationHours)
    {
        ArgumentNullException.ThrowIfNull(plants);ArgumentNullException.ThrowIfNull(hoursByAhu);
        ArgumentNullException.ThrowIfNull(zonesByZone);ArgumentNullException.ThrowIfNull(durationHours);
        Hold(durationHours.Count is 8760 or 8784,"complete ordinary/leap calendar required");
        Hold(plants.Count>0&&plants.Count==hoursByAhu.Count,"exact physical AHU year sources required");
        var assignedZones=new HashSet<string>(StringComparer.Ordinal);
        foreach(var plant in plants.Values)
            foreach(var zone in plant.ZoneIds)
                Hold(assignedZones.Add(zone),"zone assigned to two physical AHU plants");
        Hold(assignedZones.SetEquals(zonesByZone.Keys),"physical AHU topology not covering zone air sources exactly");
        var fanByPlant=new Dictionary<string,double>(StringComparer.Ordinal);
        double fans=0,cooling=0,heating=0,aux=0;
        string? scenario=null;
        foreach(var (id,plant) in plants)
        {
            if(id!=plant.AhuId||!hoursByAhu.TryGetValue(id,out var series)||series==null||
                series.Count!=durationHours.Count)
                throw new InvalidOperationException("HOLD: missing plant hours for "+id);
            foreach(var zone in plant.ZoneIds)
                Hold(zonesByZone.TryGetValue(zone,out var zs)&&zs!=null&&zs.Count==durationHours.Count,
                    "missing zone airflow year for "+zone);
            double plantFan=0;
            for(int hour=0;hour<durationHours.Count;hour++)
            {
                var ph=series![hour];
                Hold(ph.Hour==hour,"plant has missing/reordered hours");
                if(scenario is null)scenario=ph.Scenario;
                else Hold(scenario==ph.Scenario,"SITE and REFERENCE mixed within plant system");
                var all=plant.ZoneIds.Select(z=>zonesByZone[z][hour]).ToArray();
                var receipt=Evaluate(plant,ph,all,durationHours[hour]);
                plantFan+=receipt.TotalFanElectricKwh;
                cooling+=receipt.CoolingCoilKwh;
                heating+=receipt.HeatingCoilKwh;
                aux+=receipt.AuxiliaryElectricKwh;
            }
            fanByPlant.Add(id,plantFan);fans+=plantFan;
        }
        return new YearAudit(durationHours.Count,plants.Count,assignedZones.Count,fans,cooling,heating,aux,
            new ReadOnlyDictionary<string,double>(fanByPlant),
            "HOLD: source-matched AHU plant energy; H5057/H5050 native equipment ownership not reconciled; no duplicate posting");
    }
    public sealed record NationalFanReconciliation(int MatchedDeviceMonths,double PhysicalFanKwh,
        double H5057FanKwh,double H5050FanKwh,string Status);

    /// <summary>Read-only proof that each physical shared AHU fan is the owner of
    /// exactly one national device/component per month. No new H5050 postings.
    /// Monthly calendar is supplied by the actually executed climate axis.</summary>
    public static NationalFanReconciliation ReconcileNationalFanMonths(
        IReadOnlyDictionary<string,IReadOnlyList<Receipt>> receiptsByAhu,
        IReadOnlyList<int> oneBasedMonthByHour,
        IReadOnlyList<En16798Part51NativeHourlyAhuEnergy.NationalFanMonth> national,
        double toleranceKwh=1e-6)
    {
        ArgumentNullException.ThrowIfNull(receiptsByAhu);
        ArgumentNullException.ThrowIfNull(oneBasedMonthByHour);
        ArgumentNullException.ThrowIfNull(national);
        Nonneg(toleranceKwh,nameof(toleranceKwh));
        Hold(receiptsByAhu.Count>0&&oneBasedMonthByHour.Count>0&&
            oneBasedMonthByHour.All(m=>m>=1&&m<=12)&&
            Enumerable.Range(1,12).All(m=>oneBasedMonthByHour.Contains(m)),
            "full sourced 12-month calendar required for H5057/H5050 comparison");
        var physical=new Dictionary<(string,int),double>();
        string? scenario=null;
        foreach(var (ahu,source) in receiptsByAhu)
        {
            if(string.IsNullOrWhiteSpace(ahu)||source is null||source.Count!=oneBasedMonthByHour.Count)
                throw new InvalidOperationException("HOLD: physical plant-month source incomplete");
            for(int i=0;i<source.Count;i++)
            {
                var receipt=source[i];
                if(receipt is null||receipt.AhuId!=ahu||receipt.Hour!=i)
                    throw new InvalidOperationException("HOLD: physical fan source identity/hour mismatch");
                if(scenario is null)scenario=receipt.Scenario;
                else Hold(scenario==receipt.Scenario,"SITE and REFERENCE mixed in national fan reconciliation");
                var key=(ahu,oneBasedMonthByHour[i]);
                physical[key]=physical.GetValueOrDefault(key)+Nonneg(receipt.TotalFanElectricKwh,"physical fan electricity");
            }
        }
        Hold(national.Count==receiptsByAhu.Count*12,"one H5057/H5050 fan receipt per AHU and month is mandatory");
        var nationalByMonth=new HashSet<(string,int)>();
        var ownerByComponent=new Dictionary<string,string>(StringComparer.Ordinal);
        var sourceByDevice=new Dictionary<string,string>(StringComparer.Ordinal);
        var componentByDevice=new Dictionary<string,string>(StringComparer.Ordinal);
        double pTotal=0,nTotal=0,hTotal=0;
        foreach(var record in national)
        {
            if(record is null||record.MonthOneBased<1||record.MonthOneBased>12||
                string.IsNullOrWhiteSpace(record.AhuId)||
                string.IsNullOrWhiteSpace(record.H5057SourceId)||
                string.IsNullOrWhiteSpace(record.H5050ComponentId))
                throw new InvalidOperationException("HOLD: independently identified national AHU fan receipts required");
            var key=(record.AhuId,record.MonthOneBased);
            if(!nationalByMonth.Add(key)||!physical.TryGetValue(key,out var physicalKwh))
                throw new InvalidOperationException("HOLD: duplicate or unrecognized AHU national month");
            Hold(!ownerByComponent.TryGetValue(record.H5050ComponentId,out var owner)||owner==record.AhuId,
                "one H5050 component cannot be owned by two physical AHUs");
            ownerByComponent[record.H5050ComponentId]=record.AhuId;
            Hold(!componentByDevice.TryGetValue(record.AhuId,out var oldComponent)||
                oldComponent==record.H5050ComponentId,
                "H5050 fan-component identity changes during AHU year");
            componentByDevice[record.AhuId]=record.H5050ComponentId;
            Hold(!sourceByDevice.TryGetValue(record.AhuId,out var sourceId)||sourceId==record.H5057SourceId,
                "H5057 source identity changes within the year");
            sourceByDevice[record.AhuId]=record.H5057SourceId;
            var n=Nonneg(record.H5057FanKwh,nameof(record.H5057FanKwh));
            var posted=Nonneg(record.H5050PostedFanKwh,nameof(record.H5050PostedFanKwh));
            Equal(n,physicalKwh,"physical fan vs H5057 month",toleranceKwh);
            Equal(posted,n,"H5050 vs H5057 fan month",toleranceKwh);
            pTotal+=physicalKwh;nTotal+=n;hTotal+=posted;
        }
        return new NationalFanReconciliation(national.Count,pTotal,nTotal,hTotal,
            "MATCHED_READ_ONLY: physical AHU fan vs H5057/H5050 component; " +
            "HOLD: other electrical device ownership and native ledger posting not established");
    }

}
