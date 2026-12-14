using System.Text.Json;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Embedded read-only qualification fixtures. Never consulted by production dispatch.</summary>
public static class ValidationCatalogue
{
    public const string Stage = "REF13Q-HF3"; // Historical embedded golden fixture identity.
    public const string NativeQualificationStage = "EPB_CLEAN_B";
    private const string Prefix = "IVANCALC.Eaw.ValidationCatalogue.";
    private static readonly string[] Files = {"catalogue.json", "264-state-production-qualification.csv", "44-case-rk-requirement-binding.csv", "44-case-six-state-summary.csv", "gas-golden.json", "gas-project.json", "gas-inputs.json", "component-roster.json"};
    public static string Read(string name)
    {
        if (!Files.Contains(name, StringComparer.Ordinal)) throw new ArgumentException("Unknown validation resource.", nameof(name));
        using var stream = typeof(ValidationCatalogue).Assembly.GetManifestResourceStream(Prefix + name) ?? throw new InvalidOperationException("Missing embedded validation resource: " + name);
        using var reader = new StreamReader(stream); return reader.ReadToEnd();
    }
    public static void Export(string directory)
    {
        Directory.CreateDirectory(directory);
        foreach(var file in Files) File.WriteAllText(Path.Combine(directory,file),Read(file));
        File.WriteAllText(Path.Combine(directory,"README.txt"),"REF13Q frozen solver inventory: 44 configurations / 264 states. Not a fresh replay or native workflow admission. gas-golden.json is the independent managed gas regression reference.\n");
    }
    public static string NewEvidenceDirectory() => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"IVANCALC_REF16C", DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff", System.Globalization.CultureInfo.InvariantCulture)+"_"+Guid.NewGuid().ToString("N")[..8]);
    public sealed record Regression(int Cases,int States,int Values,int ExactValues,double MaxAbsoluteError,string Status);
    // Same physical fixture as the previously qualified REF13A production probe.
    // The target values are read only AFTER calculation; no target or case ID selects equipment.
    public static Regression ReplayGas()
    {
        var p=EawJson.DeserializeProject(Read("gas-project.json"));
        var repo=new At2025ClimateDataRepository();
        var loc=repo.FindLocationsByName(p.Location.Municipality).Single(x=>p.Location.ElevationMetres>=x.ElevationMinimumMetres&&p.Location.ElevationMetres<=x.ElevationMaximumMetres);
        p=p with{Location=p.Location with{CadastralCommunityNumber=loc.CadastralCommunityNumber},RegulatoryContext=p.RegulatoryContext with {AssessmentType=AssessmentType.MajorRenovation}};
        var rows=H5056PhysicalOperatorResolution.DescribeLegacyOperator(H5056HeatingDhwPreset.EfhGasCombination70_55);
        using var ap=JsonDocument.Parse(Read("gas-inputs.json"));
        var h=ap.RootElement.GetProperty("heating");var w=ap.RootElement.GetProperty("dhw");
        static double N(JsonElement j,string key)=>j.GetProperty(key).GetDouble();
        var dhw=rows.Dhw! with {DistributionInsulation=H5056PipeInsulationRatio.None,RiserInsulation=H5056PipeInsulationRatio.None,DistributionAndRiserApplicable=false,DistributionLengthMetres=N(w,"lengthVertLeit"),RiserLengthMetres=N(w,"lengthSteigLeit"),BranchLengthMetres=N(w,"lengthStichLeit"),SourceTranscribed=false,ProjectDeclaredAndValidated=false,Source="AP2266 actual DHW record"};
        var source=new H5056InstalledPhysicalSelection(p.UseZones.Single().Id,"Declared local gas from recovered physical fields",rows with {Generation=rows.Generation! with {NominalPowerPerSystemKilowatts=N(h,"P_H_KN")}},new H5056InstalledCatalogInputs("Declared design",H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation,-13.4))
        {HeatingDistribution=new H5056HeatingDistributionAuthoringDefinition(DistributionLocation:H5056PipeLocation.Unconditioned,RiserLocation:H5056PipeLocation.Unconditioned,DistributionInsulation:H5056PipeInsulationRatio.None,RiserInsulation:H5056PipeInsulationRatio.None,BranchInsulation:H5056PipeInsulationRatio.None,DistributionFittingsInsulated:false,RiserFittingsInsulated:false,BranchFittingsInsulated:false,DistributionLengthMetres:N(h,"lengthVertLeit"),RiserLengthMetres:N(h,"lengthSteigLeit"),BranchLengthMetres:N(h,"lengthAnbLeit"),DesignFlowTemperatureCelsius:70,DesignReturnTemperatureCelsius:55,SourceId:"AP2266 actual heating record"),DhwTopology=new H5056DhwPhysicalTopology(dhw,H5056DhwGeneratorConnection.SharedHeatingGenerator,"physical-gas-combi","AP2266 actual DHW record")};
        var def=source.Materialize();
        if(!H5056ActualReferenceMethod.IsDeclaredLocalInstantaneousGas(def))throw new InvalidOperationException("Fixture physical operator mismatch.");
        using var golden=JsonDocument.Parse(Read("gas-golden.json"));
        var expected=golden.RootElement.EnumerateArray().ToDictionary(x=>(x.GetProperty("basis").GetString()!,x.GetProperty("scenario").GetInt32(),x.GetProperty("metric").GetString()!),x=>x.GetProperty("values").EnumerateArray().Select(v=>v.GetDouble()).ToArray());
        int values=0,exact=0,states=0;double max=0;
        foreach(var basis in new[]{ClimateBasis.Reference,ClimateBasis.Site})
        {
            var req=new EawCalculationRequest(p,basis,null,null,null,new[]{def},EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault)){SiteDesignTemperature=new EawSiteDesignTemperature(-13.4,loc.CadastralCommunityNumber,p.Location.ElevationMetres,"Declared project design outdoor temperature (Climate component)")};
            var direct=new At2025EawCalculationOrchestrator().Calculate(req);
            if(!direct.SixStateProduction.AllSixPublished||direct.SixStateProduction.States.Count!=6)throw new InvalidOperationException("Expected six published comparative states.");
            foreach(var st in direct.SixStateProduction.States)
            {
                states++;var e=st.PublishedEnergy!;
                foreach(var (name,series) in new[]{("HeatingEnergyDemand",e.HeatingEnergyDemand.ToArray()),("FinalEnergyDemand",e.FinalEnergyDemand.ToArray()),("PrimaryEnergyDemand",e.PrimaryEnergyDemand.ToArray()),("PrimaryEnergyNonRenewable",e.PrimaryEnergyNonRenewable.ToArray()),("PrimaryEnergyRenewable",e.PrimaryEnergyRenewable.ToArray()),("CarbonDioxideEquivalentKilograms",e.CarbonDioxideEquivalentKilograms.ToArray())})
                {
                    var key=(basis.ToString(),(int)st.Scenario,name);
                    if(!expected.Remove(key,out var target)||series.Length!=12||target.Length!=12)throw new InvalidOperationException("Missing golden series: "+key);
                    for(int i=0;i<12;i++){
                        double diff=Math.Abs(series[i]-target[i]);
                        if(!double.IsFinite(diff)||diff>1e-8+1e-12*Math.Abs(target[i]))throw new InvalidOperationException($"Golden mismatch {key} month {i+1}: {series[i]:R} vs {target[i]:R}");
                        values++;if(series[i]==target[i])exact++;max=Math.Max(max,diff);
                    }
                }
            }
        }
        if(expected.Count!=0||values!=864)throw new InvalidOperationException("Incomplete golden replay.");
        return new(1,states,values,exact,max,"PASS");
    }
}
