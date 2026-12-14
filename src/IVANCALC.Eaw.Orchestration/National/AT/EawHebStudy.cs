using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Orchestration;

public enum EawHebStudyMode { ActualReference, ActualSite, AllowableReference, HeatingComparison, SixStateComparison }

/// <summary>Source-authored HEB study. HeatingComparison is the H5050 heating comparison
/// subset (Real RK, Real SK, Allowable RK), NOT the six-state statutory EAW or fGEE.</summary>
public sealed record EawHebStudy(EawHebStudyMode Mode, string MethodSourceId,
    H5050AllowableHwbDiagnostic.DesignBenchmark? Benchmark = null,
    H5056ComparisonClimateClasses? ReferenceClasses = null, H5056ComparisonClimateClasses? SiteClasses = null,
    H5056LocalHeatPumpEquipment? ActualHeatPump = null,
    double? ReferenceDesignOutdoorCelsius = null, double? SiteDesignOutdoorCelsius = null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public H5050HeatPumpRatingPolicy HeatPumpRatingPolicy {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public bool RetainPrintedReferenceHeatingFraction {get;init;}
    public EawHebStudy Freeze()
    {
        if(!Enum.IsDefined(HeatPumpRatingPolicy) || !Enum.IsDefined(Mode) || string.IsNullOrWhiteSpace(MethodSourceId) ||
            (Benchmark is {} b && !Enum.IsDefined(b)) ||
            new[]{ReferenceDesignOutdoorCelsius,SiteDesignOutdoorCelsius}.Any(x=>x is {} t && !double.IsFinite(t)))
            throw new InvalidOperationException("HEB study requires a valid mode, method source, benchmark and finite declared temperatures.");
        var actual=Mode!=EawHebStudyMode.AllowableReference;
        var allowable=Mode is EawHebStudyMode.AllowableReference or EawHebStudyMode.HeatingComparison or EawHebStudyMode.SixStateComparison;
        var rk=Mode!=EawHebStudyMode.ActualSite;
        var sk=Mode is EawHebStudyMode.ActualSite or EawHebStudyMode.HeatingComparison or EawHebStudyMode.SixStateComparison;
        if((HeatPumpRatingPolicy!=H5050HeatPumpRatingPolicy.ComparativeBuildingSizing && !allowable) || (RetainPrintedReferenceHeatingFraction && !allowable) || allowable!=(Benchmark is not null) || (!actual && (ActualHeatPump is not null || ReferenceDesignOutdoorCelsius is not null)) ||
            (!rk && (ReferenceClasses is not null || ReferenceDesignOutdoorCelsius is not null)) ||
            (!sk && (SiteClasses is not null || SiteDesignOutdoorCelsius is not null)))
            throw new InvalidOperationException("HEB study contains missing or inapplicable state-specific inputs.");
        H5056ComparisonClimateClasses? Copy(H5056ComparisonClimateClasses? c,ClimateBasis basis)
        {
            if(c is null)return null;
            c.RequireBasis(basis);return c with {Hours=c.CopyHours()};
        }
        return this with {MethodSourceId=MethodSourceId.Trim(),ReferenceClasses=Copy(ReferenceClasses,ClimateBasis.Reference),SiteClasses=Copy(SiteClasses,ClimateBasis.Site)};
    }

    public static EawHebStudy FromSettings(EawReferenceCompatibleSettings s)
    {
        if(s.DeclaredReferenceHeatPumpRating is not null)
            throw new InvalidOperationException("Declared reference heat-pump rating requires the installed catalog comparison route; the legacy HEB study cannot carry this input.");
        if(s.State is not (EawReferenceCompatibleState.Actual or EawReferenceCompatibleState.Allowable) || s.ClimateBasis is null || !Enum.IsDefined(s.State.Value) || !Enum.IsDefined(s.ClimateBasis.Value) ||
            (s.State==EawReferenceCompatibleState.Allowable && s.ClimateBasis!=ClimateBasis.Reference))
            throw new InvalidOperationException("HEB study: unsupported comparison state.");
        return new EawHebStudy(s.State==EawReferenceCompatibleState.Allowable?EawHebStudyMode.AllowableReference:
            s.ClimateBasis==ClimateBasis.Reference?EawHebStudyMode.ActualReference:EawHebStudyMode.ActualSite,
            s.MethodSourceId,s.Benchmark,s.ClimateBasis==ClimateBasis.Reference?s.ClimateClasses:null,
            s.ClimateBasis==ClimateBasis.Site?s.ClimateClasses:null,s.LocalHeatPumpEquipment,
            s.ClimateBasis==ClimateBasis.Reference?s.DesignOutdoorTemperatureCelsius:null,
            s.ClimateBasis==ClimateBasis.Site?s.DesignOutdoorTemperatureCelsius:null){RetainPrintedReferenceHeatingFraction=s.RetainPrintedReferenceHeatingFraction,HeatPumpRatingPolicy=s.HeatPumpRatingPolicy}.Freeze();
    }

    public IReadOnlyList<EawCalculationRequest> Prepare(EawCalculationRequest basis)
    {
        var s=Freeze();
        if(basis.Project.UseZones.Count!=1 || basis.HeatingDhwDefinitions.Count!=1)
            throw new InvalidOperationException("HEB study currently requires one normative use zone and one heating/DHW definition.");
        if(s.Mode==EawHebStudyMode.SixStateComparison && (!H5056ActualReferenceMethod.IsPhysicalActualPlant(basis.HeatingDhwDefinitions.Single()) ||
            basis.Project.RegulatoryContext.BuildingCategory!=BuildingCategory.SingleFamilyHouse || basis.RltDefinitions.Count!=0 ||
            basis.Project.VentilationDefinitions.Any(x=>x.Mode!=VentilationMode.Natural) || s.ReferenceDesignOutdoorCelsius is not null || s.SiteDesignOutdoorCelsius is not null))
            throw new InvalidOperationException("Six-state comparison currently requires independently authored EFH boiler, natural ventilation and native climate. No copied state or substitute equipment.");
        if((s.Mode is EawHebStudyMode.AllowableReference or EawHebStudyMode.HeatingComparison or EawHebStudyMode.SixStateComparison) && H5056ActualReferenceMethod.IsPhysicalHeatPump(basis.HeatingDhwDefinitions.Single()) && !s.RetainPrintedReferenceHeatingFraction)
            throw new InvalidOperationException("REF7L allowable heat pump requires explicit printed heating fraction policy.");
        var preset=basis.HeatingDhwDefinitions.Single().Preset;
        var hp=H5056ActualReferenceMethod.IsElectricalHeatPump(basis.HeatingDhwDefinitions.Single());
        var actual=s.Mode!=EawHebStudyMode.AllowableReference;
        var allowable=s.Mode is EawHebStudyMode.AllowableReference or EawHebStudyMode.HeatingComparison or EawHebStudyMode.SixStateComparison;
        var actualRk=s.Mode is EawHebStudyMode.ActualReference or EawHebStudyMode.HeatingComparison or EawHebStudyMode.SixStateComparison;
        var actualSk=s.Mode is EawHebStudyMode.ActualSite or EawHebStudyMode.HeatingComparison or EawHebStudyMode.SixStateComparison;
        var needsRk=(actualRk && hp)||(allowable && H5050ReferenceComparisonMethod.NeedsClimateClasses(basis.HeatingDhwDefinitions.Single()));
        var needsSk=actualSk && hp;
        if(needsRk!=(s.ReferenceClasses is not null) || needsSk!=(s.SiteClasses is not null) || (actual && hp)!=(s.ActualHeatPump is not null))
            throw new InvalidOperationException("HEB study: provide only the applicable source-declared RK/SK classes and actual heat-pump ratings; no default or borrowed climate.");
        var result=new List<EawCalculationRequest>();
        void Actual(ClimateBasis c,H5056ComparisonClimateClasses? classes,double? t) => result.Add(new EawReferenceCompatibleSettings(
            EawReferenceCompatibleState.Actual,c,s.MethodSourceId,null,t,hp?classes:null,s.ActualHeatPump).ApplyTo(basis));
        if(actualRk)Actual(ClimateBasis.Reference,s.ReferenceClasses,s.ReferenceDesignOutdoorCelsius);
        if(actualSk)Actual(ClimateBasis.Site,s.SiteClasses,s.SiteDesignOutdoorCelsius);
        if(allowable)result.Add(new EawReferenceCompatibleSettings(EawReferenceCompatibleState.Allowable,ClimateBasis.Reference,s.MethodSourceId,s.Benchmark,
            ClimateClasses:H5050ReferenceComparisonMethod.NeedsClimateClasses(basis.HeatingDhwDefinitions.Single())?s.ReferenceClasses:null){RetainPrintedReferenceHeatingFraction=s.RetainPrintedReferenceHeatingFraction,HeatPumpRatingPolicy=s.HeatPumpRatingPolicy}.ApplyTo(basis));
        if(s.Mode==EawHebStudyMode.SixStateComparison)
        {
            // Prepare both reference-ventilation runs with the actual installed equipment.
            var rk=result[0];var sk=result[1];var zul=result[2];
            var refRk=rk with {ComparisonReferenceVentilation=true};var refSk=sk with {ComparisonReferenceVentilation=true};
            EawReferenceCompatibleRequestGuard.Validate(refRk);EawReferenceCompatibleRequestGuard.Validate(refSk);
            // Last request provides an ordinary site building basis for the fixed RK plant.
            // Its ordinary allowable energy is never posted as the study result.
            return new[]{rk,refRk,zul,sk,refSk,basis with {ClimateBasis=ClimateBasis.Site}};
        }
        return result.AsReadOnly();
    }

    public EawHebStudyResult Calculate(EawCalculationRequest basis,CancellationToken cancellationToken=default)
        => CalculateCore(basis,null,cancellationToken);

    // REF9B: retain the actual run already calculated, without repeating the solve.
    internal EawHebStudyResult CalculateCore(EawCalculationRequest basis,Action<EawReferenceCompatibleResult,EawOrchestrationResult,H5050MaximumReferenceDiagnostic.Receipt?>? onState,CancellationToken cancellationToken)
        => new At2025EawCalculationOrchestrator().ExecuteHebStudy(this,basis,onState,cancellationToken);

}

/// <summary>Atomic, non-statutory results; never an H5050 final-energy or compliance result.</summary>
public sealed record EawHebStudyResult(EawHebStudyMode Mode,H5050AllowableHwbDiagnostic.DesignBenchmark? Benchmark,
    IReadOnlyList<EawReferenceCompatibleResult> States)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public H5050MaximumReferenceDiagnostic.PeriodReceipt? AllowableReferenceTimebase {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public H5050MaximumReferenceDiagnostic.PeriodReceipt? AllowableSiteTimebase {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public H5050HeatPumpRatingPolicy HeatPumpRatingPolicy {get;init;}
    public bool StatutoryAdmission=>false;
    public double? AllowableDesignLtWattsPerKelvin {get;init;}
    public double? AllowableCombinedPowerKilowatts {get;init;}
    public EawReferenceCompatibleResult? ReferenceVentilationReference=>States.SingleOrDefault(x=>x.State==EawReferenceCompatibleState.ReferenceVentilation && x.ClimateBasis==ClimateBasis.Reference);
    public EawReferenceCompatibleResult? ReferenceVentilationSite=>States.SingleOrDefault(x=>x.State==EawReferenceCompatibleState.ReferenceVentilation && x.ClimateBasis==ClimateBasis.Site);
    public EawReferenceCompatibleResult? AllowableSite=>States.SingleOrDefault(x=>x.State==EawReferenceCompatibleState.Allowable && x.ClimateBasis==ClimateBasis.Site);
    public EawReferenceCompatibleResult? ActualReference=>States.SingleOrDefault(x=>x.State==EawReferenceCompatibleState.Actual && x.ClimateBasis==ClimateBasis.Reference);
    public EawReferenceCompatibleResult? ActualSite=>States.SingleOrDefault(x=>x.State==EawReferenceCompatibleState.Actual && x.ClimateBasis==ClimateBasis.Site);
    public EawReferenceCompatibleResult? AllowableReference=>States.SingleOrDefault(x=>x.State==EawReferenceCompatibleState.Allowable && x.ClimateBasis==ClimateBasis.Reference);
}
