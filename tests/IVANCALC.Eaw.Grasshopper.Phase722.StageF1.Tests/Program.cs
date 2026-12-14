using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Runtime;

int p=0; void R(bool x,string n){if(!x)throw new Exception("FAIL "+n);p++;}
void P(GH_Component c,string panel,GH_Exposure exposure,string name){R(c.Category=="EAW"&&c.SubCategory==panel,c.GetType().Name+" panel");R(c.Exposure==exposure,c.GetType().Name+" exposure");R(c.Name==name,c.GetType().Name+" name");R(!string.IsNullOrWhiteSpace(c.Description),c.GetType().Name+" description");}
P(new AdaptiveProductComponent(),UiNormalization.AdaptivePanel,GH_Exposure.primary,"Adaptive Product");
P(new AdaptiveControlStrategyComponent(),UiNormalization.AdaptivePanel,GH_Exposure.primary,"Adaptive Settings");
P(new AdaptiveControlComponent(),UiNormalization.AdaptivePanel,GH_Exposure.primary,"Adaptive Control");
P(new AdaptiveProductStatesComponent(),UiNormalization.AdaptivePanel,GH_Exposure.secondary,"Adaptive State Catalog Override");
P(new AdaptiveEnvelopeStatesComponent(),UiNormalization.AdaptivePanel,GH_Exposure.secondary,"Adaptive State Override");
P(new DetailedAdaptiveEnvelopeStateComponent(),UiNormalization.AdaptivePanel,GH_Exposure.secondary,"Detailed State Override");
P(new AdaptiveControlSettingsComponent(),UiNormalization.AdaptivePanel,GH_Exposure.tertiary,"Adaptive Settings Override");
P(new AdaptiveControlSignalsComponent(),UiNormalization.AdaptivePanel,GH_Exposure.hidden,"Adaptive Signals — Validation");
P(new AdaptiveEnvelopeControlComponent(),UiNormalization.AdaptivePanel,GH_Exposure.tertiary,"Explicit Adaptive Control");
P(new AdaptiveEnvelopeAutoControlComponent(),UiNormalization.AdaptivePanel,GH_Exposure.tertiary,"Explicit Auto Control");
P(new ActiveFacadeComponent(),UiNormalization.AdaptivePanel,GH_Exposure.quarternary,"Active Facade");
P(new ActiveFacadeControlComponent(),UiNormalization.AdaptivePanel,GH_Exposure.quarternary,"Active Facade Control");
P(new ActivelyVentilatedFacadeStateComponent(),UiNormalization.AdaptivePanel,GH_Exposure.hidden,"AVF State — Validation");
P(new ActivelyVentilatedFacadeControlComponent(),UiNormalization.AdaptivePanel,GH_Exposure.hidden,"AVF Control — Validation");

P(new SystemsComponent(),UiNormalization.SystemsPanel,GH_Exposure.quarternary,"Systems");
P(new EawUniversalUnpackComponent(),UiNormalization.SystemsPanel,GH_Exposure.primary,"Unpack");
P(new HeatingAssemblerComponent(),UiNormalization.SystemsPanel,GH_Exposure.secondary,"Heating");
P(new EawSystemAdvancedHeatEmissionComponent(),UiNormalization.SystemsPanel,GH_Exposure.secondary,"Heat Emission");
P(new EawSystemAdvancedHeatingDistributionComponent(),UiNormalization.SystemsPanel,GH_Exposure.secondary,"Heating Distribution");
P(new EawSystemAdvancedHeatingStorageComponent(),UiNormalization.SystemsPanel,GH_Exposure.secondary,"Heating Storage");
P(new EawSystemAdvancedBoilerComponent(),UiNormalization.SystemsPanel,GH_Exposure.tertiary,"Boiler");
P(new EawSystemAdvancedHeatPumpComponent(),UiNormalization.SystemsPanel,GH_Exposure.tertiary,"Heat Pump");
P(new EawSystemAdvancedDistrictHeatComponent(),UiNormalization.SystemsPanel,GH_Exposure.tertiary,"District Heat");
P(new EawSystemAdvancedElectricHeatingComponent(),UiNormalization.SystemsPanel,GH_Exposure.tertiary,"Electric Heating");
P(new EawSystemAdvancedBivalentGeneratorComponent(),UiNormalization.SystemsPanel,GH_Exposure.tertiary,"Bivalent Generator");
P(new DhwAssemblerComponent(),UiNormalization.SystemsPanel,GH_Exposure.quarternary,"DHW");
P(new EawSystemAdvancedRltUnitComponent(),UiNormalization.SystemsPanel,GH_Exposure.quarternary,"RLT Unit");
P(new CoolingAssemblerComponent(),UiNormalization.SystemsPanel,GH_Exposure.septenary,"Cooling");
P(new EawSystemAdvancedCoolingDistributionComponent(),UiNormalization.SystemsPanel,GH_Exposure.septenary,"Cooling Distribution");
P(new CoolingGeneratorComponent(),UiNormalization.SystemsPanel,GH_Exposure.septenary,"Cooling Generator");
P(new EnergyChartsComponent(),UiNormalization.ResultsPanel,GH_Exposure.primary,"Energy Charts");
P(new GroundAuditComponent(),UiNormalization.AuditPanel,GH_Exposure.secondary,"Ground Audit");
P(new ClimateComponent(),"01 Climate",GH_Exposure.primary,"Climate");
R(new EawProjectLocationComponent().Exposure==GH_Exposure.hidden,"legacy Location retired from public palette");
R(new EawProjectMetadataComponent().SubCategory=="00 Workflow","Project Metadata moved to 00 Workflow");
R(UiNormalization.ClimateInputVisible(1,"AT_NORMATIVE"),"AT climate shows Place");
R(!UiNormalization.ClimateInputVisible(4,"AT_NORMATIVE"),"AT climate hides EPW");
R(!UiNormalization.ClimateInputVisible(1,"HOURLY_EPW"),"hourly climate hides Place");
R(UiNormalization.ClimateInputVisible(4,"HOURLY_EPW"),"hourly climate shows EPW");

