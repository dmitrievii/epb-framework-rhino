using IVANCALC.Eaw.Core.TechnicalSystems;
namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Alternative comparison-only Table44 interpretations, not a normative admission.</summary>
public enum H5056PhysicalHeatPumpPartLoadPolicy { ComparativeSeparateCylinder, SharedHeatingStorage }

/// <summary>Declared normative-point electric rating and fraction of source drive not included in measured COP.</summary>
public sealed record H5056PhysicalSourceAuxiliary(string SourceId,double NominalElectricalKw,bool HighEfficiency,double FractionOutsideCop,double? DeclaredAirDriveKw=null)
{
    public double ResolvePower(H5056HeatPumpIntervalEquations.SourceTemperatureKind kind)
    {
        if(string.IsNullOrWhiteSpace(SourceId) || !double.IsFinite(NominalElectricalKw) || NominalElectricalKw<=0 ||
            !double.IsFinite(FractionOutsideCop) || FractionOutsideCop<0 || FractionOutsideCop>1)
            throw new InvalidOperationException("REF7L: source drive rating and COP boundary must be declared.");
        double power;
        if(kind==H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir)
        {
            if(DeclaredAirDriveKw is not double declared || !double.IsFinite(declared) || declared<0)
                throw new InvalidOperationException("REF7L: Table58 has no air drive default; declare external air-drive power including zero.");
            power=declared;
        }
        else if(kind is H5056HeatPumpIntervalEquations.SourceTemperatureKind.Groundwater or H5056HeatPumpIntervalEquations.SourceTemperatureKind.BoreholeBrine)
        {
            if(DeclaredAirDriveKw.HasValue) throw new InvalidOperationException("REF7L: air-drive declaration incompatible with liquid source.");
            power=H5056NormativeEquationKernel.Table58HeatPumpAuxiliaryPowerKilowatts(NominalElectricalKw,HighEfficiency,kind==H5056HeatPumpIntervalEquations.SourceTemperatureKind.Groundwater);
        }
        else throw new InvalidOperationException("REF7L: unsupported source drive type.");
        return power*FractionOutsideCop;
    }
}

/// <summary>Independent heating-only logwood backup. Existing B11H heating-only loss operator
/// applies to the conditioned, manually fed 1995–2012 family only. The alternative-class
/// standby boundary and monovalent reference remain explicit comparative choices.</summary>
public sealed record H5056PhysicalLogwoodBackup(string GeneratorId, string SystemId, int ConstructionYear,
    double NominalThermalKw, double BivalenceCelsius, double ExternalDriveKw,
    H5056BivalenceClassOwner ExactClassOwner, bool CompareAgainstMonovalentReference)
{
    public void Validate()
    {
        if(string.IsNullOrWhiteSpace(GeneratorId) || string.IsNullOrWhiteSpace(SystemId) || ConstructionYear is <1995 or >2012 ||
            !double.IsFinite(NominalThermalKw) || NominalThermalKw<=0 || !double.IsFinite(BivalenceCelsius) ||
            BivalenceCelsius < -35 || BivalenceCelsius > 20 || !double.IsFinite(ExternalDriveKw) || ExternalDriveKw<0 || !Enum.IsDefined(ExactClassOwner))
            throw new InvalidOperationException("REF7O: declared conditioned logwood backup (1995–2012), independent rating, cutoff and auxiliary required.");
    }
    public bool OwnsHeatingClass(int dailyClass) => EawGeneratorDispatch.SecondaryOwnsTemperature(dailyClass,BivalenceCelsius,ExactClassOwner==H5056BivalenceClassOwner.AdditionalGenerator);
}

public enum H5056PhysicalBivalentDispatch { Alternative, ParallelDegreeDays }

/// <summary>REF7Q preserves the monovalent heating duration under §9.4.2; combined-service utilization is still comparative.</summary>
public enum H5056ParallelRuntimePolicy { EquivalentReducedLoad, PreserveMonovalentHeatingDuration }

