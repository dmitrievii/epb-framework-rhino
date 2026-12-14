using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Ordinary frozen physical-source projection, not a second equipment registry.
/// No monthly energy values, synthetic pump identity, calendar or topology substitutions.
/// The established production gate remains closed until shared service posting is qualified.</summary>
public static class AhuMonthlySources
{
    public sealed record ZoneSource(string ZoneId,H5056HeatingEmissionInput? Emission,
        H5056HeatingDistributionInput? Distribution,double? ExplicitBranchLengthMetres,
        H5056NativeGeneratorIdentity? DeclaredIdentity);
    public sealed record Projection(string? AhuId,string? GeneratorId,double? PhysicalNominalKw,
        H5056GeneratorClassification? SharedGenerator,IReadOnlyList<ZoneSource> Zones,
        H5057AirHeatingTopology? AirTopology,IReadOnlyList<string> Blockers)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public AhuHeatingSources.Installation? Installation {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public H5056SharedHeatingUpstream.DeferredSource? UpstreamDeclaration {get;init;}
        public bool SourceInputsClosed=>false;
        public bool StatutoryAdmission=>false;
        public string HoldMessage=>"REF15B4-HF2-HOLD: exclusive hourly ISO52016; monthly source/settlement blockers: "+string.Join("; ",Blockers);
    }
    public static Projection Resolve(EawBuildingSystems s)=>Resolve(s,s.AhuMonthlyHeatingSources?.Installation);
    public static Projection Resolve(EawBuildingSystems s,AhuHeatingSources.Installation? installation)
    {
        ArgumentNullException.ThrowIfNull(s);
        var holds=new SortedSet<string>(StringComparer.Ordinal);
        var rows=new List<ZoneSource>();
        H5056GeneratorClassification? shared=null;
        var coil=s.HeatingCoil;
        var owner=s.Heating.Count==1?s.Heating[0].Data:null;
        var plant=owner?.ResolvedGenerationPlant;
        var g=plant?.Generators.Count==1?plant.Generators[0]:null;
        var rlt=s.Rlt.Count==1?s.Rlt[0].Data:null;
        var topology=rlt?.AirHeating?.Topology;
        if(coil is null||owner is null||plant?.Control.Mode!="Single"||g is null||coil.GeneratorId!=g.Id||plant.Control.PrimaryGeneratorId!=g.Id||
            !g.ServesHeating||g.ServesDhw||g.Kind!=H5056GeneratorKind.Boiler||g.Carrier!=H5056EnergyCarrier.NaturalGas)
            holds.Add("H5056_SHARED_GENERATOR_OWNERSHIP");
        if(g?.RatedThermalPowerKilowatts is not double kw||!double.IsFinite(kw)||kw<=0)
            holds.Add("H5056_COMMON_NAMEPLATE_MISSING");
        if(owner is not null)
        {
            var defs=owner.CoreDefinitions.OrderBy(d=>d.ZoneId.Value,StringComparer.Ordinal).ToArray();
            if(defs.Length<2||defs.Select(d=>d.ZoneId).Distinct().Count()!=defs.Length||!defs.Select(d=>d.ZoneId).ToHashSet().SetEquals(owner.ZoneIds))
                holds.Add("H5056_ZONE_SOURCE_ROSTER");
            foreach(var d in defs)
            {
                H5056HeatingEmissionInput? e=null;H5056HeatingDistributionInput? p=null;
                try{e=H5056ResolvedHeatingEquipment.Emission(d);p=H5056ResolvedHeatingEquipment.Distribution(d);}
                catch(Exception ex) when(ex is ArgumentException or InvalidOperationException or NotSupportedException or KeyNotFoundException)
                {holds.Add("H5056_EMISSION_DISTRIBUTION_SOURCE:"+d.ZoneId.Value);}
                var len=d.HeatingDistributionAuthoring?.BranchLengthMetres;
                rows.Add(new(d.ZoneId.Value,e,p,len,d.NativeGeneratorIdentity));
                if(e is not {SourceTranscribed:true}||p is not {SourceTranscribed:true})holds.Add("H5056_EMISSION_DISTRIBUTION_SOURCE:"+d.ZoneId.Value);
                // The qualified upstream operator is branch-only, constant temperature, no common main/riser.
                // Do not reinterpret a default main/riser as an absent physical pipe.
                if(p is null||p.SharedTwoPipeDistribution||p.SystemUnitCount!=1||p.CircuitControlMode!=H5056HeatingCircuitControlMode.Constant||
                    p.DistributionLocation!=H5056PipeLocation.NotApplicable||p.RiserLocation!=H5056PipeLocation.NotApplicable||
                    len is not double l||!double.IsFinite(l)||l<0)
                    holds.Add("H5056_INDEPENDENT_BRANCH_GEOMETRY:"+d.ZoneId.Value);
                if(d.NativeGeneratorIdentity is {} id&&(g is null||id.GeneratorId!=g.Id||id.ZoneId!=d.ZoneId||id.Kind!=g.Kind||id.Carrier!=g.Carrier||!id.ServesHeating||id.ServesDhw))
                    holds.Add("H5056_COMPETING_GENERATOR_IDENTITY:"+d.ZoneId.Value);
            }
            // Generator classification is derived once from the existing typed rows; AUTO per-zone
            // sizing is not a second installed nameplate. Explicit conflicting nameplates are rejected.
            if(!holds.Contains("H5056_SHARED_GENERATOR_OWNERSHIP")&&!holds.Contains("H5056_ZONE_SOURCE_ROSTER")&&!holds.Any(h=>h.StartsWith("H5056_COMPETING_GENERATOR_IDENTITY:",StringComparison.Ordinal))&&g?.RatedThermalPowerKilowatts is double rating&&double.IsFinite(rating)&&rating>0&&defs.Length>=2)
            {
                var candidates=defs.Select(d=>d.GeneratorClassification).ToArray();
                if(candidates.All(c=>c is {IndependentProductionGenerator:true,GeneratorKind:H5056GeneratorKind.Boiler,Fuel:H5056EnergyCarrier.NaturalGas,Section18BoilerFamily:H5056Section18BoilerFamily.Standard,ConstructionYear:not null,BoilerInstallation:not null}&&
                    (c.AutomaticNominalPower||c.NominalPowerKilowatts is null||c.NominalPowerKilowatts==rating)&&
                    (c.Section18BoilerSelector is null||c.Section18BoilerSelector.NominalPowerKilowatts==rating)))
                {
                    var normalized=candidates.Select(c=>c! with{NominalPowerKilowatts=rating,AutomaticNominalPower=false}).ToArray();
                    if(normalized.All(c=>c==normalized[0]))
                    {
                        var candidate=normalized[0];
                        try
                        {
                            _=candidate.BoilerInstallation!.Validate(candidate);
                            var selector=new H5056Section18BoilerSelector(H5056Section18FuelClass.Gaseous,H5056Section18BoilerFamily.Standard,candidate.ConstructionYear!.Value,rating);
                            if(candidate.Section18BoilerSelector is null||candidate.Section18BoilerSelector==selector)
                            {
                                var defaults=H5056Section18BoilerDefaultCatalog.Resolve(selector);
                                if(defaults.Row.C.HasValue&&defaults.Row.D.HasValue)shared=candidate;
                            }
                        }
                        catch(Exception ex) when(ex is ArgumentException or InvalidOperationException or NotSupportedException or KeyNotFoundException)
                        {holds.Add("H5056_BOILER_SECTION18_SOURCE_INVALID");}
                    }
                }
            }
            if(shared is null)holds.Add("H5056_BOILER_CLASSIFICATION_OR_NAMEPLATE_CONFLICT");
        }
        if(s.Dhw.Count>0||owner?.Dhw is not null||owner?.Storage is not null||owner?.ResolvedHourlyStorage is not null)
            holds.Add("H5056_DHW_STORAGE_SCOPE");
        if(rlt is null||topology!=H5057AirHeatingTopology.CentralOutdoorAirIndirect)
            holds.Add(topology==H5057AirHeatingTopology.CentralMixedAir?"H5056_MIXED_AIR_NOT_ADMITTED":"H5056_INDIRECT_AIR_SOURCE_MISSING");
        if(s.PhysicalProfileSources?.Air is {Count:1} air&&air[0].SensibleRecoveryEfficiency>.9)
            holds.Add("H5057_RECOVERY_OUTSIDE_CURRENT_CHARACTERISTIC_TABLE");
        if(s.CoolingCoil is not null&&s.AhuMonthlyCooling is null)
            holds.Add("H5058_CANONICAL_COOLING_CLASSIFICATION_MISSING");
        // No current ordinary authoring contract proves these time-dependent/ownership boundaries.
        // Do not treat presence of a physical pump roster or hourly power curve as proof of monthly hours.
        holds.Add("H5056_LOCAL_PUMP_CIRCUIT_AND_RUNTIME_SOURCE");
        holds.Add("H5056_COMMON_HEATING_CALENDAR_SOURCE");
        holds.Add("H5056_RECOVERABLE_LOSS_B8110_FEEDBACK_NOT_ADMITTED");
        holds.Add("H5057_H5058_PERIOD_AND_LOAD_SETTLEMENT_NOT_ADMITTED");
        if(s.CoolingCoil is not null)holds.Add("H5058_PHYSICAL_AUXILIARY_SOURCE_AND_CAPACITY_NOT_ADMITTED");
        holds.Add("H5050_ACTUAL_REF_ZUL_SIX_STATE_SETTLEMENT_NOT_ADMITTED");
        H5056SharedHeatingUpstream.DeferredSource? upstream=null;
        if(installation is not null)
        {
            try
            {
                upstream=AhuHeatingSources.Bind(s,installation);shared=upstream.Generator;
                holds.Remove("H5056_BOILER_CLASSIFICATION_OR_NAMEPLATE_CONFLICT");
                holds.Remove("H5056_LOCAL_PUMP_CIRCUIT_AND_RUNTIME_SOURCE");holds.Remove("H5056_COMMON_HEATING_CALENDAR_SOURCE");
                foreach(var c in upstream.Circuits)
                {
                    var i=rows.FindIndex(z=>z.ZoneId==c.Owner.ZoneId.Value);
                    rows[i]=rows[i] with{Distribution=c.Distribution,ExplicitBranchLengthMetres=c.BranchLengthMetres,DeclaredIdentity=c.Owner};
                    holds.Remove("H5056_INDEPENDENT_BRANCH_GEOMETRY:"+c.Owner.ZoneId.Value);
                }
                if(AhuHeatingCircuitBinding.Resolve(s,installation,upstream).Count==0)
                    holds.Add("H5056_LOCAL_PUMP_HOURLY_BINDING_NOT_ADMITTED");
            }
            catch(Exception ex) when(ex is ArgumentException or InvalidOperationException or NotSupportedException or KeyNotFoundException)
            {holds.Add("H5056_INSTALLATION_SOURCE_CONFLICT: "+ex.Message);}
        }
        return new(coil?.AhuId,g?.Id,g?.RatedThermalPowerKilowatts,shared,rows.AsReadOnly(),topology,holds.ToArray()){Installation=installation,UpstreamDeclaration=upstream};
    }
    public static string Explain(EawBuildingSystems s)=>Resolve(s).HoldMessage;
}
