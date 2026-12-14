using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Analysis.Contracts;
using IVANCALC.Epb.Core.Building;
using System.Reflection;
using Grasshopper.Kernel;
using GH_IO.Serialization;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;

internal static class Ref13qHf3Tests
{
    public static void Run(BuildingModelSnapshot building,bool ref14b=false,bool ref14c8=false,bool ref14c11=false)
    {
        int checks=0;
        void Check(bool ok,string name){if(!ok)throw new InvalidOperationException(name);Console.WriteLine("PASS "+name);checks++;}
        void Reject(Action a,string name){try{a();}catch(InvalidOperationException){Check(true,name);return;}throw new InvalidOperationException("Unexpected success: "+name);}
        // Same six gross envelope faces, floor area and volume as the native box.
        // No Rhino Brep or actual native archive is available in this stub test.
        BoundaryRecord Face(string id,BoundaryRole role,BoundaryConditionKind condition,double area,double tilt,double az,double min,double max)=>new(){BoundaryId=id,BuildingId="B",StoreyId="S",ZoneId="Z1",GeometryRevision=id+"-G",Role=role,Condition=condition,ThermalTreatment=condition==BoundaryConditionKind.Ground?ThermalBoundaryTreatment.GroundCoupled:ThermalBoundaryTreatment.External,GrossAreaM2=area,NetOpaqueAreaM2=area,TiltDegrees=tilt,AzimuthDegrees=az,MinimumElevationM=min,MaximumElevationM=max};
        building.Boundaries=new[]{Face("N",BoundaryRole.Wall,BoundaryConditionKind.Outdoors,30,90,0,0,3),Face("E",BoundaryRole.Wall,BoundaryConditionKind.Outdoors,30,90,90,0,3),Face("S",BoundaryRole.Wall,BoundaryConditionKind.Outdoors,30,90,180,0,3),Face("W",BoundaryRole.Wall,BoundaryConditionKind.Outdoors,30,90,270,0,3),Face("R",BoundaryRole.Roof,BoundaryConditionKind.Outdoors,100,0,0,3,3),Face("G",BoundaryRole.Floor,BoundaryConditionKind.Ground,100,180,0,0,0)};
        object Climate(bool duplicate){var d=new GH_TestDataAccess().WithInput(0,"AT_NORMATIVE").WithInput(2,ResidentialExample.CadastralCommunity).WithInput(3,ResidentialExample.Elevation);if(duplicate)d.WithInput(5,ResidentialExample.DesignTemperature);new ClimateComponent().TestSolve(d);return d.Data[0]!;}
        var construction=new GH_TestDataAccess().WithInput(0,building);
        var roles=new[]{EawConstructionRole.ExternalWall,EawConstructionRole.Roof,EawConstructionRole.GroundFloor,EawConstructionRole.GroundWall,EawConstructionRole.InternalWall,EawConstructionRole.InterzoneFloor,EawConstructionRole.FloorOverOutdoorAir,EawConstructionRole.FloorOverUnconditionedSpace};
        for(int i=0;i<roles.Length;i++)construction.WithInput(i+1,OpaquePresetLibrary.ForRole(roles[i])[1].Token);
        new ConstructionSetComponent().TestSolve(construction);
        object Edit(ZoneManagerComponent m,string method,params object[] args)=>typeof(ZoneManagerComponent).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(m,args)!;
        EawZoneAssignmentPlan Plan(ZoneManagerComponent m){var d=new GH_TestDataAccess().WithInput(0,building);m.TestSolve(d);return (EawZoneAssignmentPlan)d.Data[0]!;}
        void Configure(ZoneManagerComponent m){_=Plan(m);Edit(m,"SetMode","Functional");Edit(m,"ActivateSet","Default");Edit(m,"SetProfile","WG_1_2");Edit(m,"SetMode","Systems");Edit(m,"ActivateSet","Default");Edit(m,"SetSystemService","Cooling","NOT_INSTALLED");Edit(m,"SetSystemService","Heating","NOT_INSTALLED");Edit(m,"SetSystemService","Ventilation","NATURAL");_=Plan(m);}
        if(ref14c8||ref14c11)
        {
            var m=new ZoneManagerComponent();Configure(m);Edit(m,"SetMode","Functional");Edit(m,"ActivateSet","Default");Edit(m,"SetProfile","OFFICE");Edit(m,"SetMode","Systems");Edit(m,"ActivateSet","Default");Edit(m,"SetSystemService","Heating","DISTRICT_HEATING");Edit(m,"SetSystemService","Cooling","NOT_INSTALLED");Edit(m,"SetSystemService","Ventilation","MECHANICAL_AIR_RENEWAL_NO_HR");Edit(m,"SetVentilationAdvanced",false,0d,0d);Edit(m,"SetLightingMethod","Benchmark");
            EawModel M(){var d=new GH_TestDataAccess().WithInput(0,Climate(false)).WithInput(1,building).WithInput(2,construction.Data[0]!).WithInput(3,Plan(m));new EpbModelComponent().TestSolve(d);return ((EawModelGoo)d.Data[0]!).Value;}
            EawCalculationResultData C(EawModel x){var d=new GH_TestDataAccess().WithInput(0,new EawModelGoo(x)).WithInput(1,true).WithInput(2,"MONTHLY").WithInput(7,"OFF");new EawCalculateCompleteComponent().TestSolve(d);return ((EawResultGoo)d.Data[0]!).Value.Data!;}
            void Print(EawCalculationResultData r){Console.WriteLine("REF14C8 NATIONAL status="+r.Status+" complete="+r.IsComplete+" states="+r.Scenarios.Count+" profile="+r.CalculationProfileId);foreach(var x in r.Scenarios)Console.WriteLine("STATE "+x.CoreScenario+" metrics="+string.Join(",",x.Metrics.Keys)+" carrier="+x.CarrierLedger.Count);foreach(var d in r.Diagnostics)Console.WriteLine(d.Code+": "+d.Message);}
            if(ref14c11)
            {
                EawModel AssessmentModel(EpbModelComponent component,bool nat=true)
                {
                    var planDa=new GH_TestDataAccess().WithInput(0,building);m.TestSolve(planDa);
                    var assignment=(EawZoneAssignmentPlan)planDa.Data[0]!;
                    if(assignment.IsPlaceholder)foreach(var x in ((EawDiagnosticsGoo)planDa.Data[9]!).Value.Entries)Console.WriteLine("PLAN "+x.Code+" "+x.Message);
                    var d=new GH_TestDataAccess().WithInput(0,Climate(nat)).WithInput(1,building).WithInput(2,construction.Data[0]!).WithInput(3,assignment);
                    component.TestSolve(d);return ((EawModelGoo)d.Data[0]!).Value;
                }
                var component=new EpbModelComponent();
                var original=AssessmentModel(component);
                Check(original.CoreProject!.RegulatoryContext.AssessmentType==AssessmentType.NewBuilding,"legacy default retains new building");
                Edit(m,"SetPhysicalServiceView","Heating");Edit(m,"SetPhysicalOption","Control","MANUAL_VALVES");
                Edit(m,"SetHeatingPipeInsulation","EqualDiameterPre2025");Edit(m,"SetHeatingBranchInsulation","OneThird");Edit(m,"SetHeatingFittingsInsulated","False");Edit(m,"SetNightVentilationAvailable",false);
                Edit(m,"SetDefaultDhw","SAME_AS_HEATING");Edit(m,"SetDhwOption","DhwInsulation","EqualDiameterPre2025");
                var method=typeof(EpbModelComponent).GetMethod("SetNationalAssessment",BindingFlags.Instance|BindingFlags.NonPublic)!;
                void Set(EpbModelComponent p,AssessmentType? a)=>method.Invoke(p,new object?[]{a});
                var assessmentBefore=AssessmentModel(component);Set(component,AssessmentType.MajorRenovation);var assessmentAfter=AssessmentModel(component);
                Check(assessmentAfter.CoreProject!.RegulatoryContext.AssessmentType==AssessmentType.MajorRenovation&&assessmentBefore.ValueFingerprint!=assessmentAfter.ValueFingerprint,"explicit assessment reaches canonical project and cache fingerprint");
                var h=assessmentAfter.HeatingDhwDefinitions.Single();
                var ed=H5056ResolvedHeatingEquipment.Emission(h);var dd=H5056ResolvedHeatingEquipment.Distribution(h);
                Console.WriteLine("C11 EMISSION "+ed);Console.WriteLine("C11 DIST "+dd);Console.WriteLine("C11 DHW "+h.DhwTopology);Console.WriteLine("C11 RLT "+assessmentAfter.RltDefinitions.Single());Console.WriteLine("C11 LIGHT "+assessmentAfter.LightingDefinitions.Single());Console.WriteLine("C11 VENT "+assessmentAfter.CoreProject!.VentilationDefinitions.Single());Console.WriteLine("C11 COUPLED "+H5056ActualReferenceMethod.IsCoupledNwgSecondary(h));
                Check(dd.DistributionInsulation==H5056PipeInsulationRatio.EqualDiameterPre2025&&dd.RiserInsulation==H5056PipeInsulationRatio.EqualDiameterPre2025&&dd.BranchInsulation==H5056PipeInsulationRatio.OneThird,"historical heating main/riser and independent branch properties bound");
                Check(h.DhwTopology!.LossInput.DistributionInsulation==H5056PipeInsulationRatio.EqualDiameterPre2025&&h.DhwTopology.LossInput.RiserInsulation==H5056PipeInsulationRatio.EqualDiameterPre2025,"historical DHW main/riser properties bound");
                var assessmentChunk=new GH_Chunk();typeof(EpbModelComponent).GetMethod("WriteNationalAssessment",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(component,new object[]{assessmentChunk});
                var assessmentRestored=new EpbModelComponent();typeof(EpbModelComponent).GetMethod("ReadNationalAssessment",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(assessmentRestored,new object[]{assessmentChunk});
                Check(AssessmentModel(assessmentRestored).ValueFingerprint==assessmentAfter.ValueFingerprint,"assessment persistence stub reproduces exact model fingerprint");
                var result=C(assessmentAfter);Print(result);Console.WriteLine("C11 ADMISSION annual="+(result.NwgIndependentComparison?.AnnualRequirementAdmission is not null)+" actual="+(result.ActualPairValidatedProduction is not null)+" requirement="+result.SixStateProduction?.RkRequirement);
                Check(result.Scenarios.Count==6&&!result.IsComplete&&!result.Scenarios.Any(s=>s.AutomaticCompliance),"major renovation executes six comparative states only");
                Check(result.NwgIndependentComparison?.HeightCorrectedRequirement is not null,"independent annual RK requirement available");
                Set(component,null);Check(AssessmentModel(component).ValueFingerprint==assessmentBefore.ValueFingerprint,"reset restores original new building fingerprint");
                void Admission(string label,EawCalculationResultData r,double expectedCooling)
                {
                    Console.WriteLine($"C11 {label} actual={r.ActualPairValidatedProduction is not null} annual={r.NwgIndependentComparison?.AnnualRequirementAdmission is not null} cooling={r.NwgIndependentComparison?.AnnualReferenceCoolingLimit?.SpecificAnnualLimit:R} requirement={r.SixStateProduction?.RkRequirement}");
                    Check(r.Scenarios.Count==6&&!r.IsComplete&&!r.SourceClosure.IsClosed&&!r.Scenarios.Any(x=>x.AutomaticCompliance),label+" six comparative states, source-open");
                    Check(r.NwgIndependentComparison?.AnnualReferenceCoolingLimit is {} limit && Math.Abs(limit.SpecificAnnualLimit-expectedCooling)<1e-10,label+" independent annual cooling authority exposed");
                    Check(r.ActualPairValidatedProduction is not null,label+" existing Actual RK/SK engineering admission");
                    Check(r.NwgIndependentComparison?.AnnualRequirementAdmission is not null&&r.SixStateProduction?.RkRequirement is {NormativeLimitAvailable:false,AllowableEeb:not null,AllowablePeb:null},label+" independent annual RK engineering admission without statutory limit");
                    Check(r.Scenarios.All(sc=>Enumerable.Range(0,12).All(i=>Math.Abs(sc.Metrics["EEB"].Values[i]-sc.CarrierLedger.Where(row=>row.Use.ToString()!="Humidification"&&!row.UncooledNwgFanOutsideCertificateScope).Sum(row=>row.IsExport?-row.Values[i]:row.Values[i]))<1e-8)),label+" monthly carrier reconciliation");
                    foreach(var sc in r.Scenarios)Console.WriteLine($"C11 ANNUAL {label} {sc.CoreScenario} EEB={sc.Metrics["EEB"].Annual:R} KEB={(sc.Metrics.TryGetValue("KEB",out var keb)?keb.Annual:0):R}");
                }
                Admission("LE",result,0d);
                Set(component,AssessmentType.MajorRenovation);
                Edit(m,"SetSystemService","Ventilation","NATURAL");Edit(m,"SetNightVentilationAvailable",true);Edit(m,"SetSystemService","Cooling","AIR_COOLED_ROOM_COMPRESSION");_ = AssessmentModel(component);Edit(m,"SetCoolingPhysicalEquipment",new EawCoolingPhysicalEquipment(5d));
                var dx=C(AssessmentModel(component));Print(dx);Admission("DX",dx,19.95d);
                Edit(m,"SetCoolingPhysicalEquipment",new EawCoolingPhysicalEquipment(7d));var dx2=C(AssessmentModel(component));
                Check(dx.SixStateProduction!.RkRequirement==dx2.SixStateProduction?.RkRequirement&&dx.NwgIndependentComparison!.AnnualReferenceCoolingLimit==dx2.NwgIndependentComparison?.AnnualReferenceCoolingLimit,"annual RK requirement independent of installed cooling rating");
                var heater11=new H5057AirHeatingDefinition(H5057AirHeatingTopology.CentralOutdoorAirIndirect,SourceInputsClosed:true,SourceNote:"Qualification declared indirect air heater");
                var evap11=new H5057HumidifierDefinition(H5057HumidifierKind.Evaporative,H5057HumidityRequirement.WithTolerance,H5057EvaporativeHumidifierType.HighPressure,H5057EvaporativeControlKind.SpeedControlled,6d,SourceInputsClosed:true,SourceNote:"Qualification declared evaporative humidifier");
                Edit(m,"SetSystemService","Ventilation","MECHANICAL_AIR_RENEWAL");Edit(m,"SetVentilationSystemKind",H5057SystemKind.ConstantVolumeProcess);Edit(m,"SetVentilationAirTreatment","HEATING_HUMIDIFICATION_COOLING",35d,17d);Edit(m,"SetVentilationHeatRecovery","SENSIBLE",0.67d,0d);Edit(m,"SetSystemService","Cooling","RLT_PLUS_FANCOIL_COMPRESSION");Edit(m,"SetNightVentilationAvailable",false);Edit(m,"SetVentilationAdvanced",false,0d,0d);_ = AssessmentModel(component);Edit(m,"SetCoolingPhysicalEquipment",new EawCoolingPhysicalEquipment(5d));Edit(m,"SetVentilationEquipment",evap11,heater11);
                var kvs11=C(AssessmentModel(component));Print(kvs11);Admission("KVS",kvs11,19.95d);
                var refBoundaries=kvs11.NwgIndependentComparison!.States.Where(x=>x.MechanicalReference is not null).Select(x=>x.MechanicalReference!).ToArray();
                Check(refBoundaries.Length==2&&refBoundaries.All(x=>x.Eq9TracePresent&&Math.Abs(x.InstalledProcessVolumeM3-x.ExpectedProcessVolumeM3)<1e-8),"Ref RK/SK Eq9 thermal boundary and installed process volume independently exposed");
                Console.WriteLine($"REF14C11 NATIONAL checks {checks}/{checks}");
                checks=0;
                var inspector=typeof(EawCalculateCompleteComponent).GetMethod("ReferenceEquipmentInspection",BindingFlags.Instance|BindingFlags.NonPublic)!;
                var calc=new EawCalculateCompleteComponent();var inspectModel=AssessmentModel(component);
                var inspectDa=new GH_TestDataAccess().WithInput(0,new EawModelGoo(inspectModel)).WithInput(1,true).WithInput(2,"MONTHLY").WithInput(7,"OFF");calc.TestSolve(inspectDa);
                var inspectResult=((EawResultGoo)inspectDa.Data[0]!).Value.Data!;
                var inspection=(IReadOnlyList<PropertyValue>)inspector.Invoke(calc,null)!;
                Check(inspection.Count>0&&inspection.SequenceEqual(EquipmentResultProjection.ReferenceRows(inspectResult)),"Actual Calculate inspection uses emitted reference receipt");
                Check(inspection.Single(r=>r.Key=="Zul RK annual cooling requirement").Effective==PropertyValue.Number(inspectResult.NwgIndependentComparison!.AnnualReferenceCoolingLimit!.SpecificAnnualLimit,"kWh/(m²·a)"),"Annual cooling requirement retained as energy per area");
                Check(inspection.Single(r=>r.Key=="Independent statutory cooling machine rating").Status=="HOLD"&&inspection.Single(r=>r.Key=="Statutory admission").Effective=="No","No reference machine rating or statutory admission invented");
                Check(inspection.Count(r=>r.Key.Contains("thermal reference ventilation volume"))==2&&inspection.Count(r=>r.Key.Contains("installed process volume"))==2,"Ref RK/SK thermal and process volumes separately exposed");
                foreach(var row in inspection)Console.WriteLine("D3REFERENCE "+row);
                calc.TestSolve(new GH_TestDataAccess().WithInput(0,new EawModelGoo(inspectModel)).WithInput(1,false).WithInput(2,"MONTHLY"));
                Check(((IReadOnlyList<PropertyValue>)inspector.Invoke(calc,null)!).Count==0,"Run=false clears last national inspection");
                Console.WriteLine($"REF14D3 REFERENCE {checks}/{checks} PASS");return;
            }
            var model8=M();Check(model8.HeatingDhwDefinitions.Count==1&&model8.RltDefinitions.Count==1&&model8.CoolingDefinitions.Count==0,"ordinary national LE uses frozen H5056 and H5057 owner");
            var result8=C(model8);Print(result8);
            Check(result8.SixStateProduction is {AllSixPublished:true}&&result8.Scenarios.Count==6&&!result8.IsComplete,"six ordinary LE comparative states without statutory promotion");
            Check(result8.Scenarios.All(x=>!x.AutomaticCompliance&&new[]{"HEB","EEB","PEB","PEBnr","PEBr","CO2eq"}.All(k=>x.Metrics.TryGetValue(k,out var v)&&v.Values.Count==12&&v.Values.All(double.IsFinite))&&x.CarrierLedger.Count>0&&x.CarrierLedger.All(r=>r.Values.Count==12&&r.Values.All(double.IsFinite))),"six LE states have finite national comparative metrics and carrier series");
            foreach(var x in result8.Scenarios)Console.WriteLine($"LE BASE {x.CoreScenario} EEB={x.Metrics["EEB"].Annual:R} Electricity={x.Metrics["OperationalElectricity"].Annual:R} Ledger={x.CarrierLedger.Sum(r=>r.IsExport?-r.Annual:r.Annual):R}");
            Edit(m,"SetVentilationFans","CUSTOM_SFP",2000d,1500d,null!,null!,null!,null!);
            var edited=C(M());Print(edited);
            foreach(var x in edited.Scenarios)Console.WriteLine($"LE EDIT {x.CoreScenario} EEB={x.Metrics["EEB"].Annual:R} Electricity={x.Metrics["OperationalElectricity"].Annual:R} Ledger={x.CarrierLedger.Sum(r=>r.IsExport?-r.Annual:r.Annual):R}");
            Check(edited.Scenarios.Count==6&&!edited.IsComplete,"custom fan SFP retains six comparative LE states");
            Check(edited.Scenarios.Zip(result8.Scenarios).All(p=>Math.Abs(p.First.Metrics["EEB"].Annual-p.Second.Metrics["EEB"].Annual)>1e-6),"custom fan SFP changes comparative final energy");
            foreach(var pair in edited.Scenarios.Zip(result8.Scenarios).Take(1)){foreach(var row in pair.Second.CarrierLedger)Console.WriteLine($"BASE ROW {row.Path} {row.Carrier} {row.Use} {row.Annual:R}");foreach(var row in pair.First.CarrierLedger)Console.WriteLine($"EDIT ROW {row.Path} {row.Carrier} {row.Use} {row.Annual:R}");}
            Check(edited.Scenarios.Concat(result8.Scenarios).All(x=>Enumerable.Range(0,12).All(i=>Math.Abs(x.Metrics["EEB"].Values[i]-x.CarrierLedger.Sum(r=>r.IsExport?-r.Values[i]:r.Values[i]))<1e-8)),"all 144 monthly EEB values reconcile to signed comparative carrier rows");
            Edit(m,"SetSystemService","Ventilation","NATURAL");Edit(m,"SetSystemService","Cooling","AIR_COOLED_ROOM_COMPRESSION");Edit(m,"SetNightVentilationAvailable",true);
            var model9=M();Check(model9.HeatingDhwDefinitions.Count==1&&model9.RltDefinitions.Count==0&&model9.CoolingDefinitions.Count==1,"ordinary national DX uses frozen H5056 and H5058 owner");
            IVANCALC.Eaw.Orchestration.EawCalculationRequest Request(EawModel x)=>(IVANCALC.Eaw.Orchestration.EawCalculationRequest)typeof(EnergyAssessmentWorker).GetMethod("PrepareNativeRequest",BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,new object[]{x})!;
            IVANCALC.Eaw.Orchestration.EawOrchestrationResult Raw(EawModel x)=>new IVANCALC.Eaw.Orchestration.At2025EawCalculationOrchestrator().Calculate(Request(x));
            var result9=C(model9);Print(result9);Check(!result9.IsComplete&&!result9.Scenarios.Any(s=>s.AutomaticCompliance),"DX route not falsely promoted to complete national result");
            Check(result9.Scenarios.Count==0&&result9.Diagnostics.Any(d=>d.Code=="REF11T_COMPARATIVE_STATE_HOLD"&&d.Message.Contains("EAW-H5058-CAP-015")),"missing connected lighting power is an actionable ordinary result HOLD");
            double SumUse(EawScenarioResultData sc,int month,string use)=>sc.CarrierLedger.Where(r=>r.Use.ToString()==use).Sum(r=>r.IsExport?-r.Values[month]:r.Values[month]);
            bool Equal(double a,double b)=>Math.Abs(a-b)<1e-8;
            EawCalculationResultData Qualify(string label,EawModel model){var res=C(model);
                Check(res.SixStateProduction is {AllSixPublished:true}&&res.Scenarios.Count==6&&!res.IsComplete&&res.Scenarios.All(sc=>!sc.AutomaticCompliance),label+" six comparative states only");
                Check(res.Scenarios.All(sc=>sc.Metrics["KEB"].Annual>0&&Enumerable.Range(0,12).All(i=>Equal(sc.Metrics["EEB"].Values[i],sc.CarrierLedger.Where(r=>r.Use.ToString()!="Humidification").Sum(r=>r.IsExport?-r.Values[i]:r.Values[i]))&&Equal(sc.Metrics["KEB"].Values[i],SumUse(sc,i,"Cooling")+(sc.Metrics.TryGetValue("VentilationCoolingEnergy",out var cv)?cv.Values[i]:0))&&Equal(SumUse(sc,i,"Ventilation"),(sc.Metrics.TryGetValue("VentilationHeatingEnergy",out var hv)?hv.Values[i]:0)+(sc.Metrics.TryGetValue("VentilationCoolingEnergy",out var vf)?vf.Values[i]:0)))),label+" 72 monthly EEB, QKEB and exclusive fan ownership balances");
                foreach(var sc in res.Scenarios)Console.WriteLine($"C9 {label} {sc.CoreScenario} EEB={sc.Metrics["EEB"].Annual:R} KEB={sc.Metrics["KEB"].Annual:R} VENT={sc.CarrierLedger.Where(r=>r.Use.ToString()=="Ventilation").Sum(r=>r.Annual):R} LIGHT={sc.CarrierLedger.Where(r=>r.Use.ToString()=="Lighting").Sum(r=>r.Annual):R}");return res;}
            bool Same(EawCalculationResultData a,EawCalculationResultData b)=>a.Scenarios.Count==b.Scenarios.Count&&a.Scenarios.All(x=>{var y=b.Scenarios.Single(z=>z.CoreScenario==x.CoreScenario);return x.Metrics.All(k=>y.Metrics.TryGetValue(k.Key,out var v)&&k.Value.Values.SequenceEqual(v.Values))&&x.CarrierLedger.Count==y.CarrierLedger.Count&&x.CarrierLedger.Zip(y.CarrierLedger).All(p=>p.First.Carrier==p.Second.Carrier&&p.First.Use==p.Second.Use&&p.First.Values.SequenceEqual(p.Second.Values));});
            double Capacity(EawModel model){var raw=Raw(model);var kw=raw.ApEquivalentRltCoolingComparison?.Cooling?.Zones.Single().Eq19To25?.Machines.Single().NominalCoolingCapacityKilowatts??0;
                Check(kw>0&&raw.Diagnostics.Any(d=>d.Code=="REF14C9_DX_RK_DESIGN_FIXED")&&raw.ApEquivalentH5050Settlement?.NwgUnifiedAllowable is {ReferenceClimate:not null,SiteClimate:not null},"auto DX fixed RK design and independent Zul heating receipt");
                var u=raw.ApEquivalentH5050Settlement!.NwgUnifiedAllowable!;Check(u.ReferenceClimate!.Definition==u.SiteClimate!.Definition&&u.ReferenceClimate.CombinedPowerKw==u.SiteClimate.CombinedPowerKw&&new[]{u.ReferenceClimate,u.SiteClimate}.All(x=>x.NwgAir?.Cooling?.Zones.Single().Eq19To25?.Machines.Single().NominalCoolingCapacityKilowatts==kw),"same independently sized Zul heating design and fixed installed cooling comparator in both climates");
                Console.WriteLine("C9 CAPACITY "+kw.ToString("R",System.Globalization.CultureInfo.InvariantCulture));return kw;}
            Edit(m,"SetCoolingPhysicalEquipment",new EawCoolingPhysicalEquipment(5d));var declared=Qualify("DECLARED_DX",M());
            Edit(m,"SetSystemService","Ventilation","MECHANICAL_AIR_RENEWAL_NO_HR");Edit(m,"SetNightVentilationAvailable",false);var combined=Qualify("DECLARED_DX_LE",M());
            Check(combined.Scenarios.All(x=>x.CarrierLedger.Where(r=>r.Use.ToString()=="Ventilation").Sum(r=>r.Annual)>0)&&declared.Scenarios.All(x=>x.CarrierLedger.All(r=>r.Use.ToString()!="Ventilation")),"combined LE fan is counted once; natural DX has no mechanical fan owner");
            Edit(m,"SetSystemService","Ventilation","NATURAL");Edit(m,"SetNightVentilationAvailable",true);Edit(m,"SetCoolingPhysicalEquipment",new object[]{null!});Edit(m,"SetLightingMethod","FastTrack");var autoModel=M();var auto=Qualify("AUTO_FASTTRACK",autoModel);var kw=Capacity(autoModel);
            var rk=autoModel with {ClimateBasis=IVANCALC.Eaw.Core.Model.ClimateBasis.Reference};Check(Same(auto,C(rk)),"auto DX comparative results independent of selected climate");
            Edit(m,"SetCoolingPhysicalEquipment",new EawCoolingPhysicalEquipment(kw));Check(Same(auto,C(M())),"automatically fixed DX rating reproduces manual physical rating bit-for-bit");
            Edit(m,"SetCoolingPhysicalEquipment",new object[]{null!});Edit(m,"SetLightingMethod","Benchmark");Edit(m,"SetLightingPower",8d);var benchModel=M();var bench=Qualify("AUTO_BENCHMARK_8",benchModel);var bk=Capacity(benchModel);
            Edit(m,"SetLightingPower",12d);var bench2Model=M();var bench2=Qualify("AUTO_BENCHMARK_12",bench2Model);var bk2=Capacity(bench2Model);
            Check(bk2>bk&&bench.Scenarios.Zip(bench2.Scenarios).All(p=>p.First.Metrics["BelEB"].Values.SequenceEqual(p.Second.Metrics["BelEB"].Values)),"declared lighting power changes Annex A rating but not benchmark lighting energy");
            Edit(m,"SetLightingPower",new object[]{null!});Check(C(M()).Scenarios.Count==0,"resetting declared lighting power restores explicit sizing HOLD");
            // REF14C10: source-open topology becomes eligible only after actual physical authoring.
            var heater=new H5057AirHeatingDefinition(H5057AirHeatingTopology.CentralOutdoorAirIndirect,SourceInputsClosed:true,SourceNote:"Qualification declared indirect air heater");
            var evap=new H5057HumidifierDefinition(H5057HumidifierKind.Evaporative,H5057HumidityRequirement.WithTolerance,H5057EvaporativeHumidifierType.HighPressure,H5057EvaporativeControlKind.SpeedControlled,6d,SourceInputsClosed:true,SourceNote:"Qualification declared evaporative humidifier");
            var steam=new H5057HumidifierDefinition(H5057HumidifierKind.Steam,H5057HumidityRequirement.WithTolerance,SteamTechnology:H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance,SourceInputsClosed:true,SourceNote:"Qualification declared steam humidifier");
            Edit(m,"SetSystemService","Ventilation","MECHANICAL_AIR_RENEWAL");Edit(m,"SetVentilationSystemKind",H5057SystemKind.ConstantVolumeProcess);Edit(m,"SetVentilationAirTreatment","HEATING_HUMIDIFICATION_COOLING",35d,17d);Edit(m,"SetVentilationHeatRecovery","SENSIBLE",0.67d,0d);Edit(m,"SetSystemService","Cooling","RLT_PLUS_FANCOIL_COMPRESSION");Edit(m,"SetNightVentilationAvailable",false);Edit(m,"SetVentilationAdvanced",false,0d,0d);Edit(m,"SetCoolingPhysicalEquipment",new EawCoolingPhysicalEquipment(5d));
            Check(!M().RltDefinitions.Single().SourceInputsClosed,"KVS template alone retains source hold");
            Edit(m,"SetVentilationEquipment",evap,null!);Check(!M().RltDefinitions.Single().SourceInputsClosed,"KVS humidifier alone cannot close process inputs");
            Edit(m,"SetVentilationEquipment",evap,heater);var kvs=M();Check(kvs.RltDefinitions.Single() is {SourceInputsClosed:true,SystemKind:H5057SystemKind.ConstantVolumeProcess}&&kvs.RltDefinitions.Single().Humidifier==evap&&kvs.RltDefinitions.Single().AirHeating==heater,"KVS physical input reaches typed owner");
            var kr=Raw(kvs);var kc=Qualify("KVS_COMBINED",kvs);
            var krec=kr.ApEquivalentH5050Settlement!;
            Check(kc.Scenarios.All(sc=>Enumerable.Range(0,12).All(i=>Equal(sc.Metrics["BefEB"].Values[i],SumUse(sc,i,"Humidification"))))&&kc.Scenarios.Any(sc=>sc.Metrics["BefEB"].Annual>0),"KVS monthly humidification reconciles separately from EEB");
            Check(krec.States.Count==6&&krec.States.All(x=>x.ComparativeLedgerIndicators is not null&&x.CoolingAllocation is {UnallocatedKilowattHours:<=1e-8}&&x.HumidificationFinalEnergy is not null),"KVS combined existing service settlement with fully allocated cooling and humidifier receipt");
            Check(krec.NwgAllowableHeating?.AnnualReferenceCoolingLimit is {TechnologyFactor:0.3} limit&&Equal(limit.SpecificAnnualLimit,50*1.33*0.3)&&krec.NwgUnifiedAllowable is {IndependentReferenceHeating:not null,AnnualReferenceRequirement:not null},"existing annual cooling requirement and independent reference heating recovered without physical reference cooling invention");
            Console.WriteLine($"C10 KVS annual cooling requirement={krec.NwgAllowableHeating!.AnnualReferenceCoolingLimit!.SpecificAnnualLimit:R} kWh/m2");
            Check(krec.States.All(x=>!x.StatutoryAdmission)&&!kc.IsComplete,"comparative process state cannot promote statutory admission");
            Edit(m,"SetVentilationSystemKind",H5057SystemKind.VariableVolumeProcess);Edit(m,"SetVentilationHeatRecovery","HEAT_AND_MOISTURE",0.73d,0.5d);Edit(m,"SetVentilationEquipment",steam,heater);Check(!M().RltDefinitions.Single().SourceInputsClosed,"VVS template flow not explicit physical maximum");
            Edit(m,"SetVentilationAirflow","CUSTOM",600d,1d);var vvs=M();Check(vvs.RltDefinitions.Single() is {SourceInputsClosed:true,SystemKind:H5057SystemKind.VariableVolumeProcess,MaximumVolumeFlowCubicMetresPerHour:600d},"VVS explicit maximum flow and equipment reach typed owner");
            var vc=Qualify("VVS_COMBINED",vvs);
            Check(vc.Scenarios.All(sc=>Enumerable.Range(0,12).All(i=>Equal(sc.Metrics["BefEB"].Values[i],SumUse(sc,i,"Humidification"))))&&vc.Scenarios.Any(sc=>sc.Metrics["BefEB"].Annual>0),"VVS monthly humidification reconciles separately from EEB");
            // Explicit existing RLT-only branch; the engine must not publish uncovered demand as settled building energy.
            Edit(m,"SetSystemService","Cooling","WATER_COOLED_CENTRAL_COMPRESSION");_ = M();
            var coil=new EawRltOnlyCoolingBranch(H5058RltCoolingMediumKind.ChilledWater6_12,H5058HumidityRequirement.WithTolerance,H5058AirDistributionKind.InsideConditionedInsulated,H5058DistributionLocation.InsideBuilding,true,new H5058PumpCircuitDefinition(H5058PumpComponent.PlateEvaporator,H5058PumpValveKind.ThrottleOnOff,H5058PumpComponent.None));
            Edit(m,"SetCoolingPhysicalEquipment",new EawCoolingPhysicalEquipment(5d){RltOnlyBranch=coil});
            var only=M();Check(only.CoolingDefinitions.Single() is {CoolingTopology:H5058CoolingTopology.RltOnly,StaticCoolingSystem:H5058StaticCoolingSystemKind.None},"VVS AHU-only cooling uses a single physical cooling branch");
            var oraw=Raw(only);var orec=oraw.ApEquivalentH5050Settlement;var oc=C(only);
            Check(orec is not null&&orec.States.Any(x=>x.CoolingAllocation is {UnallocatedKilowattHours:>1e-8})&&orec.States.All(x=>x.CoolingAllocation is not {UnallocatedKilowattHours:>1e-8}||x.ComparativeLedgerIndicators is null)&&!oc.IsComplete&&!oc.Scenarios.Any(x=>x.AutomaticCompliance),"RLT-only uncovered demand stays outside complete building indicators");
            foreach(var x in orec!.States)Console.WriteLine($"C10 RLT_ONLY {x.Scenario} uncovered={x.CoolingAllocation?.UnallocatedKilowattHours:R} published={x.ComparativeLedgerIndicators is not null}");
            Edit(m,"SetVentilationEquipment",null!,null!);Check(!M().RltDefinitions.Single().SourceInputsClosed,"reset restores source hold");
            Console.WriteLine($"REF14C10 NATIONAL checks {checks}/{checks}");return;
        }
        var manager=new ZoneManagerComponent();Configure(manager);
        var plan=Plan(manager);var text=InstalledEquipmentAuthoring.Serialize(ResidentialExample.Equipment(plan));if(ref14b){
            typeof(ZoneManagerComponent).GetField("_activeSystemSetName",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(manager,null);
            bool Flag(string n)=>(bool)typeof(ZoneManagerComponent).GetProperty(n,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(manager)!;
            Check(!Flag("IsActiveSystemEditable")&&Flag("CanCreateBuildingEquipment"),"building creation independent of active system set");
            foreach(var starter in BuildingEquipmentAuthoring.Starters(plan)){
                var seed=BuildingEquipmentAuthoring.CreateSingle(plan,starter,starter==BuildingEquipmentAuthoring.Starter.GasInstantaneous?ResidentialExample.DesignTemperature:null,"synthetic declared starter");
                Check(BuildingEquipmentAuthoring.Fields(seed).Count>0,"typed creation without JSON import: "+starter);
            }
            text=BuildingEquipmentAuthoring.CreateSingle(plan,BuildingEquipmentAuthoring.Starter.GasInstantaneous,ResidentialExample.DesignTemperature,"synthetic declared gas owner");
            Edit(manager,"SaveBuildingEquipment",text);
        }else Edit(manager,"SetInstalledMonthlyEquipment",text);
        EawModel Model(ZoneManagerComponent m,bool duplicate=false){var d=new GH_TestDataAccess().WithInput(0,Climate(duplicate)).WithInput(1,building).WithInput(2,construction.Data[0]!).WithInput(3,Plan(m));new EpbModelComponent().TestSolve(d);return ((EawModelGoo)d.Data[0]!).Value;}
        var model=Model(manager);ResidentialExample.RequireOwner(model);Check(true,"single saved design-temperature owner; paired climate retained");
        Check(model.AuthoringDiagnostics.Any(d=>d.Code=="EAW-GH-MIXED-101"&&d.Message.Contains("H5056=1;"))&&!model.AuthoringDiagnostics.Any(d=>d.Message.Contains("have no installed heating system")),"final authoring diagnostics reflect actual equipment");
        var duplicate=Model(manager,true);Reject(()=>ResidentialExample.RequireOwner(duplicate),"duplicate design-temperature owner rejected before calculation");
        var dupRejected=false;try{var e=EnergyAssessmentWorker.Execute(duplicate,allowInstalledMigration:true);dupRejected=e.Result.Data?.Status=="Failed";}catch(InvalidOperationException ex){dupRejected=ex.Message.Contains("Declared site design temperature");}Check(dupRejected,"existing production duplicate guard retained");
        EawCalculationResultData Calc(EawModel m,bool run){var d=new GH_TestDataAccess().WithInput(0,new EawModelGoo(m)).WithInput(1,run).WithInput(2,"MONTHLY").WithInput(7,"OFF");new EawCalculateCompleteComponent().TestSolve(d);return ((EawResultGoo)d.Data[0]!).Value.Data!;}
        var pre=Calc(model,false);Check(pre.Status=="NotRun","Run=false stays preflight");Reject(()=>ResidentialExample.RequireCurrentResult(pre,model),"stale preflight output rejected");
        using var isolated=(IDisposable)typeof(EnergyAssessmentWorker).GetMethod("BeginValidationCacheIsolation",BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,null)!;
        var before=Calc(model,true);ResidentialExample.RequireCurrentResult(before,model);
        Check(before.SixStateProduction is {AllSixPublished:true}&&before.Scenarios.Count==6,"six comparative states through ordinary Calculate: "+string.Join(";",before.Diagnostics.Select(d=>d.Message)));
        Check(before.Scenarios.All(s=>!s.AutomaticCompliance&&new[]{"HEB","EEB","PEB","PEBnr","PEBr","CO2eq"}.All(k=>s.Metrics.TryGetValue(k,out var v)&&v.Values.Count==12&&v.Values.All(double.IsFinite))),"432 required monthly values finite, no statutory promotion");
        var chunk=new GH_Chunk();Edit(manager,"WriteMonthlyEquipment",chunk);var restored=new ZoneManagerComponent();Configure(restored);Edit(restored,"ReadMonthlyEquipment",chunk);var restoredModel=Model(restored);ResidentialExample.RequireOwner(restoredModel);
        Check(EawFingerprint.Of(model.InstalledPhysicalSelection)==EawFingerprint.Of(restoredModel.InstalledPhysicalSelection),"persisted owner exact in GH_Chunk stub");
        var after=Calc(restoredModel,true);ResidentialExample.RequireCurrentResult(after,restoredModel);
        Check(!before.WasCacheHit&&!after.WasCacheHit,"both restored and original calculations independently executed");
        Check(before.Scenarios.Zip(after.Scenarios).All(p=>p.First.Metrics.Keys.ToHashSet().SetEquals(p.Second.Metrics.Keys)&&p.First.Metrics.All(k=>k.Value.Values.SequenceEqual(p.Second.Metrics[k.Key].Values))),"restored owner calculation metrics identical");
        var report=new GH_TestDataAccess().WithInput(0,new EawResultGoo(new EawResult("HF3","HF3",false){Data=after}));new H5050ProductionReportComponent().TestSolve(report);
        Check(report.Data.GetValueOrDefault(0) is H5050ProductionReporting.Report {States.Count:6,RkRequirement:not null},"ordinary H5050 reporting receives six states and RK requirement");
        if(ref14b){
            var path="/equipment/generation/nominalPowerPerSystemKilowatts";
            Check(BuildingEquipmentAuthoring.Fields(text).Any(f=>f.Path==path&&!f.Editable),"single gas rating restricted by existing operator");
            bool rejected=false;try{_=BuildingEquipmentAuthoring.Apply(text,new Dictionary<string,string>{{path,"36"}});}catch(ArgumentException){rejected=true;}Check(rejected,"unadmitted rating edit refused before save");
            var nat="/climateAndAssessment/siteDesignOutdoorTemperatureCelsius";
            Check(BuildingEquipmentAuthoring.Fields(text).Any(f=>f.Path==nat&&f.Editable),"sole equipment design temperature editable");
            var changed=BuildingEquipmentAuthoring.Apply(text,new Dictionary<string,string>{{nat,"-15"}});Edit(manager,"SaveBuildingEquipment",changed);
            Check(Model(manager).InstalledPhysicalSelection!.ClimateAndAssessment.SiteDesignOutdoorTemperatureCelsius==-15,"design temperature reaches installed physical model");
            var result=Calc(Model(manager),true);Check(result.SixStateProduction is {AllSixPublished:true},"edited local temperature executes six states");

        }
        Console.WriteLine($"{(ref14b?"REF14B single":"HF3")} checks {checks}/{checks}");
    }
}