/// <summary>Heating-only secondary boiler with explicit carrier, dispatch and shared-storage connection.
/// Parallel uses Eq.152–159 degree-day allocation; joint compressor runtime and auxiliary boundaries remain comparative.
/// ExternalDriveKw is an effective externally declared average drive applied to equivalent full-power secondary runtime, not a normative modulating auxiliary model.</summary>
public sealed record H5056PhysicalSecondaryBoiler(string GeneratorId,string SystemId,
    H5056Section18BoilerSelector Selector,double BivalenceCelsius,double ExternalDriveKw,
    H5056BivalenceClassOwner ExactClassOwner,bool CompareAgainstMonovalentReference,
    H5056PhysicalBivalentDispatch Dispatch,bool Modulating=false,string? SharedBufferId=null,double? SharedBufferChargingKw=null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public H5056ParallelRuntimePolicy ParallelRuntimePolicy {get;init;}
    public double NominalThermalKw=>Selector.NominalPowerKilowatts;
    public H5056EnergyCarrier Carrier=>Selector.FuelClass==H5056Section18FuelClass.Gaseous?H5056EnergyCarrier.NaturalGas:
        Selector.BoilerFamily==H5056Section18BoilerFamily.SolidHandFed?H5056EnergyCarrier.LogWood:H5056EnergyCarrier.Biomass;
    public bool OwnsHeatingClass(int dailyClass)=>EawGeneratorDispatch.SecondaryOwnsTemperature(dailyClass,BivalenceCelsius,Dispatch==H5056PhysicalBivalentDispatch.Alternative&&ExactClassOwner==H5056BivalenceClassOwner.AdditionalGenerator);

    /// <summary>Resolve heat before conversion and check the circuit's own
    /// availability before pooling several circuits on one backup boiler.</summary>
    public (double Primary,double Secondary) DispatchHeatingClass(int dailyClass,double requiredHeating,
        double totalWeight,double heatingClassDays,double indoorCelsius,double dailyHours)
    {
        if(!double.IsFinite(dailyHours)||dailyHours<=0||dailyHours>24||
            !double.IsFinite(NominalThermalKw)||NominalThermalKw<=0)
            throw new InvalidOperationException("Missing circuit duty or secondary rating.");
        var weight=Math.Max(0,indoorCelsius-dailyClass)*heatingClassDays;
        var secondary=AllocateHeatingClass(dailyClass,requiredHeating,weight,totalWeight,heatingClassDays,indoorCelsius);
        var heat=requiredHeating==0?0:requiredHeating*weight/totalWeight;
        var primary=heat-secondary;
        if(!double.IsFinite(primary)||primary<0||!double.IsFinite(secondary)||secondary<0)
            throw new InvalidOperationException("Invalid bivalent thermal split.");
        EawGeneratorDispatch.RequireCalendar(heatingClassDays*dailyHours,1e-9,secondary/NominalThermalKw);
        return (primary,secondary);
    }

    /// <summary>H5056-1 §9.4.2 Eq.152–159 secondary degree-day contribution on
    /// the already resolved Eq.127 heating basis. Single and multi-circuit
    /// execution consume this same allocation before calendar and carrier
    /// conversion. This does not establish capacity or statutory admission.</summary>
    public double AllocateHeatingClass(int dailyClass,double requiredHeating,double classWeight,
        double totalWeight,double heatingClassDays,double indoorCelsius)
    {
        if(!double.IsFinite(requiredHeating)||requiredHeating<0||
           !double.IsFinite(classWeight)||classWeight<0||
           !double.IsFinite(totalWeight)||totalWeight<0||classWeight>totalWeight||
           !double.IsFinite(heatingClassDays)||heatingClassDays<0||!double.IsFinite(indoorCelsius)||
           requiredHeating>0&&totalWeight<=0)
            throw new InvalidOperationException("Invalid bivalent degree-day heating allocation basis.");
        if(requiredHeating==0||classWeight==0||!OwnsHeatingClass(dailyClass))return 0;
        return requiredHeating*(Dispatch==H5056PhysicalBivalentDispatch.ParallelDegreeDays?
            Math.Max(0,classWeight-Math.Max(0,indoorCelsius-BivalenceCelsius)*heatingClassDays):classWeight)/totalWeight;
    }

    public void Validate()
    {
        if(Selector is null || string.IsNullOrWhiteSpace(GeneratorId)||string.IsNullOrWhiteSpace(SystemId)||!double.IsFinite(BivalenceCelsius)||BivalenceCelsius < -35||BivalenceCelsius>20||!double.IsFinite(ExternalDriveKw)||ExternalDriveKw<0||!Enum.IsDefined(Dispatch)||!Enum.IsDefined(ExactClassOwner)||Dispatch==H5056PhysicalBivalentDispatch.ParallelDegreeDays && ExactClassOwner!=H5056BivalenceClassOwner.HeatPump||
           !(Selector.FuelClass==H5056Section18FuelClass.Gaseous && Selector.BoilerFamily is H5056Section18BoilerFamily.Standard or H5056Section18BoilerFamily.LowTemperature or H5056Section18BoilerFamily.Condensing || Selector.FuelClass==H5056Section18FuelClass.Solid && Selector.BoilerFamily is H5056Section18BoilerFamily.SolidHandFed or H5056Section18BoilerFamily.PelletAutomatic or H5056Section18BoilerFamily.PelletCondensing)||
           (SharedBufferId is null)!=(SharedBufferChargingKw is null)||SharedBufferId is not null&&(string.IsNullOrWhiteSpace(SharedBufferId)||!double.IsFinite(SharedBufferChargingKw!.Value)||SharedBufferChargingKw<=0))
            throw new InvalidOperationException("REF7P: incompatible secondary boiler/dispatch or shared buffer connection.");
        if(!Enum.IsDefined(ParallelRuntimePolicy) || ParallelRuntimePolicy!=H5056ParallelRuntimePolicy.EquivalentReducedLoad && Dispatch!=H5056PhysicalBivalentDispatch.ParallelDegreeDays)
            throw new InvalidOperationException("REF7Q: monovalent runtime preservation requires parallel dispatch.");
        var row=H5056Section18BoilerDefaultCatalog.Resolve(Selector);
        if(Modulating && row.EfficiencyAtThirtyPercent is null) throw new InvalidOperationException("REF7P: modulating secondary requires printed part-load efficiency.");
    }
}