R(!UiNormalization.GroundInputVisible(2,"SLAB_ON_GROUND","UNKNOWN","NONE"),"slab hides basement wall");
R(UiNormalization.GroundInputVisible(2,"HEATED_BASEMENT","UNKNOWN","NONE"),"basement shows wall");
R(!UiNormalization.GroundInputVisible(4,"SLAB_ON_GROUND","UNKNOWN","NONE"),"catalog soil hides lambda");
R(UiNormalization.GroundInputVisible(4,"SLAB_ON_GROUND","CUSTOM","NONE"),"custom soil shows lambda");
R(UiNormalization.GroundInputVisible(5,"SLAB_ON_GROUND","CUSTOM","NONE"),"custom soil shows rho c");
R(!UiNormalization.GroundInputVisible(9,"SLAB_ON_GROUND","UNKNOWN","NONE"),"no edge hides D");
R(UiNormalization.GroundInputVisible(9,"SLAB_ON_GROUND","UNKNOWN","HORIZONTAL"),"horizontal edge shows D");
R(UiNormalization.GroundInputVisible(11,"SLAB_ON_GROUND","UNKNOWN","VERTICAL"),"vertical edge shows R");

R(!UiNormalization.ActiveFacadeInputVisible(3,"AVF_BUF","AVF_MECH"),"buffer hides M2-8");
R(!UiNormalization.ActiveFacadeInputVisible(8,"AVF_BUF","AVF_MECH"),"buffer hides mech flow");
R(UiNormalization.ActiveFacadeInputVisible(3,"AVF_II","AVF_NAT"),"II NAT shows M2-8");
R(UiNormalization.ActiveFacadeInputVisible(5,"AVF_II","AVF_NAT"),"II NAT shows openings");
R(!UiNormalization.ActiveFacadeInputVisible(8,"AVF_II","AVF_NAT"),"II NAT hides mech flow");
R(UiNormalization.ActiveFacadeInputVisible(8,"AVF_EE","AVF_MECH"),"EE MECH shows mech flow");
R(!UiNormalization.ActiveFacadeInputVisible(5,"AVF_EE","AVF_MECH"),"EE MECH hides openings");
R(!UiNormalization.ActiveFacadeInputVisible(3,"AVF_IE","AVF_NAT"),"unsupported IE hides physical details");
R(!UiNormalization.ActiveFacadeInputVisible(3,"AVF_II","AVF_HYB"),"unsupported HYB hides physical details");

R(!UiNormalization.AdaptiveStrategyInputVisible(3,"RESIDENTIAL"),"residential hides heating selector");
R(!UiNormalization.AdaptiveStrategyInputVisible(4,"RESIDENTIAL"),"residential hides cooling selector");
R(UiNormalization.AdaptiveStrategyInputVisible(3,"OFFICE"),"office shows heating selector");
R(UiNormalization.AdaptiveStrategyInputVisible(4,"OFFICE"),"office shows cooling selector");
R(!UiNormalization.DynamicPeriodInputVisible(2,"ONE_DAY"),"preset period hides custom period");
R(UiNormalization.DynamicPeriodInputVisible(2,"CUSTOM"),"custom period shows input");

var opaque=new OpaqueConstructionComponent(); R(opaque.Params.Input[5].Name=="Surface Colour","opaque colour contract preserved");
var wc=new WindowConstructionComponent();R(wc.Params.Input[0].Name=="Glazing Type","window construction contract preserved");
R(new AdaptiveControlStrategyComponent().ComponentGuid==new Guid("4d6c0b41-41c1-5983-ae4d-2f673d1ac93f"),"adaptive settings GUID preserved");
R(new GroundAuditComponent().ComponentGuid==new Guid("7DED44DB-5A55-54FB-9264-B94653045493"),"ground audit GUID preserved");
Console.WriteLine($"STAGE F F1 UI NORMALIZATION TESTS PASS: {p} checks");
