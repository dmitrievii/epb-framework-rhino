using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Single heating-only gas boiler at the post-local-loss boundary. An upstream
/// ledger must exclude AHU heat and Eq104 and include the actual zone/circuit losses.
/// No inference from B8110 useful demand, no user energy-input editor, no statutory posting.</summary>
public static class H5056SharedHeatingGeneration
{
    public sealed record LocalInlet(H5056NativeGeneratorIdentity Owner, MonthlyValues<EnergyKWh> PreparedZoneHeat,
        MonthlyValues<EnergyKWh> LocalAuxiliary, string SourceId);
    /// <summary>Eq74 is the full normative generator inlet for one boiler
    /// serving room and indirect air heating. Eq188 is a non-additive reference,
    /// not a second inlet or delivered branch energy.</summary>
    public sealed record CombinedInlet(H5056NativeGeneratorIdentity Owner,MonthlyValues<EnergyKWh> PreparedCombined,
        MonthlyValues<EnergyKWh> IndirectAirReference,MonthlyValues<EnergyKWh> LocalAuxiliary,string SourceId)
    {
        public MonthlyValues<EnergyKWh> SignedRoomBalance=>M(m=>PreparedCombined[m]-IndirectAirReference[m]);
    }
    public sealed record Source(string AhuOwnerId,string GeneratorId,H5056GeneratorClassification Generator,
        IReadOnlyList<LocalInlet> LocalInlets, IReadOnlyList<double> HeatingDays,double DailyHeatingHours,
        IReadOnlyList<double> CircuitMeanCelsius,IReadOnlyList<double> OutdoorCelsius,
        double ReferenceAreaSquareMetres,double RoomCelsius,string CommonCalendarSourceId)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<CombinedInlet>? CombinedInlets {get;internal init;}
    }
    public sealed record AirInlet(string ZoneId,H5056AirHeatingCalculation AirHeating);
    public sealed record Receipt(string AhuOwnerId,string GeneratorId,double NominalKw,string CoefficientSource,
        IReadOnlyList<LocalInlet> LocalInlets,IReadOnlyList<AirInlet> AirInlets,
        MonthlyValues<EnergyKWh> ZoneHeat,MonthlyValues<EnergyKWh> AhuHeat,MonthlyValues<EnergyKWh> RequiredHeat,
        H5056HeatingGenerationDiagnostics Generation,MonthlyValues<EnergyKWh> GenerationLoss,
        MonthlyValues<EnergyKWh> GasFuel,MonthlyValues<EnergyKWh> BurnerAuxiliary,MonthlyValues<EnergyKWh> LocalAuxiliary,
        MonthlyValues<EnergyKWh> MinimumShortfall,string CommonCalendarSourceId)
    {
        // In combined mode ZoneHeat is the signed accounting difference, and
        // AhuHeat is the non-additive Eq188 reference. Neither is delivered heat.
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<CombinedInlet>? CombinedInlets {get;internal init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public string? HeatAllocationBasis=>CombinedInlets is null?null:"EQ74_COMBINED_NORMATIVE_INLET_EQ188_DIAGNOSTIC_ONLY";
        [System.Text.Json.Serialization.JsonIgnore]
        public bool HasIndependentServicePartition=>CombinedInlets is null;
        public bool SourceInputsClosed=>false;
        public bool StatutoryAdmission=>false;
        public bool CapacityCompatible=>MinimumShortfall.AnnualSum<=1e-8;
    }
    private static void Require(bool ok,string detail){if(!ok)throw new InvalidOperationException("HF2C HF1 shared heating: "+detail);}
    private static bool Positive(double x)=>double.IsFinite(x)&&x>0;
    private static bool Energy(MonthlyValues<EnergyKWh> x)=>x is not null&&x.ToArray().All(v=>double.IsFinite(v)&&v>=0);
    private static bool Text(string? x)=>!string.IsNullOrWhiteSpace(x);
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8+1e-10*Math.Abs(b);
    private static MonthlyValues<EnergyKWh> M(Func<int,double> f)=>new(Enumerable.Range(0,12).Select(f));
    public static Receipt Calculate(Source s,IReadOnlyList<AirInlet> air)=>CalculateCore(s,air,false);
    /// <summary>Same qualified generator equations for native, source-closed indirect air input.
    /// This method does not establish closure of the upstream physical network or H5050 state.</summary>
    public static Receipt CalculateWithClosedAir(Source s,IReadOnlyList<AirInlet> air)=>CalculateCore(s,air,true);
    /// <summary>Use the exact graph-resolved control owner at the numerical
    /// generation boundary. The original component equations are unchanged.</summary>
    public static Receipt CalculateBound(Source s,IReadOnlyList<AirInlet> air,bool exactAir,
        EawCanonicalGeneratorDispatch.Binding dispatch)
    {
        if(dispatch.Path.Service!=EawTechnicalService.SpaceHeating)
            throw new InvalidOperationException("Shared heating requires the bound room-heating dispatch path.");
        dispatch.VerifySingleRating(s.GeneratorId,s.Generator.NominalPowerKilowatts??double.NaN,exactAir);
        return CalculateCore(s,air,exactAir,dispatch);
    }
    private static Receipt CalculateCore(Source s,IReadOnlyList<AirInlet> air,bool exactAir,EawCanonicalGeneratorDispatch.Binding? dispatch=null)
    {
        ArgumentNullException.ThrowIfNull(s);ArgumentNullException.ThrowIfNull(air);
        var c=s.Generator??throw new InvalidOperationException("HF2C HF1 missing generator");
        Require(Text(s.AhuOwnerId)&&Text(s.GeneratorId)&&Text(s.CommonCalendarSourceId)&&
            c.IndependentProductionGenerator&&!c.AutomaticNominalPower&&c.GeneratorKind==H5056GeneratorKind.Boiler&&
            c.Fuel==H5056EnergyCarrier.NaturalGas&&c.Section18BoilerFamily==H5056Section18BoilerFamily.Standard&&
            c.NominalPowerKilowatts is double kw&&Positive(kw)&&c.ConstructionYear.HasValue&&c.BoilerInstallation is not null,
            "explicit canonical standard gas boiler nameplate, year and installation required");
        var nominal=c.NominalPowerKilowatts!.Value;var installation=c.BoilerInstallation!.Validate(c);
        Require(installation.BurnerFanType is H5056AuxiliaryBurnerFanType.None or H5056AuxiliaryBurnerFanType.GasOrOil,"unsupported burner");
        var selector=new H5056Section18BoilerSelector(H5056Section18FuelClass.Gaseous,H5056Section18BoilerFamily.Standard,c.ConstructionYear!.Value,nominal);
        Require(c.Section18BoilerSelector is null||c.Section18BoilerSelector==selector,"competing section 18 source");
        var resolved=H5056Section18BoilerDefaultCatalog.Resolve(selector);var r=resolved.Row;
        Require(r.C.HasValue&&r.D.HasValue,"missing printed part-load coefficients");
        var local=s.LocalInlets.ToArray();var a=air.ToArray();var combined=s.CombinedInlets?.ToArray();
        Require(combined is null||exactAir&&local.Length==0,"combined Eq74 input requires verified native air and no separate local inlet");
        var owners=combined is null?local.Select(l=>(l.Owner,l.SourceId,l.LocalAuxiliary)).ToArray():
            combined.Select(l=>(l.Owner,l.SourceId,l.LocalAuxiliary)).ToArray();
        Require(owners.Length>=2&&a.Length==owners.Length&&owners.Select(x=>x.Owner.ZoneId.Value).Distinct().Count()==owners.Length&&
            a.Select(x=>x.ZoneId).Distinct().Count()==a.Length&&a.Select(x=>x.ZoneId).ToHashSet().SetEquals(owners.Select(x=>x.Owner.ZoneId.Value))&&
            owners.Select(x=>x.SourceId).Distinct().Count()==owners.Length&&owners.Select(x=>x.Owner.SystemId).Distinct().Count()==1,"complete unique shared zone roster and local source identities required");
        foreach(var l in owners){l.Owner.Validate();Require(l.Owner.GeneratorId==s.GeneratorId&&l.Owner.Kind==c.GeneratorKind&&l.Owner.Carrier==c.Fuel&&l.Owner.ServesHeating&&!l.Owner.ServesDhw&&Text(l.SourceId)&&Energy(l.LocalAuxiliary),"conflicting owner or invalid auxiliary inlet");}
        Require(local.All(l=>Energy(l.PreparedZoneHeat)),"invalid partitioned room heat inlet");
        if(combined is not null)
            foreach(var l in combined)
            {
                var ar=a.Single(b=>b.ZoneId==l.Owner.ZoneId.Value).AirHeating;
                Require(Energy(l.PreparedCombined)&&Energy(l.IndirectAirReference)&&Enumerable.Range(0,12).All(m=>
                    Near(l.IndirectAirReference[m],ar.IndirectSupply[m])),"combined Eq74/indirect Eq188 reference mismatch");
            }
        foreach(var b in a)Require((exactAir?b.AirHeating.SourceClosed&&(b.AirHeating.InterpretationProfileId==H5056AirHeatingCalculator.SourceExactIndirectProfileId||b.AirHeating.IndirectSupply.AnnualSum==0&&b.AirHeating.InterpretationProfileId=="AT2025-H5056-AIR-NOT-APPLICABLE"):
            !b.AirHeating.SourceClosed&&b.AirHeating.InterpretationProfileId=="HF2C-SHARED-INDIRECT-NONPOSTING")&&Energy(b.AirHeating.IndirectSupply)&&b.AirHeating.DirectSupply.AnnualSum==0&&b.AirHeating.FrostProtectionElectricity.AnnualSum==0,"only existing indirect Eq188 boundary; no mixed/direct/frost substitution");
        var days=s.HeatingDays.ToArray();var circuit=s.CircuitMeanCelsius.ToArray();var outdoor=s.OutdoorCelsius.ToArray();
        var calendar=new[]{31,28,31,30,31,30,31,31,30,31,30,31};
        Require(Positive(s.ReferenceAreaSquareMetres)&&Positive(s.DailyHeatingHours)&&s.DailyHeatingHours<=24&&double.IsFinite(s.RoomCelsius)&&
            new[]{days,circuit,outdoor}.All(v=>v.Length==12&&v.All(double.IsFinite))&&days.Select((v,i)=>v>=0&&v<=calendar[i]).All(v=>v),"invalid explicit common monthly timebase");
        var airRows=a.Select(b=>new EawMonthlyGeneratorInlets.Contribution(s.GeneratorId,EawTechnicalService.AirHeating,
            "air:"+Uri.EscapeDataString(b.ZoneId),b.AirHeating.IndirectSupply));
        MonthlyValues<EnergyKWh> ah,q,zh;
        if(combined is null)
        {
            var inlet=EawMonthlyGeneratorInlets.Aggregate(new[]{s.GeneratorId},local.Select(l=>
                new EawMonthlyGeneratorInlets.Contribution(s.GeneratorId,EawTechnicalService.SpaceHeating,"room:"+l.SourceId,l.PreparedZoneHeat)).Concat(airRows)).Single();
            zh=inlet.For(EawTechnicalService.SpaceHeating);ah=inlet.For(EawTechnicalService.AirHeating);
            q=M(m=>zh[m]+ah[m]);
        }
        else
        {
            // Eq188 remains a diagnostic projection, never a second posting
            // against the Eq74 combined generator inlet.
            var inlet=EawMonthlyGeneratorInlets.Aggregate(new[]{s.GeneratorId},combined.Select(l=>
                new EawMonthlyGeneratorInlets.Contribution(s.GeneratorId,EawMonthlyGeneratorInlets.CombinedHeating,l.SourceId,l.PreparedCombined))).Single();
            q=inlet.For(EawMonthlyGeneratorInlets.CombinedHeating);
            ah=M(m=>a.Sum(b=>b.AirHeating.IndirectSupply[m]));
            zh=M(m=>combined.Sum(l=>l.PreparedCombined[m]-l.IndirectAirReference[m]));
        }
        Require(Enumerable.Range(0,12).All(m=>Near(zh[m]+ah[m],q[m])),"combined generator accounting balance");
        Require(Enumerable.Range(0,12).All(m=>q[m]<=1e-8||days[m]>0),"positive heat outside common calendar");
        var shortage=M(m=>{
            var available=new[]{new EawGeneratorDispatch.Capacity(s.GeneratorId,nominal*days[m]*s.DailyHeatingHours)};
            return (dispatch is null?EawGeneratorDispatch.AllocatePriority(q[m],available):dispatch.AllocatePriority(q[m],available)).UnservedEnergy;
        });
        // Never clip or pretend unmet heat was delivered. Above-nameplate loss operator is not admitted.
        Require(shortage.AnnualSum<=1e-8,"common boiler capacity shortfall at declared calendar");
        var row=new H5056HeatingGenerationInput(H5056HeatingGenerationRoute.SeparateBoiler,1,nominal,installation.Modulating,installation.Placement,H5056BoilerFuel.Gas,
            r.A,r.B,r.C!.Value,r.D!.Value,r.E,r.F,0,false,false,H5056CombinedBoilerDhwTemperatureBasis.NotApplicable,resolved.SourceNote);
        var zero=new double[12];var calculation=H5056HeatingGenerationCalculator.Calculate(row,q.ToArray(),zero,q.ToArray(),days,days,s.DailyHeatingHours,circuit,outdoor,s.ReferenceAreaSquareMetres,0,s.RoomCelsius,s.RoomCelsius,zero,H5056NormativeDefaults.HigherToLowerHeatingValueFactor(H5056EnergyCarrier.NaturalGas));
        var fuel=M(m=>q[m]+calculation.HeatingGenerationLosses[m]);
        var fan=H5056NormativeEquationKernel.Table57HeatingBurnerFanPowerKilowatts(nominal,installation.BurnerFanAge==H5056AuxiliaryComponentAge.From2004,false,installation.BurnerFanType!=H5056AuxiliaryBurnerFanType.None);
        var burner=M(m=>H5056NormativeEquationKernel.Eq248Or249HeatingBoilerAuxiliary(H5056NormativeEquationKernel.Eq250HeatingBoilerComponentPower(0,fan),calculation.Diagnostics.Months[m].RuntimeHours,installation.Modulating));
        var localAux=M(m=>owners.Sum(l=>l.LocalAuxiliary[m]));
        Require(Energy(fuel)&&Energy(burner)&&calculation.DhwGenerationLosses.AnnualSum==0,"invalid common fuel/auxiliary result");
        return new(s.AhuOwnerId,s.GeneratorId,nominal,resolved.SourceNote,Array.AsReadOnly(local),Array.AsReadOnly(a),zh,ah,q,calculation.Diagnostics,calculation.HeatingGenerationLosses,fuel,burner,localAux,shortage,s.CommonCalendarSourceId)
            {CombinedInlets=combined is null?null:Array.AsReadOnly(combined)};
    }
}
