using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5059_1;

// The original fixture materializer is shared with the 113-case core validator.
// This adapter uses the authored definitions, not the energy results, to exercise Calculate.
internal static class Ref7eGhProbe
{
    public static void Check(EawCalculationRequest request,EawOrchestrationResult run,string id)
    {
        var model=new EawModel("REF7E source-defined model",id,false) {
            CoreProject=request.Project,ClimateBasis=request.ClimateBasis,AuthoringRoute="AT_NORMATIVE",
            HeatingDhwDefinitions=request.HeatingDhwDefinitions,RltDefinitions=request.RltDefinitions,
            CoolingDefinitions=request.CoolingDefinitions,LightingDefinitions=request.LightingDefinitions,
            OpaqueSolarInputs=request.OpaqueSolarInputs,ThermalBridgeMethod=request.Policies.ThermalBridgeMethod };
        // Source-defined B8110-6-2 NWG variants, identical to the raw B8110 executor.
        if(id.StartsWith("T43-") || id.StartsWith("T44-"))
        {
            var v1=id.StartsWith("T43-");
            var lighting=new H5059LightingDefinition(request.Project.UseZones.Single().Id,
                v1?H5059LightingMethod.Benchmark:H5059LightingMethod.FastTrack,1.0,
                H5059LuminaireType.RasterPrismatic,H5059LampType.LedUnspecified,
                v1?H5059OccupancyControl.ManualOnOff:H5059OccupancyControl.AutoOnDimmed,
                v1?H5059ConstantLightSystem.NonDimmable:H5059ConstantLightSystem.LedL80DimmableEnclosedSurfaceClean,
                !v1,null,null,"B8110-6-2 NWG raw H5059 fixture input");
            model=model with {CoreProject=request.Project with {ExternalBalanceTransfers=ExternalBalanceTransfers.Empty},
                LightingDefinitions=new[]{new EawLightingSystemDefinition(lighting,1.0,"B8110 Table 11 standard room load")}};
        }
        var settings=EawReferenceCompatibleSettings.FromRequest(request);
        var json=ReferenceComparisonRuntime.Serialize(settings);
        var data=new GH_TestDataAccess().WithInput(0,new EawModelGoo(model)).WithInput(1,true).WithInput(2,"MONTHLY").WithInput(9,json);
        var component=new EawCalculateCompleteComponent();component.TestSolve(data);
        var expected=run.GetReferenceCompatibleResult();
        var got=data.Data.GetValueOrDefault(7) as EawReferenceCompatibleResult;
        if(expected is null || got is null || got.StatutoryAdmission || data.Data.GetValueOrDefault(0) is not null ||
            got.MonthlyHebKilowattHours.Zip(expected.MonthlyHebKilowattHours,(a,b)=>Math.Abs(a-b)).Any(x=>x>1e-8) ||
            got.ClimateBasis!=expected.ClimateBasis || got.State!=expected.State ||
            got.MethodSourceId!=expected.MethodSourceId || got.ClimateSourceId!=expected.ClimateSourceId ||
            data.Data.GetValueOrDefault(9) is not double specific || Math.Abs(specific-expected.AnnualHebSpecific)>1e-8)
            throw new InvalidOperationException("REF7E GH probe mismatch: "+id+"; "+data.Data.GetValueOrDefault(1)+"; "+data.Data.GetValueOrDefault(2));
        Console.WriteLine("REF7E_GH_PASS,"+id);
        // Exercise native authoring ports instead of a JSON settings panel, then bind the
        // typed study via the exact Assignment Plan -> EPB Model binding operator.
        var study=EawHebStudy.FromSettings(settings);
        var authored=Ref7fStudyProbe.Author(study);
        var preparedPlan=new EawZoneAssignmentPlan("Prepared fixture model study transfer",id,false);
        var plan=HebAuthoringRuntime.Attach(preparedPlan,authored);
        var bound=HebAuthoringRuntime.Bind(model,plan);
        var typedData=new GH_TestDataAccess().WithInput(0,new EawModelGoo(bound)).WithInput(1,true).WithInput(2,"MONTHLY");
        component.TestSolve(typedData);
        if(typedData.Data.GetValueOrDefault(10) is not EawHebStudyResult typed || typed.StatutoryAdmission || typed.States.Count!=1 ||
            typedData.Data.GetValueOrDefault(7) is not EawReferenceCompatibleResult typedReceipt || typedReceipt.StatutoryAdmission ||
            typedData.Data.GetValueOrDefault(0) is not null ||
            typedReceipt.MonthlyHebKilowattHours.Zip(expected.MonthlyHebKilowattHours,(a,b)=>Math.Abs(a-b)).Any(x=>x>1e-8) ||
            typedReceipt.ClimateBasis!=expected.ClimateBasis || typedReceipt.State!=expected.State || typedReceipt.ClimateSourceId!=expected.ClimateSourceId ||
            bound.ValueFingerprint==model.ValueFingerprint || plan.ValueFingerprint==preparedPlan.ValueFingerprint)
            throw new InvalidOperationException("REF7F typed study mismatch: "+id+"; "+typedData.Data.GetValueOrDefault(1)+"; "+typedData.Data.GetValueOrDefault(2));
        Console.WriteLine("REF7F_TYPED_PASS,"+id);
        if(id is "T5-F1-REAL_REFERENCE" or "T6-F1-REAL_REFERENCE")Ref7fStudyProbe.Pair(model,study,expected,id);

        // Negative checks on the same input without consuming an oracle or mutating the model.
        if(id=="T5-F1-REAL_REFERENCE")
        {
            void Reject(string input, bool execute=true,string mode="MONTHLY", object? extra=null)
            {
                var d=new GH_TestDataAccess().WithInput(0,model).WithInput(1,execute).WithInput(2,mode).WithInput(9,input);
                if(extra is not null)d.WithInput(8,extra);
                component.TestSolve(d);
                if(d.Data.GetValueOrDefault(0) is not null || d.Data.GetValueOrDefault(7) is not null || d.Data.GetValueOrDefault(9) is not null ||
                    ((IEnumerable<double>?)d.Data.GetValueOrDefault(8))?.Any()==true ||
                    !((string?)d.Data.GetValueOrDefault(1)??"").EndsWith(execute?"Failed":"NotRun"))
                    throw new InvalidOperationException("REF7E GH negative test failed: "+input);
                Console.WriteLine("REF7E_GH_NEGATIVE_PASS");
            }
            Reject("{}");Reject("not json");Reject(json,false);Reject(json,true,"ISO52016");Reject(json,true,"MONTHLY",new object());
            Reject(json.Replace("\"methodSourceId\":","\"unknown\":"));
            Reject(json.Replace("\"state\":\"Actual\"","\"state\":0"));
            Reject("{\"state\":\"Actual\",\"state\":\"Actual\"}");
        }
    }
}