/// <summary>Explicit comparison-only source topology. A borehole is not a flat collector.
/// The common compressor occupancy is retained per §9.3; the choice of Table44 row remains explicit.</summary>
public sealed record H5056PhysicalHeatPumpServices(string SourceId, H5056HeatPumpIntervalEquations.SourceTemperatureKind SourceKind)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public H5056PhysicalHeatPumpPartLoadPolicy PartLoadPolicy {get;init;}
    /// <summary>Opt-in common modulation degree on normalized full-power occupancy; comparative reconciliation, not source-exact.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public H5056HeatPumpRuntimePolicy RuntimePolicy {get;init;}
    public (double HeatingHours,double DhwHours,double Degree,double Factor) ResolveSharedRuntime(double heatingFullPowerHours,double dhwFullPowerHours,double calendarHours)
        => H5056HeatPumpRuntimeCalculator.ResolveSharedFullPowerHours(
            heatingFullPowerHours,dhwFullPowerHours,calendarHours,RuntimePolicy);
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5056PhysicalSourceAuxiliary? SourceAuxiliary {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5056PhysicalLogwoodBackup? LogwoodBackup {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5056PhysicalSecondaryBoiler? SecondaryBoiler {get;init;}
    [System.Text.Json.Serialization.JsonIgnore]
    public H5056PhysicalSecondaryBoiler? EffectiveBackup => SecondaryBoiler ?? (LogwoodBackup is {} b ?
        new(b.GeneratorId,b.SystemId,new(H5056Section18FuelClass.Solid,H5056Section18BoilerFamily.SolidHandFed,b.ConstructionYear,b.NominalThermalKw),b.BivalenceCelsius,b.ExternalDriveKw,b.ExactClassOwner,b.CompareAgainstMonovalentReference,H5056PhysicalBivalentDispatch.Alternative):null);
    public H5056HeatPumpSourceSinkFamily Family => SourceKind switch {
        H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir => H5056HeatPumpSourceSinkFamily.OutdoorAirToWater,
        H5056HeatPumpIntervalEquations.SourceTemperatureKind.Groundwater => H5056HeatPumpSourceSinkFamily.GroundwaterOrSurfaceWaterToWater,
        H5056HeatPumpIntervalEquations.SourceTemperatureKind.BoreholeBrine => H5056HeatPumpSourceSinkFamily.GroundBrineToWater,
        _ => throw new InvalidOperationException("REF7K: unsupported physical heat source; no substitution.")
    };
    public H5056PhysicalHeatPumpServices Validate(H5056HeatPumpSourceSinkFamily family)
    {
        if(string.IsNullOrWhiteSpace(SourceId) || Family!=family) throw new InvalidOperationException("REF7K: missing or incompatible heat-pump source topology.");
        if(!Enum.IsDefined(RuntimePolicy) || !Enum.IsDefined(PartLoadPolicy)) throw new InvalidOperationException("REF7L: unknown part-load policy.");
        _=SourceAuxiliary?.ResolvePower(SourceKind);
        if(LogwoodBackup is not null && SecondaryBoiler is not null) throw new InvalidOperationException("REF7P: duplicate secondary generator contract.");
        LogwoodBackup?.Validate();
        if(EffectiveBackup is {} backup)
        {
            backup.Validate();
            if(backup.ParallelRuntimePolicy==H5056ParallelRuntimePolicy.PreserveMonovalentHeatingDuration && RuntimePolicy!=H5056HeatPumpRuntimePolicy.SourceExactNonModulating)
                throw new InvalidOperationException("REF7Q: combined parallel runtime with compressor modulation requires separate authority.");
            if(SourceKind!=H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir || SourceAuxiliary is null)
                throw new InvalidOperationException("REF7O: alternative bivalent candidate requires air source and explicit COP auxiliary boundary.");
        }
        return this;
    }
    public double SourceTemperature(double outdoorClassMidpoint) => H5056HeatPumpIntervalEquations.Table45SourceTemperatureCelsius(SourceKind,outdoorClassMidpoint);
    public (double Heating,double Dhw) PartLoad(double commonOccupancy,bool largeArea,double heatingBufferLitres,double dhwStorageLitres,double nominalKw)
    {
        if(!double.IsFinite(dhwStorageLitres)||dhwStorageLitres<=0) throw new InvalidOperationException("REF7K: shared HP requires owned DHW cylinder volume.");
        var heating=H5056HeatPumpIntervalEquations.Table44PartLoadFactor(largeArea,commonOccupancy,heatingBufferLitres,nominalKw);
        return (heating,PartLoadPolicy switch {
            H5056PhysicalHeatPumpPartLoadPolicy.SharedHeatingStorage => heating,
            H5056PhysicalHeatPumpPartLoadPolicy.ComparativeSeparateCylinder => H5056HeatPumpIntervalEquations.Table44PartLoadFactor(false,commonOccupancy,dhwStorageLitres,nominalKw),
            _ => throw new InvalidOperationException("REF7L: unknown part-load policy.")
        });
    }
}
