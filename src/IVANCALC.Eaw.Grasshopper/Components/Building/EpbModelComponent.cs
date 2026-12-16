using GH_IO.Serialization;
using IVANCALC.Eaw.Core.Model;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Core.Climate;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation;
#if !GRASSHOPPER_STUBS
using Rhino.Geometry;
#endif

using IVANCALC.Eaw.Grasshopper.Runtime.Diagnostics;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>
/// Phase 7.22 canonical production model assembly. The authoring container accepts either
/// AT_NORMATIVE (Reference+Site monthly context) or HOURLY_EPW. Route-specific numerical
/// materialization happens without synthesizing one climate representation from the other.
/// </summary>
public sealed class EpbModelComponent : GH_Component
{
    public EpbModelComponent() : base(
        "EPB Model", "EPB Model",
        "Assembles Climate, Building Model, Constructions and a calculation-ready Stage-G Assignment Plan into one canonical EPB Model. AT_NORMATIVE retains the Reference+Site pair for the Austrian route; HOURLY_EPW resolves the ISO 52016 hourly payload. No monthly-to-hourly synthesis is performed.",
        "EAW", "06 Calculate") { }

    // Null preserves legacy canvases and their existing equipment-specific authority.
    private AssessmentType? _declaredAssessment;
    private EnvelopeDeclarations? _atEnvelope;
    private BuildingModelSnapshot? _lastEnvelopeModel;
    internal void SetAtEnvelope(EnvelopeDeclarations? value, BuildingModelSnapshot model)
    {
        value?.Validate(model);
        _atEnvelope=value is {IsEmpty:false} ? System.Text.Json.JsonSerializer.Deserialize<EnvelopeDeclarations>(System.Text.Json.JsonSerializer.Serialize(value)) : null;
#if !GRASSHOPPER_STUBS
        ExpireSolution(true);
#endif
    }
    internal void WriteAtEnvelope(GH_IWriter writer)
    {
        if (_atEnvelope is not null) writer.SetString("ATEnvelopeDeclarations",System.Text.Json.JsonSerializer.Serialize(_atEnvelope));
    }
    internal void ReadAtEnvelope(GH_IReader reader)
    {
        _atEnvelope=reader.ItemExists("ATEnvelopeDeclarations") ? System.Text.Json.JsonSerializer.Deserialize<EnvelopeDeclarations>(reader.GetString("ATEnvelopeDeclarations")) : null;
    }
    internal void SetNationalAssessment(AssessmentType? assessment)
    {
        if(assessment is not (null or AssessmentType.NewBuilding or AssessmentType.MajorRenovation))
            throw new ArgumentOutOfRangeException(nameof(assessment));
        _declaredAssessment=assessment;
#if !GRASSHOPPER_STUBS
        Message=assessment?.ToString()??string.Empty;
        ExpireSolution(true);
#endif
    }
    internal void WriteNationalAssessment(GH_IWriter writer)
    {
        if(_declaredAssessment is {} assessment)writer.SetString("NationalAssessment",assessment.ToString());
    }
    internal void ReadNationalAssessment(GH_IReader reader)
    {
        _declaredAssessment=null;
        if(reader.ItemExists("NationalAssessment"))
        {
            var value=reader.GetString("NationalAssessment");
            if(!Enum.TryParse<AssessmentType>(value,out var assessment) || assessment is not (AssessmentType.NewBuilding or AssessmentType.MajorRenovation))
                throw new InvalidOperationException("Invalid persisted national assessment.");
            _declaredAssessment=assessment;
        }
#if !GRASSHOPPER_STUBS
        Message=_declaredAssessment?.ToString()??string.Empty;
#endif
    }
#if !GRASSHOPPER_STUBS
    public override bool Write(GH_IWriter writer){WriteNationalAssessment(writer);WriteAtEnvelope(writer);return base.Write(writer);}
    public override bool Read(GH_IReader reader){ReadNationalAssessment(reader);ReadAtEnvelope(reader);return base.Read(reader);}
    protected override void AppendAdditionalComponentMenuItems(System.Windows.Forms.ToolStripDropDown menu)
    {
        base.AppendAdditionalComponentMenuItems(menu);
        var choices=new System.Windows.Forms.ToolStripMenuItem("AT national assessment");
        void Add(string label,AssessmentType? value)
        {
            var item=new System.Windows.Forms.ToolStripMenuItem(label){Checked=_declaredAssessment==value};
            item.Click+=(_,_)=>{RecordUndoEvent("AT national assessment");SetNationalAssessment(value);};
            choices.DropDownItems.Add(item);
        }
        Add("Legacy / default",null);Add("New building",AssessmentType.NewBuilding);Add("Major renovation",AssessmentType.MajorRenovation);
        menu.Items.Add(choices);
        var envelope=new System.Windows.Forms.ToolStripMenuItem("AT monthly envelope declarations..."){Enabled=_lastEnvelopeModel is not null};
        envelope.Click+=(_,_)=>EditAtEnvelope();menu.Items.Add(envelope);
        var reset=new System.Windows.Forms.ToolStripMenuItem("Reset AT envelope declarations"){Enabled=_atEnvelope is not null};
        reset.Click+=(_,_)=>{RecordUndoEvent("Reset AT envelope declarations");_atEnvelope=null;ExpireSolution(true);};menu.Items.Add(reset);
    }
#endif

#if !GRASSHOPPER_STUBS
    private void EditAtEnvelope()
    {
        var model=_lastEnvelopeModel;if(model is null)return;
        using var form=new System.Windows.Forms.Form{Text="AT monthly envelope — explicit sources",Width=1020,Height=580,StartPosition=System.Windows.Forms.FormStartPosition.CenterParent};
        var grid=new System.Windows.Forms.DataGridView{Dock=System.Windows.Forms.DockStyle.Fill,AllowUserToAddRows=false,AllowUserToDeleteRows=false,AutoSizeColumnsMode=System.Windows.Forms.DataGridViewAutoSizeColumnsMode.Fill};
        foreach(var name in new[]{"Entity","Kind / mass class","Heating factor","Cooling factor","Declaration source"})grid.Columns.Add(name,name);
        grid.Columns[0].ReadOnly=true;
        foreach(var b in model.Boundaries.Where(b=>b.Condition==BoundaryConditionKind.InteriorUnmodelledSpace && b.NetOpaqueAreaM2>0 && string.IsNullOrEmpty(b.PairId) && b.OpeningAreaM2<=1e-9))
        {var v=_atEnvelope?.Boundaries.GetValueOrDefault(b.BoundaryId);var i=grid.Rows.Add(b.BoundaryId,v is null?"Adiabatic":"Unconditioned",v?.HeatingFactor,v?.CoolingFactor,v?.Source);grid.Rows[i].Tag=b;}
        foreach(var z in model.Zones){var v=_atEnvelope?.MassClasses.GetValueOrDefault(z.ZoneId);var i=grid.Rows.Add(z.ZoneId,v?.MassClass.ToString()??"ExplicitHeatCapacity",null,null,v?.Source);grid.Rows[i].Tag=z;grid.Rows[i].Cells[2].ReadOnly=true;grid.Rows[i].Cells[3].ReadOnly=true;}
        var ok=new System.Windows.Forms.Button{Text="Validate & apply",Dock=System.Windows.Forms.DockStyle.Bottom,Height=32,DialogResult=System.Windows.Forms.DialogResult.OK};
        var hint=new System.Windows.Forms.Label{Text="Boundary: Adiabatic or Unconditioned (enter fH/fC and source). Zone: ExplicitHeatCapacity, Light, Medium or Heavy (source required for class).",Dock=System.Windows.Forms.DockStyle.Top,Height=36};
        form.Controls.Add(grid);form.Controls.Add(ok);form.Controls.Add(hint);form.AcceptButton=ok;
        if(form.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
        try{
            var d=new EnvelopeDeclarations(model.ModelId,new(),new());
            foreach(System.Windows.Forms.DataGridViewRow row in grid.Rows){string T(int j)=>Convert.ToString(row.Cells[j].Value,System.Globalization.CultureInfo.CurrentCulture)?.Trim()??"";if(row.Tag is BoundaryRecord b){if(T(1).Equals("Adiabatic",StringComparison.OrdinalIgnoreCase))continue;if(!T(1).Equals("Unconditioned",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Choose Adiabatic or Unconditioned.");d.Boundaries.Add(b.BoundaryId,new(b.GeometryRevision,double.Parse(T(2),System.Globalization.CultureInfo.CurrentCulture),double.Parse(T(3),System.Globalization.CultureInfo.CurrentCulture),T(4)));}else if(row.Tag is ZoneRecord z){if(!Enum.TryParse<ConstructionMassClass>(T(1),true,out var mass))throw new InvalidOperationException("Invalid mass class.");if(mass!=ConstructionMassClass.ExplicitHeatCapacity)d.MassClasses.Add(z.ZoneId,new(z.GeometryRevision,mass,T(4)));}}
            d.Validate(model);RecordUndoEvent("AT monthly envelope declarations");SetAtEnvelope(d,model);
        }catch(Exception ex){System.Windows.Forms.MessageBox.Show(ex.Message,"AT envelope declarations");}
    }
#endif

    public override Guid ComponentGuid => new("6c09f53c-4d9d-55ae-af59-06a0fa21b883");
    public override GH_Exposure Exposure => GH_Exposure.primary;

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("Climate", "Climate", "Unified Climate: AT_NORMATIVE (mandatory Reference+Site monthly pair) or HOURLY_EPW (native hourly dataset).", GH_ParamAccess.item);
        p.AddGenericParameter("Building Model", "Building Model", "Geometry-authoritative BuildingCreator BuildingModelSnapshot.", GH_ParamAccess.item);
        p.AddGenericParameter("Constructions", "Constructions", "Construction Assignment linked to the same Building Model.", GH_ParamAccess.item);
        p.AddGenericParameter("Assignment Plan", "Assignment Plan", "Calculation-ready EawZoneAssignmentPlan from Zone Manager (or the advanced/headless Zone Assignments component). It owns resolved per-zone Indoor Conditions and technical Systems.", GH_ParamAccess.item);
        var districtInput=p.AddGenericParameter("District Meter Receipts", "District Receipts", "Optional site/reference monthly supply receipts (typed Stage 6E.4 District Energy Monthly Receipt). Dynamic data, matched against immutable Zone Manager networks by physical object identity. Never generated from presets.",GH_ParamAccess.list);p[districtInput].Optional=true;
        var research=p.AddBooleanParameter("Physical Research","Physical Research","Explicitly bind the current Zone Manager draft for R7H6PHYSICAL only. Hourly EPW required; legacy Calculate is prohibited.",GH_ParamAccess.item);p[research].Optional=true;
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("EPB Model", "EPB Model", "Canonical authoring model carrying route-specific AT2025 or hourly ISO 52016 payloads without collapsing climate representations.", GH_ParamAccess.item);
        p.AddTextParameter("Status", "Status", "Accepted means the model container was registered; it does not mean the contained model is numerically resolved or certified.", GH_ParamAccess.item);
        p.AddGenericParameter("Diagnostics", "Diagnostics", "Structured model-resolution diagnostics.", GH_ParamAccess.item);
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        var physicalResearch=EawDataAccess.Boolean(da,5,false);
        object? climateRaw;
        BuildingModelSnapshot buildingModel;
        EawConstructionAssignment construction;
        IReadOnlyDictionary<string, EawUseContextDefinition> useByZoneId;
        EawBuildingSystems? resolvedTechnicalSystems = null;
        EawCanonicalH505xNumericalAdapterResult? canonicalH505xNumericalAdapter = null;
        EawStaticPhysicalSystemSnapshot? staticPhysicalSystemSnapshot = null;
        IReadOnlyList<EawDiagnosticEntry> stageDSystemDiagnostics = Array.Empty<EawDiagnosticEntry>();
        EawHourlySystemOwnershipSet systems;
        EquipmentAdmission.Snapshot? equipmentAdmission=null;
        EawZoneAssignmentPlan? hourlyAssignmentPlan=null;

#if GRASSHOPPER_STUBS
        // Retained regression suites compiled against the Grasshopper stubs still exercise the
        // pre-Hotfix24 five-value data-access order. Hotfix25 also tests the in-memory migration
        // bridge for canvases that have already replaced the fourth wire with Assignment Plan but
        // still retain the historical visible order Building Model -> Constructions -> Climate.
        var stubFirst = Unwrap(EawDataAccess.Object(da, 0));
        var stubSecond = Unwrap(EawDataAccess.Object(da, 1));
        var stubThird = Unwrap(EawDataAccess.Object(da, 2));
        var stubFourth = Unwrap(EawDataAccess.Object(da, 3));
        if (stubFirst is BuildingModelSnapshot migratedModel
            && stubSecond is EawConstructionAssignment migratedConstruction
            && (stubThird is EawClimateContextDefinition || stubThird is EpbClimateDataset)
            && stubFourth is EawZoneAssignmentPlan migratedPlan)
        {
            buildingModel = migratedModel;
            construction = migratedConstruction;
            climateRaw = stubThird;
            var plan = RequireCalculationReadyPlan(migratedPlan, buildingModel,physicalResearch);
            equipmentAdmission=plan.EquipmentAdmissionSnapshot;
            hourlyAssignmentPlan=plan;
            canonicalH505xNumericalAdapter = plan.CanonicalH505xNumericalAdapter;
            staticPhysicalSystemSnapshot = plan.StaticPhysicalSystemSnapshot;
            ValidateConstructionOwnership(buildingModel, construction, "Constructions");
            ValidatePlanOwnership(buildingModel, plan);
            construction = RebindConstructionToCurrentModel(construction, buildingModel);
            useByZoneId = ValidateExplicitMap(buildingModel, plan.IndoorConditionsByZoneId);
            resolvedTechnicalSystems = plan.Systems!;
            systems = EawHourlySystemOwnershipAdapter.Resolve(resolvedTechnicalSystems, buildingModel, useByZoneId);
            stageDSystemDiagnostics = new[]
            {
                EawDiagnosticsFactory.Warning(
                    DiagnosticCodes.ModelMigrationRequired,
                    "EPB Model detected the pre-Hotfix24 visible wire order (Building Model -> Constructions -> Climate -> Assignment Plan) and migrated it in-memory. Reconnect this component to the canonical order Climate -> Building Model -> Constructions -> Assignment Plan when convenient.")
            };
        }
        else if (stubFirst is BuildingModelSnapshot legacyBuildingModel)
        {
            buildingModel = legacyBuildingModel;
            construction = stubSecond as EawConstructionAssignment
                ?? throw new ArgumentException("Construction Context is required.");
            climateRaw = stubThird;
            var indoorRaw = EawDataAccess.ObjectList(da, 3).Select(Unwrap).Where(x => x is not null).ToArray();
            var systemsRaw = Unwrap(EawDataAccess.Object(da, 4));

            ValidateConstructionOwnership(buildingModel, construction, "Construction Context");
            construction = RebindConstructionToCurrentModel(construction, buildingModel);
            useByZoneId = ResolveIndoorConditions(buildingModel, indoorRaw);
            switch (systemsRaw)
            {
                case EawHourlySystemOwnershipSet direct:
                    systems = direct;
                    break;
                case EawBuildingSystems authored:
                {
                    var stageDResolution = SystemPresetMaterializer.Resolve(authored, buildingModel, useByZoneId);
                    resolvedTechnicalSystems = stageDResolution.Systems;
                    stageDSystemDiagnostics = stageDResolution.Diagnostics;
                    systems = EawHourlySystemOwnershipAdapter.Resolve(stageDResolution.Systems, buildingModel, useByZoneId);
                    break;
                }
                default:
                    throw new ArgumentException("Systems is required and must be EawBuildingSystems (canonical) or EawHourlySystemOwnershipSet (hourly M2 compatibility).");
            }
        }
        else
        {
            climateRaw = stubFirst;
            buildingModel = Unwrap(EawDataAccess.Object(da, 1)) as BuildingModelSnapshot
                ?? throw new ArgumentException("Building Model must be BuildingModelSnapshot.");
            construction = Unwrap(EawDataAccess.Object(da, 2)) as EawConstructionAssignment
                ?? throw new ArgumentException("Constructions are required.");
            var plan = RequireCalculationReadyPlan(da, buildingModel,physicalResearch);
            equipmentAdmission=plan.EquipmentAdmissionSnapshot;
            hourlyAssignmentPlan=plan;
            canonicalH505xNumericalAdapter = plan.CanonicalH505xNumericalAdapter;
            staticPhysicalSystemSnapshot = plan.StaticPhysicalSystemSnapshot;
            ValidateConstructionOwnership(buildingModel, construction, "Constructions");
            ValidatePlanOwnership(buildingModel, plan);
            construction = RebindConstructionToCurrentModel(construction, buildingModel);
            useByZoneId = ValidateExplicitMap(buildingModel, plan.IndoorConditionsByZoneId);
            resolvedTechnicalSystems = plan.Systems!;
            systems = EawHourlySystemOwnershipAdapter.Resolve(resolvedTechnicalSystems, buildingModel, useByZoneId);
        }
#else
        var native0 = Unwrap(EawDataAccess.Object(da, 0));
        var native1 = Unwrap(EawDataAccess.Object(da, 1));
        var native2 = Unwrap(EawDataAccess.Object(da, 2));
        var native3 = Unwrap(EawDataAccess.Object(da, 3));
        EawZoneAssignmentPlan plan;
        if (native1 is BuildingModelSnapshot canonicalModel)
        {
            climateRaw = native0;
            buildingModel = canonicalModel;
            construction = native2 as EawConstructionAssignment
                ?? throw new ArgumentException($"Constructions are required. Received '{native2?.GetType().Name ?? "null"}' on the Constructions input.");
            plan = RequireCalculationReadyPlan(native3, buildingModel,physicalResearch);
            equipmentAdmission=plan.EquipmentAdmissionSnapshot;
            hourlyAssignmentPlan=plan;
            canonicalH505xNumericalAdapter = plan.CanonicalH505xNumericalAdapter;
            staticPhysicalSystemSnapshot = plan.StaticPhysicalSystemSnapshot;
        }
        else if (native0 is BuildingModelSnapshot legacyModel
                 && native1 is EawConstructionAssignment legacyConstruction
                 && (native2 is EawClimateContextDefinition || native2 is EpbClimateDataset)
                 && native3 is EawZoneAssignmentPlan legacyPlan)
        {
            // Hotfix25 migration bridge for canvases that retained the historical visible ordering
            // Building Model -> Constructions -> Climate while the fourth wire was already replaced
            // by the Hotfix24 Assignment Plan. The public registered contract remains canonical.
            buildingModel = legacyModel;
            construction = legacyConstruction;
            climateRaw = native2;
            plan = RequireCalculationReadyPlan(legacyPlan, buildingModel,physicalResearch);
            equipmentAdmission=plan.EquipmentAdmissionSnapshot;
            hourlyAssignmentPlan=plan;
            canonicalH505xNumericalAdapter = plan.CanonicalH505xNumericalAdapter;
            staticPhysicalSystemSnapshot = plan.StaticPhysicalSystemSnapshot;
            stageDSystemDiagnostics = new[]
            {
                EawDiagnosticsFactory.Warning(
                    DiagnosticCodes.ModelMigrationRequired,
                    "EPB Model detected the pre-Hotfix24 visible wire order (Building Model -> Constructions -> Climate -> Assignment Plan) and migrated it in-memory. Reconnect this component to the canonical order Climate -> Building Model -> Constructions -> Assignment Plan when convenient.")
            };
        }
        else
        {
            throw new ArgumentException(
                $"EPB Model input contract mismatch. Expected Climate -> Building Model -> Constructions -> Assignment Plan, but received [{native0?.GetType().Name ?? "null"}, {native1?.GetType().Name ?? "null"}, {native2?.GetType().Name ?? "null"}, {native3?.GetType().Name ?? "null"}]. " +
                "This can occur when a Grasshopper canvas saved before Hotfix24 retains the old input wiring. Reconnect or recreate the EPB Model component.");
        }
        ValidateConstructionOwnership(buildingModel, construction, "Constructions");

        // Compatibility recovery for older/stale BuildingCreator snapshots that carry ground
        // boundaries but no serialized GroundContactRegions/ground-floor analytical junctions.
        buildingModel = RecoverGroundContactRegionsFromNativeGeometry(buildingModel);
        ValidatePlanOwnership(buildingModel, plan);
        construction = RebindConstructionToCurrentModel(construction, buildingModel);
        useByZoneId = ValidateExplicitMap(buildingModel, plan.IndoorConditionsByZoneId);
        resolvedTechnicalSystems = plan.Systems!;
        systems = EawHourlySystemOwnershipAdapter.Resolve(resolvedTechnicalSystems, buildingModel, useByZoneId);
#endif

        if(!physicalResearch&&equipmentAdmission is {HasDraft:true,AcceptedOnlyAcknowledged:true})
            stageDSystemDiagnostics=stageDSystemDiagnostics.Append(EawDiagnosticsFactory.Warning(DiagnosticCodes.EquipmentAcceptedSnapshotOnly,
                "Accepted source system only: research equipment, custom curves and unexecuted HVAC settings were explicitly excluded. Draft fingerprint: "+equipmentAdmission.Fingerprint)).ToArray();
        // Dynamic meter evidence remains independent of frozen static Zone Manager selections.
        // This check also catches accidental contract cloning when connecting GH panels.
        var rawDistrictReceipts=EawDataAccess.ObjectList(da,4).Select(Unwrap).ToArray();
#if GRASSHOPPER_STUBS
        // Old stub scenarios used input #4 for technical Systems, not for district receipts.
        // GRASSHOPPER_STUBS-only compatibility: the historical headless
        // signature was (BuildingModel, Constructions, Climate, IndoorUses,
        // Systems). Production input #4 remains strictly typed district receipts.
        // Guard on the actual legacy first input to avoid accepting a wrongly
        // wired district receipt in a canonical/newer test canvas.
        if(stubFirst is BuildingModelSnapshot && rawDistrictReceipts.Length==1 &&
           (rawDistrictReceipts[0] is EawBuildingSystems ||
            rawDistrictReceipts[0] is EawHourlySystemOwnershipSet))
            rawDistrictReceipts=Array.Empty<object>();
#endif
        if(rawDistrictReceipts.Any(x=>x is not IVANCALC.Eaw.Orchestration.H5050NativeDistrictEnergyCandidate))
            throw new InvalidOperationException("EN45-6E4-RECEIPT_TYPE: only typed District Energy Monthly Receipt candidates are supported");
        var districtReceipts=rawDistrictReceipts.Cast<IVANCALC.Eaw.Orchestration.H5050NativeDistrictEnergyCandidate>().ToArray();
        if(resolvedTechnicalSystems is {} physicalSystems)
                foreach(var heating in physicalSystems.Heating)
                    if(!heating.IsPlaceholder&&heating.Data is {} equipment)
                        CanonicalEquipment.ValidateHeating(equipment);
            var frozenNetworks=resolvedTechnicalSystems?.FrozenDistrictEnergyNetworks ??
            Array.Empty<IVANCALC.Epb.Core.TechnicalSystems.En15316Part45FrozenDistrictEnergyContract>();
        foreach(var receipt in districtReceipts)
        {
            if(frozenNetworks.Count(n=>ReferenceEquals(n,receipt.Frozen))!=1)
                throw new InvalidOperationException("EN45-6E4-RECEIPT_STATIC: receipt must reference the SAME Zone Manager frozen supplier object");
        }
        if(districtReceipts.Length>0)
            IVANCALC.Eaw.Orchestration.H5050NativeDistrictEnergyCoupling.ValidateClimatePair(districtReceipts);
        if(districtReceipts.Length>0 && climateRaw is not EawClimateContextDefinition {Mode:EawClimateModeKind.AtNormative})
            throw new InvalidOperationException("EN45-6E4-CLIMATE_ROUTE: district monthly H5050 receipts require AT_NORMATIVE and independent Site/Reference climates");
        var climateContext = climateRaw as EawClimateContextDefinition;
        var localFanBoundary=LocalFanOwnership.ValidatePlan(hourlyAssignmentPlan);
        if(resolvedTechnicalSystems?.Rlt.Any(x=>!x.IsPlaceholder&&x.Data is not null&&LocalFanOwnership.IsLocal(x.Data))==true && !localFanBoundary)throw new InvalidOperationException("REF14F8: local monthly fan mode requires a validated Zone Manager plant owner.");
        var hourlyClimate = climateRaw switch
        {
            EpbClimateDataset direct => direct,
            EawClimateContextDefinition { Mode: EawClimateModeKind.HourlyEpw, HourlyDataset: not null } context => context.HourlyDataset,
            EawClimateContextDefinition { Mode: EawClimateModeKind.AtNormative } => null,
            _ => throw new ArgumentException("Climate must be unified Climate (AT_NORMATIVE or HOURLY_EPW) or a native EpbClimateDataset for hourly compatibility.")
        };
        _lastEnvelopeModel=buildingModel;
        if(_atEnvelope is {IsEmpty:false} && (physicalResearch || climateContext?.Mode!=EawClimateModeKind.AtNormative || useByZoneId.Values.Any(u=>u.Profile is null)))
            throw new InvalidOperationException("AT envelope declarations require native AT_NORMATIVE with AT use profiles. Reset them before switching routes.");
        if(_declaredAssessment is not null && (physicalResearch || climateContext?.Mode!=EawClimateModeKind.AtNormative || useByZoneId.Values.Any(u=>u.Profile is null)))
            throw new InvalidOperationException("Explicit AT assessment requires native AT_NORMATIVE with AT use profiles. Reset the national assessment before switching routes.");
        if(_declaredAssessment is not null && (hourlyAssignmentPlan?.HebStudy is not null || hourlyAssignmentPlan?.InstalledCatalogInputs is not null || hourlyAssignmentPlan?.InstalledPhysicalSelection is not null || hourlyAssignmentPlan?.InstalledT59ApSelection is not null || hourlyAssignmentPlan?.SharedMonthlyPlan is not null || hourlyAssignmentPlan?.IndependentMonthlyPlantGroups is not null))
            throw new InvalidOperationException("Explicit AT assessment cannot override a separately authored equipment or study assessment. Use its existing authority or reset the EPB Model selection.");
        if (climateContext is { Mode: EawClimateModeKind.AtNormative } && !climateContext.HasNormativeComparisonPair)
            throw new InvalidOperationException("AT_NORMATIVE Climate is incomplete: both Reference and Site monthly datasets are required.");

        if((hourlyAssignmentPlan?.HebStudy is not null || hourlyAssignmentPlan?.InstalledCatalogInputs is not null || hourlyAssignmentPlan?.InstalledPhysicalSelection is not null || hourlyAssignmentPlan?.SharedMonthlyPlan is not null || hourlyAssignmentPlan?.IndependentMonthlyPlantGroups is not null || hourlyAssignmentPlan?.InstalledT59ApSelection is not null) && (physicalResearch || climateContext?.Mode!=EawClimateModeKind.AtNormative || buildingModel.Zones.Any(z=>!useByZoneId.TryGetValue(z.ZoneId,out var u)||u.Profile is null)))
            throw new InvalidOperationException("Installed catalog equipment/HEB study requires a native AT normative monthly model; no silent drop on another route.");
        var localHourlyTerminals=hourlyAssignmentPlan is {} terminalPlan && (terminalPlan.AirTerminalAllocations is {Count:>0} || terminalPlan.ZoneHvacLimits.Values.Any(l=>l.HeatingCapSource.StartsWith("ZONE_MANAGER_ZONE_EMITTER_CEILING:",StringComparison.Ordinal)||l.CoolingCapSource.StartsWith("ZONE_MANAGER_ZONE_EMITTER_CEILING:",StringComparison.Ordinal)));
        if(resolvedTechnicalSystems is {} groupSystems&&AhuSourceRegistry.Present(groupSystems.PhysicalProfileSources))
        {
            _=AhuSourceRegistry.ValidateResolved(groupSystems,buildingModel.Zones.Select(z=>z.ZoneId).ToArray());
            if(physicalResearch)
                AhuSourceRegistry.RequireExecutionReady(groupSystems.PhysicalProfileSources);
            else if(climateContext?.Mode==EawClimateModeKind.AtNormative)
                AhuSourceRegistry.RequireNativeMonthlyComponentInputs(groupSystems,
                    canonicalH505xNumericalAdapter?.GroupedCanonicalGraph,buildingModel.Zones.Select(z=>z.ZoneId).ToArray());
        }
        if(resolvedTechnicalSystems?.PassiveAhuCoupling==true &&
            (physicalResearch || climateContext?.Mode==EawClimateModeKind.AtNormative || resolvedTechnicalSystems.NativeAirNetworks.Count==0))
            throw new InvalidOperationException("REF15B4-HF2-HOLD: passive AHU coupling requires frozen native hourly Stage J; no monthly or alternative research route.");
        if(resolvedTechnicalSystems?.PhysicalAhuDhwConnections is not null && (!(resolvedTechnicalSystems.PassiveAhuCoupling||AhuProfileSources.IsGroupAirOnly(resolvedTechnicalSystems)) || climateContext?.Mode==EawClimateModeKind.AtNormative))
            throw new InvalidOperationException("HF7HF1B-DHW-HOLD: derived district potable group requires ordinary hourly AHU ownership");
        var commonHeating=!physicalResearch && CanonicalHeating.Requested(hourlyAssignmentPlan);
        var commonMonthly=commonHeating && climateContext?.Mode==EawClimateModeKind.AtNormative && buildingModel.Zones.All(z=>useByZoneId.TryGetValue(z.ZoneId,out var u)&&u.Profile is not null) && CanonicalHeating.AdmitMonthly(hourlyAssignmentPlan);
        var dhwService=commonHeating?DhwOwnership.Resolve(hourlyAssignmentPlan!):null;
        if(resolvedTechnicalSystems?.Cooling.Any(x=>x.Data?.HydronicCooling is not null||x.Data?.HydronicCompressorEer is not null||x.Data?.SharedHydronicCooling is not null)==true && (!commonHeating || climateContext?.Mode==EawClimateModeKind.AtNormative))
            throw new InvalidOperationException("REF15B4-HF1A-HOLD: explicit hydronic source requires canonical hourly heating ownership; normative H5058 binding remains unqualified.");
        if(resolvedTechnicalSystems?.Cooling.Any(x=>x.Data?.DxCompressorEer is not null||x.Data?.DxIndoorFanWatts is not null)==true && (!commonHeating || climateContext?.Mode==EawClimateModeKind.AtNormative))
            throw new InvalidOperationException("REF15B4-HF1-HOLD: explicit compressor-only DX requires canonical hourly heating ownership; normative H5058 binding remains unqualified.");
        if(climateContext?.Mode==EawClimateModeKind.AtNormative && resolvedTechnicalSystems?.Dhw.Any(d=>d.Data?.ResolvedHourlyDirectDhw?.IndependentGenerator is not null)==true)
            throw new InvalidOperationException("REF15B3-HF5-HOLD: independent physical DHW has no qualified H5056 monthly adapter");
        if(climateContext?.Mode!=EawClimateModeKind.AtNormative && (resolvedTechnicalSystems?.Dhw.Any(d=>d.Data?.ResolvedHourlyDirectDhw is not null)==true || resolvedTechnicalSystems?.PhysicalAhuDhwConnections is not null) && !commonHeating)
            throw new InvalidOperationException("REF15B3-HF1-HOLD: explicit direct potable source requires canonical same-hour heating ownership");
        if(commonMonthly)
        {
            CanonicalHeating.ValidateMonthly(hourlyAssignmentPlan!,dhwService);
            stageDSystemDiagnostics=stageDSystemDiagnostics.Concat(DhwMonthlyBinding.Validate(hourlyAssignmentPlan!)).ToArray();
        }
        else if(commonHeating)CanonicalHeating.ValidateHourly(hourlyAssignmentPlan!,dhwService);
        if(localHourlyTerminals && !commonMonthly && (physicalResearch || climateContext?.Mode==EawClimateModeKind.AtNormative || hourlyAssignmentPlan!.ZoneHvacLimits.Count==0 || !CanonicalHeating.EligibleForHeating(hourlyAssignmentPlan)))
            throw new InvalidOperationException("REF14C5 local terminal overrides require ordinary HOURLY_EPW ownership. Reset local terminal overrides before using a different route.");
        if (climateContext is { Mode: EawClimateModeKind.AtNormative })
        {
            if(physicalResearch)throw new InvalidOperationException("D4A-HOLD: Physical Research requires native hourly EPW climate.");
            if (resolvedTechnicalSystems is null)
                throw new InvalidOperationException("AT_NORMATIVE EPB Model requires the canonical Systems component (EawBuildingSystems). A direct hourly ownership set contains no H505x system definitions and is valid only for the HOURLY_EPW M2 route.");

            var allAtUsage=buildingModel.Zones.All(z=>useByZoneId.TryGetValue(z.ZoneId,out var use)&&use.Profile is not null);
            if(!allAtUsage)
            {
                // R7G R2: a genuine MONTHLY model for SIA source-owned profiles with the
                // independent AT_NORMATIVE reference+site climate. No AT B8110 usage owner
                // and no EPW hourly chronology are synthesized for this calculation.
                var nonAtOwnership=useByZoneId.ToDictionary(
                    kv=>kv.Key,
                    kv=>new EawZoneUseOwnershipData(kv.Key,kv.Value.ProfileId,kv.Value.Profile?.Group.ToString()??"NonAT",
                        "SIA_SOURCE","SIA_MONTHLY_RESEARCH"),StringComparer.Ordinal);
                var monthly=Sia2024AtNormativeMonthlyMaterializer.Create(construction,climateContext,useByZoneId,systems);
                var siaMonthlyEntries=stageDSystemDiagnostics.ToList();
                siaMonthlyEntries.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.MonthlyNationalProfileOwnership,
                    "SIA operating schedules and Austrian SITE monthly climate are resolved independently for ISO 52016 monthly research calculation. Reference climate is retained; no EPW weather or AT usage profile is fabricated."));
                siaMonthlyEntries.AddRange(monthly.Diagnostics.Select(d=>d.StartsWith("ERROR:",StringComparison.Ordinal)
                    ? EawDiagnosticsFactory.Error(DiagnosticCodes.MonthlyInputIssue,d)
                    : EawDiagnosticsFactory.Info(DiagnosticCodes.MonthlyInputIssue,d)));
                var siaMonthlyDiagnostics=EawDiagnosticsFactory.Build("EPB Model · SIA2024 + AT_NORMATIVE MONTHLY",siaMonthlyEntries);
                var siaMonthlyModel=new EawModel($"EPB Model {buildingModel.ModelId}; route=AT_NORMATIVE+SIA_MONTHLY; ready={monthly.MonthlyAtBridgeReady}",
                    EawFingerprint.Of(new{Route="AT_NORMATIVE_SIA_MONTHLY",buildingModel.ModelId,
                        Climate=EawFingerprint.Of(climateContext),Use=useByZoneId.OrderBy(x=>x.Key,StringComparer.Ordinal).ToArray(),
                        Systems=resolvedTechnicalSystems.ValueFingerprint,Construction=EawFingerprint.Of(construction)}),false)
                {
                    ClimateContext=climateContext,AuthoringRoute="AT_NORMATIVE_SIA_MONTHLY",Systems=resolvedTechnicalSystems,
                    SiaAtNormativeMonthly=monthly,CanonicalH505xNumericalAdapter=canonicalH505xNumericalAdapter,
                    StaticPhysicalSystemSnapshot=staticPhysicalSystemSnapshot,
                    UseOwnershipByZoneId=nonAtOwnership,AuthoringDiagnostics=siaMonthlyDiagnostics.Entries
                };
                da.SetData(0,new EawModelGoo(siaMonthlyModel));
                da.SetData(1,monthly.MonthlyAtBridgeReady?
                    "Accepted · SIA2024 + AT_NORMATIVE · MONTHLY ready":
                    "Accepted · SIA2024 + AT_NORMATIVE · MONTHLY inputs unresolved");
                da.SetData(2,new EawDiagnosticsGoo(siaMonthlyDiagnostics));
                if(!monthly.MonthlyAtBridgeReady)
                    AddRuntimeMessage(GH_RuntimeMessageLevel.Warning,
                        "SIA2024 + AT_NORMATIVE MONTHLY is pending explicit boundary/ground/capacity ownership; inspect Diagnostics. Hourly methods still require EPW.");
                return;
            }

            // The installed physical contract already declares the building assessment benchmark.
            // Reuse it instead of defaulting a renovation to NewBuilding. Explicit competing
            // assessment declarations are still rejected by the existing guard above.
            var installedBenchmark = hourlyAssignmentPlan?.InstalledPhysicalSelection?.ClimateAndAssessment.DesignBenchmark
                ?? hourlyAssignmentPlan?.InstalledCatalogInputs?.DesignBenchmark;
            var assessment = _declaredAssessment ?? (installedBenchmark switch
            {
                IVANCALC.Eaw.Orchestration.H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation => AssessmentType.MajorRenovation,
                IVANCALC.Eaw.Orchestration.H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding => AssessmentType.NewBuilding,
                null => AssessmentType.NewBuilding,
                _ => throw new InvalidOperationException("Unknown installed equipment assessment benchmark.")
            });
            var at = At2025AuthoringRuntime.Materialize(
                buildingModel, construction, climateContext, useByZoneId, systems, resolvedTechnicalSystems, assessment, _atEnvelope);
            var entries = at.Diagnostics.Concat(stageDSystemDiagnostics).ToList();
            if(commonMonthly)entries.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.MonthlyIdealDemandUnclipped,"Terminal rating retained in Zone Manager; AT monthly ideal demand is not capacity-clipped."));
            if(localFanBoundary)entries.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.LocalMonthlyVentilationBoundary,"Explicit local monthly service boundary: B8110 airflow and heat recovery retained; no independent H5057 fan energy posting. Existing plant accounting/source-closure restrictions apply."));
            entries.Add(EawDiagnosticsFactory.Info(
                DiagnosticCodes.ModelAustrianAccepted,
                $"Canonical EPB Model accepted AT_NORMATIVE authoring context. Reference+Site are retained; route readiness={(at.IsReady ? "Ready" : "FailClosed/Pending")}. No monthly-to-hourly synthesis was performed.",
                buildingModel.ModelId));
            var diagnostics = EawDiagnosticsFactory.Build("EPB Model · AT_NORMATIVE", entries);
            if (at.Model is null)
                throw new InvalidOperationException("AT_NORMATIVE EPB Model materialization failed: " + string.Join("; ", entries.Where(x => string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase)).Select(x => x.Message)));
            var model = CanonicalH505xCalculateRuntime.ApplyToModel(
                at.Model with { AuthoringDiagnostics = diagnostics.Entries,
                    StaticPhysicalSystemSnapshot = staticPhysicalSystemSnapshot,
                    NativeDistrictEnergyCandidates=Array.AsReadOnly(districtReceipts),
                    ValueFingerprint=districtReceipts.Length==0?at.Model.ValueFingerprint:
                        EawFingerprint.Of(new{Original=at.Model.ValueFingerprint,
                            DistrictReceipts=districtReceipts.Select(r=>new{r.Scenario,r.ZoneId,
                                Frozen=r.Frozen.Authoring,Months=r.MonthPeriodKeys,
                                r.MonthlyDeliveries,r.MonthlyIndicators,r.NationalCarrier,
                                r.NationalCarrierSelectionReference}).ToArray()}) },
                canonicalH505xNumericalAdapter);
            model=HebAuthoringRuntime.Bind(model,hourlyAssignmentPlan);
            model=CatalogAuthoringRuntime.Bind(model,hourlyAssignmentPlan);
            model=CanonicalEquipment.BindMonthly(model,hourlyAssignmentPlan);
            model=CanonicalH505xCalculateRuntime.ReleaseImportedHeating(model,buildingModel);
            if(dhwService is not null)model=model with {PhysicalDhwService=dhwService,
                ValueFingerprint=EawFingerprint.Of(new{model.ValueFingerprint,DhwService=dhwService})};
            diagnostics=EawDiagnosticsFactory.Build("EPB Model · AT_NORMATIVE",model.AuthoringDiagnostics);
            da.SetData(0, new EawModelGoo(model));
            da.SetData(1, at.IsReady ? "Accepted · AT_NORMATIVE · Ready" : "Accepted · AT_NORMATIVE · FailClosed/Pending");
            da.SetData(2, new EawDiagnosticsGoo(diagnostics));
            if (!at.IsReady)
                AddRuntimeMessage(GH_RuntimeMessageLevel.Error, "AT_NORMATIVE EPB Model was accepted but is not calculation-ready. Inspect Diagnostics; Calculate remains fail-closed and will not invent missing inputs.");
            return;
        }

        if (hourlyClimate is null)
            throw new InvalidOperationException("HOURLY_EPW EPB Model requires a native hourly climate dataset.");
        if(hourlyAssignmentPlan is {ZoneHvacLimits.Count:>0} unifiedPolicy)
        {
            if(!physicalResearch&&unifiedPolicy.AirTerminalAllocations is {Count:>0} allocations)
            {
                if(!OrdinaryTerminals.Eligible(unifiedPolicy))throw new InvalidOperationException("REF14C4 airflow allocation requires the ordinary hourly typed owner; reset competing allocation.");
                var flows=OrdinaryTerminals.Resolve(resolvedTechnicalSystems!,buildingModel,allocations);
                systems=EawHourlySystemOwnershipAdapter.Resolve(resolvedTechnicalSystems!,buildingModel,useByZoneId,flows);
            }
            if(!physicalResearch&&CanonicalHeating.EligibleForHeating(unifiedPolicy))
                foreach(var c in OrdinaryTerminals.Capacity(resolvedTechnicalSystems!,unifiedPolicy))
                    if(c.Status=="UNDERSIZED")stageDSystemDiagnostics=stageDSystemDiagnostics.Append(EawDiagnosticsFactory.Warning(DiagnosticCodes.GeneratorEmitterCapacityConflict,$"{c.Service}: {string.Join(", ",c.Zones)}; emitter sum {c.EmitterWatts:R} W > generator {c.GeneratorWatts:R} W. Zone demand calculation is not generator dispatch.")).ToArray();
            systems=EawActualHvacCapacityBridge.Apply(systems,unifiedPolicy,buildingModel);
            stageDSystemDiagnostics=stageDSystemDiagnostics.Append(EawDiagnosticsFactory.Info(DiagnosticCodes.UnifiedExecutionPolicy,
                physicalResearch?"Research thermostat ceiling only; actual delivery is constrained by canonical plant and emitters in R7H6PHYSICAL.":"HOURLY_EPW one-capacity-per-service applied; Not installed=0 W; unspecified installed=1 MW numeric ceiling; source-authored rated power is exact. Draft plant/controls excluded.")).ToArray();
        }

        // Ground Audit and qV,zy are deliberately not public Stage-C inputs. Ground is derived
        // inside the materializer; inter-zone numerical airflow remains unsupplied/fail-closed.
        var resolved = EawResolvedEpbModelMaterializer.Create(construction, hourlyClimate, useByZoneId, ground: null, interzoneAirflows: null, systems);
        var hourlyEntries = resolved.Diagnostics.Select(ToDiagnostic).ToList();
        hourlyEntries.AddRange(stageDSystemDiagnostics);
        // EPW transport has already succeeded at this point. Report exact readiness predicates
        // separately; a generic "FailClosed/Pending" message previously hid silent invalid
        // BuildingCreator/system-owner flags and produced 0 errors despite a blocked model.
        foreach (var blocker in resolved.MonthlyReadinessBlockers)
            hourlyEntries.Add(EawDiagnosticsFactory.Error(
                DiagnosticCodes.ModelEpwReadiness, blocker, resolved.ModelId));
        var hourlyResolution = resolved.IsResolved
            ? "Resolved"
            : resolved.MonthlyAtBridgeReady
                ? "MONTHLY-ready / hourly operating profile pending"
                : "FailClosed/Pending";
        hourlyEntries.Add(EawDiagnosticsFactory.Info(
            DiagnosticCodes.ModelHourlyAccepted,
            $"Canonical EPB Model received native HOURLY_EPW climate ({hourlyClimate.Samples.Count} samples). Climate transport accepted; model readiness is evaluated independently: {hourlyResolution}.",
            resolved.ModelId) with { Status = ReportHarmonization.StatusInfo });
        foreach (var capacity in resolved.ZoneThermalCapacityByZoneId.Values.OrderBy(x => x.ZoneId, StringComparer.Ordinal))
            hourlyEntries.Add(EawDiagnosticsFactory.Info(
                DiagnosticCodes.ModelZoneCapacity,
                $"{capacity.ZoneId}: Cvol={capacity.VolumetricHeatCapacityWattHoursPerCubicMetreKelvin:0.######} Wh/(m³K) = {capacity.VolumetricHeatCapacityJoulesPerCubicMetreKelvin:0.###} J/(m³K); owner={capacity.ValueOwner}.",
                capacity.ZoneId));

        var hourlyDiagnostics = EawDiagnosticsFactory.Build("EPB Model · HOURLY_EPW", hourlyEntries);
        var ownership = useByZoneId.ToDictionary(
            kv => kv.Key,
            kv => new EawZoneUseOwnershipData(
                kv.Key,
                kv.Value.ProfileId,
                kv.Value.Profile?.Group.ToString() ?? "Unspecified",
                "GENERIC_M2",
                "GENERIC_M2"),
            StringComparer.Ordinal);
        // ValueFingerprint is the deterministic cache boundary. Keep the complete resolved M2
        // payload in it: ModelId is intentionally stable across geometry edits and therefore cannot
        // by itself invalidate calculations when windows/surfaces are resized.
        var fingerprint = EawFingerprint.Of(new
        {
            Route = "HOURLY_EPW",
            Resolved = resolved,
            TechnicalSystems = resolvedTechnicalSystems?.ValueFingerprint,
        });
        if(resolvedTechnicalSystems?.PassiveAhuCoupling==true || AhuProfileSources.IsGroupAirOnly(resolvedTechnicalSystems)) fingerprint=EawFingerprint.Of(new{Base=fingerprint,PassiveAhuPhysicalSystems=resolvedTechnicalSystems});
        if(localHourlyTerminals) fingerprint=EawFingerprint.Of(new{Base=fingerprint,FingerprintRequiresHourlyTerminals=true});
        if(commonHeating) fingerprint=EawFingerprint.Of(new{Base=fingerprint,CanonicalHeating=true});
        if(commonHeating && resolvedTechnicalSystems?.Cooling.Any(x=>!x.IsPlaceholder)==true) fingerprint=EawFingerprint.Of(new{Base=fingerprint,DirectCooling=resolvedTechnicalSystems.Cooling.Select(x=>x.Data).ToArray()});
        if(dhwService is not null) fingerprint=EawFingerprint.Of(new{Base=fingerprint,DhwService=dhwService});
        if(dhwService?.Mode is "SHARED_HEATING_GENERATOR" or IndependentDhwSystems.Mode) fingerprint=EawFingerprint.Of(new{Base=fingerprint,Storage=resolvedTechnicalSystems!.Heating.Select(h=>h.Data?.ResolvedHourlyStorage).ToArray(),Direct=resolvedTechnicalSystems.Dhw.Select(d=>d.Data?.ResolvedHourlyDirectDhw).ToArray()});
        var hourlyModel = new EawModel(
            $"EPB Model {resolved.ModelId}; zones={buildingModel.Zones.Count}; route=HOURLY_EPW; resolution={hourlyResolution}",
            fingerprint,
            false)
        {
            ResolvedEpbModel = resolved,
            RequiresHourlyTerminals = localHourlyTerminals && !commonHeating,
            CanonicalHeating = commonHeating,
            PhysicalDhwService = dhwService,
            ClimateContext = climateContext,
            AuthoringRoute = "HOURLY_EPW",
            Systems = resolvedTechnicalSystems,
            CanonicalH505xNumericalAdapter = canonicalH505xNumericalAdapter,
            StaticPhysicalSystemSnapshot = staticPhysicalSystemSnapshot,
            UseOwnershipByZoneId = ownership,
            AuthoringDiagnostics = hourlyDiagnostics.Entries,
        };

        if(physicalResearch)
        {
            if(hourlyAssignmentPlan is null)throw new InvalidOperationException("D4A-HOLD: Physical Research requires the canonical Assignment Plan.");
            hourlyModel=hourlyModel with {PhysicalResearchOnly=true,PhysicalEquipmentSnapshot=PhysicalHourlyCalculationCoordinator.Capture(hourlyModel,hourlyAssignmentPlan)};
            da.SetData(0,new EawModelGoo(hourlyModel));
            da.SetData(1,"R7H6PHYSICAL only · Snapshot: "+hourlyModel.PhysicalEquipmentSnapshot.Fingerprint);
            da.SetData(2,new EawDiagnosticsGoo(hourlyDiagnostics));
            return;
        }
        da.SetData(0, new EawModelGoo(hourlyModel));
        da.SetData(1, resolved.IsResolved
            ? "Accepted · HOURLY_EPW · Resolved"
            : resolved.MonthlyAtBridgeReady
                ? "Accepted · HOURLY_EPW · MONTHLY Ready · Hourly Profile Pending"
                : "Accepted · HOURLY_EPW · FailClosed/Pending");
        da.SetData(2, new EawDiagnosticsGoo(hourlyDiagnostics));
        if (!resolved.IsResolved)
        {
            if (resolved.MonthlyAtBridgeReady)
                AddRuntimeMessage(GH_RuntimeMessageLevel.Remark, "HOURLY_EPW is calculation-ready for MONTHLY. One or more zones have no explicit 24 h operating profile, so ISO52016/ISO13790 hourly models remain unavailable; no hourly schedule is invented from AT/B 8110 duration-only profile data.");
            else
                AddRuntimeMessage(GH_RuntimeMessageLevel.Error,
                    "HOURLY_EPW climate accepted, but EPB Model monthly prerequisites failed: " +
                    string.Join(" | ", resolved.MonthlyReadinessBlockers.Take(3)) +
                    ". Inspect EAW-STAGEC-EPW-READINESS entries; Calculate remains fail-closed.");
        }
    }

    private static EawZoneAssignmentPlan RequireCalculationReadyPlan(IGH_DataAccess da, BuildingModelSnapshot buildingModel,bool physicalResearch=false)
        => RequireCalculationReadyPlan(Unwrap(EawDataAccess.Object(da, 3)), buildingModel,physicalResearch);

    private static EawZoneAssignmentPlan RequireCalculationReadyPlan(object? raw, BuildingModelSnapshot buildingModel,bool physicalResearch=false)
    {
        var plan = raw as EawZoneAssignmentPlan
            ?? throw new ArgumentException("Assignment Plan is required and must be EawZoneAssignmentPlan from Zone Manager/Zone Assignments.");
        if (plan.IsPlaceholder)
            throw new InvalidOperationException("Assignment Plan is unresolved/placeholder. Resolve Zone Manager diagnostics before EPB Model assembly.");
        if (!string.Equals(plan.ModelId, buildingModel.ModelId, StringComparison.Ordinal))
            throw new InvalidOperationException($"Assignment Plan belongs to Building Model '{plan.ModelId}', expected '{buildingModel.ModelId}'.");
        if (plan.Systems is null || plan.Systems.IsPlaceholder)
            throw new InvalidOperationException("Assignment Plan does not contain calculation-ready resolved Systems. Recompute it with Hotfix24 Zone Manager/Zone Assignments.");
        if(!physicalResearch&&(plan.Systems.StaticEnvironmentalEquipment is not null||plan.Systems.StaticHydronicEquipment is not null||(plan.Systems.PhysicalProfileSources is not null&&!AhuProfileSources.IsOrdinaryAirOnly(plan.Systems))))throw new InvalidOperationException("E5B2-HOLD: Zone Manager static physical equipment requires Physical Research; legacy Calculate would omit the authored equipment contracts.");
        if(!physicalResearch)EquipmentAdmission.RequireAcceptedCalculation(plan);
        return plan;
    }

    private static void ValidateConstructionOwnership(BuildingModelSnapshot buildingModel, EawConstructionAssignment construction, string label)
    {
        if (construction.BuildingModel is null)
            throw new InvalidOperationException($"{label} have no Building Model.");
        if (!string.Equals(construction.BuildingModel.ModelId, buildingModel.ModelId, StringComparison.Ordinal))
            throw new InvalidOperationException($"Building Model mismatch: input={buildingModel.ModelId}; constructions={construction.BuildingModel.ModelId}.");
        var expectedZones = buildingModel.Zones.Select(x => x.ZoneId).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        var constructionZones = construction.BuildingModel.Zones.Select(x => x.ZoneId).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        if (!expectedZones.SequenceEqual(constructionZones, StringComparer.Ordinal))
            throw new InvalidOperationException($"Building Model zone ownership differs from {label}. Re-materialize Construction Assignment from the current Building Model.");
    }

    private static void ValidatePlanOwnership(BuildingModelSnapshot buildingModel, EawZoneAssignmentPlan plan)
    {
        var expectedZones = buildingModel.Zones.Select(x => x.ZoneId).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        var planZones = plan.IndoorConditionsByZoneId.Keys.OrderBy(x => x, StringComparer.Ordinal).ToArray();
        if (!expectedZones.SequenceEqual(planZones, StringComparer.Ordinal))
            throw new InvalidOperationException("Assignment Plan zone ownership differs from Building Model. Recompute Zone Manager/Zone Assignments from the current model.");
    }

    private static IReadOnlyDictionary<string, EawUseContextDefinition> ResolveIndoorConditions(BuildingModelSnapshot model, IReadOnlyList<object?> raw)
    {
        if (raw.Count == 1 && raw[0] is IReadOnlyDictionary<string, EawUseContextDefinition> direct)
            return ValidateExplicitMap(model, direct);

        var explicitAssignments = raw.OfType<EawZoneIndoorConditionsAssignment>().ToArray();
        if (explicitAssignments.Length > 0)
        {
            if (explicitAssignments.Length != raw.Count)
                throw new ArgumentException("Indoor Conditions cannot mix explicit zone assignments with unassigned definitions.");
            var map = explicitAssignments.ToDictionary(x => x.ZoneId, x => x.Conditions, StringComparer.Ordinal);
            return ValidateExplicitMap(model, map);
        }

        var definitions = raw.OfType<EawUseContextDefinition>().ToArray();
        if (definitions.Length != raw.Count || definitions.Length == 0)
            throw new ArgumentException("Indoor Conditions requires EawUseContextDefinition values or explicit EawZoneIndoorConditionsAssignment values.");
        var orderedZones = model.Zones.OrderBy(x => x.ZoneId, StringComparer.Ordinal).ToArray();
        if (definitions.Length == 1)
            return orderedZones.ToDictionary(x => x.ZoneId, _ => definitions[0], StringComparer.Ordinal);
        if (definitions.Length != orderedZones.Length)
            throw new ArgumentException($"Indoor Conditions count is {definitions.Length}; expected 1 or exactly {orderedZones.Length} definitions for deterministic per-zone assignment.");
        return orderedZones.Select((zone, index) => (zone.ZoneId, Definition: definitions[index]))
            .ToDictionary(x => x.ZoneId, x => x.Definition, StringComparer.Ordinal);
    }

#if !GRASSHOPPER_STUBS
    private static BuildingModelSnapshot RecoverGroundContactRegionsFromNativeGeometry(BuildingModelSnapshot model)
    {
        if (model.GroundContactRegions.Count > 0) return model;
        var ground = model.Boundaries
            .Where(x => x.Condition == BoundaryConditionKind.Ground && x.NetOpaqueAreaM2 > 1e-9)
            .ToArray();
        if (ground.Length == 0 || string.IsNullOrWhiteSpace(model.ModelId) || !EawModelGeometryRegistry.TryGet(model.ModelId, out var geometry))
            return model;

        static double LevelKey(double z) => Math.Round(z, 6, MidpointRounding.AwayFromZero);
        var recovered = new List<GroundContactRegionRecord>();
        foreach (var group in ground.GroupBy(x => (x.BuildingId, Level: LevelKey(x.MinimumElevationM))))
        {
            var boundaries = group.ToArray();
            var boundaryIds = boundaries.Select(x => x.BoundaryId).ToHashSet(StringComparer.Ordinal);
            var floorSurfaceIds = boundaries
                .SelectMany(x => x.SurfaceElementIds)
                .Concat(model.SurfaceElements
                    .Where(x => boundaryIds.Contains(x.ParentBoundaryId) && x.AreaM2 > 1e-9)
                    .Select(x => x.SurfaceElementId))
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            var floorBreps = floorSurfaceIds
                .Select(id => geometry.Surfaces.TryGetValue(id, out var brep) ? brep : null)
                .Where(x => x is not null && x.IsValid)
                .Cast<Brep>().ToArray();
            if (floorBreps.Length == 0) continue;

            var analyticalAreaM2 = boundaries.Sum(x => x.FloorLikeAreaM2 > 1e-9 ? x.FloorLikeAreaM2 : x.GrossAreaM2);
            var nativeArea = floorBreps.Sum(x => Math.Max(0d, AreaMassProperties.Compute(x)?.Area ?? 0d));
            if (!(analyticalAreaM2 > 1e-9) || !(nativeArea > 1e-12)) continue;
            var modelUnitToMetres = Math.Sqrt(analyticalAreaM2 / nativeArea);
            if (!(modelUnitToMetres > 0d) || !double.IsFinite(modelUnitToMetres)) continue;

            var bbox = BoundingBox.Empty;
            foreach (var brep in floorBreps)
            {
                var b = brep.GetBoundingBox(true);
                if (!b.IsValid) continue;
                if (!bbox.IsValid) bbox = b; else bbox.Union(b);
            }
            if (!bbox.IsValid) continue;
            var tol = Math.Max(1e-7, bbox.Diagonal.Length * 1e-7);

            var floorEdges = new Dictionary<string, (int Count, double Length)>(StringComparer.Ordinal);
            foreach (var brep in floorBreps)
            {
                foreach (var edge in brep.DuplicateEdgeCurves(true) ?? Array.Empty<Curve>())
                {
                    if (!TryNativeEdgeKey(edge, tol, out var key, out var length)) continue;
                    if (floorEdges.TryGetValue(key, out var state)) floorEdges[key] = (state.Count + 1, Math.Max(state.Length, length));
                    else floorEdges[key] = (1, length);
                }
            }

            // Exclude party-wall base edges from the exposed ISO 13370 perimeter when exact
            // adjacent-building analytical surfaces are available in the same geometry registry.
            var partyKeys = new HashSet<string>(StringComparer.Ordinal);
            var partyBoundaries = model.Boundaries.Where(x =>
                string.Equals(x.BuildingId, group.Key.BuildingId, StringComparison.Ordinal) &&
                x.Condition == BoundaryConditionKind.AdjacentBuilding).ToArray();
            foreach (var boundary in partyBoundaries)
            foreach (var sid in boundary.SurfaceElementIds)
            {
                if (!geometry.Surfaces.TryGetValue(sid, out var brep) || brep is null || !brep.IsValid) continue;
                foreach (var edge in brep.DuplicateEdgeCurves(true) ?? Array.Empty<Curve>())
                    if (TryNativeEdgeKey(edge, tol, out var key, out _)) partyKeys.Add(key);
            }

            var perimeterNative = floorEdges
                .Where(x => (x.Value.Count & 1) == 1 && !partyKeys.Contains(x.Key))
                .Sum(x => x.Value.Length);
            var perimeterM = perimeterNative * modelUnitToMetres;
            if (!(perimeterM > 1e-9) || !double.IsFinite(perimeterM)) continue;

            var ids = boundaries.Select(x => x.BoundaryId).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            var zoneIds = boundaries.Select(x => x.ZoneId).Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            recovered.Add(new GroundContactRegionRecord
            {
                GroundContactRegionId = "GCR-NATIVE-" + EawFingerprint.Short(new { group.Key.BuildingId, group.Key.Level, ids }),
                BuildingId = group.Key.BuildingId,
                FloorAreaM2 = analyticalAreaM2,
                ExposedPerimeterM = perimeterM,
                GroundElevationM = model.GroundElevationM,
                FloorElevationM = group.Key.Level,
                MeanBasementDepthM = Math.Max(0d, model.GroundElevationM - group.Key.Level),
                ZoneIds = zoneIds,
                GroundBoundaryIds = ids,
            });
        }

        if (recovered.Count == 0) return model;
        var covered = recovered.SelectMany(x => x.GroundBoundaryIds).ToHashSet(StringComparer.Ordinal);
        if (ground.Any(x => !covered.Contains(x.BoundaryId))) return model;
        return new BuildingModelSnapshot
        {
            PackageType = model.PackageType,
            SchemaVersion = model.SchemaVersion,
            ComponentVersion = model.ComponentVersion,
            ModelId = model.ModelId,
            GroundElevationM = model.GroundElevationM,
            Buildings = model.Buildings,
            Storeys = model.Storeys,
            Zones = model.Zones,
            Boundaries = model.Boundaries,
            SurfaceDomains = model.SurfaceDomains,
            GroundContactRegions = recovered.OrderBy(x => x.GroundContactRegionId, StringComparer.Ordinal).ToArray(),
            AnalyticalJunctions = model.AnalyticalJunctions,
            Openings = model.Openings,
            SurfaceElements = model.SurfaceElements,
            UnzonedVolumes = model.UnzonedVolumes,
            Validation = model.Validation,
            TimingsSeconds = model.TimingsSeconds,
            IsValid = model.IsValid,
        };
    }

    private static bool TryNativeEdgeKey(Curve edge, double tolerance, out string key, out double length)
    {
        key = string.Empty; length = 0d;
        if (edge is null || !edge.IsValid) return false;
        try { length = edge.GetLength(); } catch { return false; }
        if (!(length > tolerance)) return false;
        Point3d a, b;
        try { a = edge.PointAtStart; b = edge.PointAtEnd; } catch { return false; }
        string PointKey(Point3d p) => string.Join(",",
            Math.Round(p.X / tolerance).ToString(System.Globalization.CultureInfo.InvariantCulture),
            Math.Round(p.Y / tolerance).ToString(System.Globalization.CultureInfo.InvariantCulture),
            Math.Round(p.Z / tolerance).ToString(System.Globalization.CultureInfo.InvariantCulture));
        var ak = PointKey(a); var bk = PointKey(b); if (string.CompareOrdinal(ak, bk) > 0) (ak, bk) = (bk, ak);
        var l = Math.Round(length / tolerance).ToString(System.Globalization.CultureInfo.InvariantCulture);
        key = ak + "|" + bk + "|" + l;
        return true;
    }
#endif

    private static EawConstructionAssignment RebindConstructionToCurrentModel(
        EawConstructionAssignment construction,
        BuildingModelSnapshot current)
    {
        var boundaryIds = current.Boundaries.Select(x => x.BoundaryId).ToHashSet(StringComparer.Ordinal);
        var openingIds = current.Openings.Select(x => x.OpeningId).ToHashSet(StringComparer.Ordinal);
        var zoneIds = current.Zones.Select(x => x.ZoneId).ToHashSet(StringComparer.Ordinal);

        var unknownOpaqueOverrides = construction.ResolvedOpaqueOverridesByBoundaryId.Keys
            .Where(x => !boundaryIds.Contains(x)).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        if (unknownOpaqueOverrides.Length > 0)
            throw new InvalidOperationException(
                "Construction Context contains opaque overrides for boundaries no longer present in the current Building Model: " +
                string.Join(",", unknownOpaqueOverrides) + ". Re-materialize Construction Assignment.");

        var unknownWindowOverrides = construction.ResolvedWindowOverridesByOpeningId.Keys
            .Where(x => !openingIds.Contains(x)).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        if (unknownWindowOverrides.Length > 0)
            throw new InvalidOperationException(
                "Construction Context contains window overrides for openings no longer present in the current Building Model: " +
                string.Join(",", unknownWindowOverrides) + ". Re-materialize Construction Assignment.");

        static IEnumerable<string> UnknownBoundaryIds(IEnumerable<string> ids, IReadOnlySet<string> known) =>
            ids.Where(x => !string.IsNullOrWhiteSpace(x) && !known.Contains(x));
        static IEnumerable<string> UnknownZoneIds(IEnumerable<string> ids, IReadOnlySet<string> known) =>
            ids.Where(x => !string.IsNullOrWhiteSpace(x) && !known.Contains(x));

        var bridgeUnknownBoundaries = construction.LinearThermalBridges
                .SelectMany(x => UnknownBoundaryIds(x.ResolvedBoundaryIds, boundaryIds))
            .Concat(construction.PointThermalBridges.SelectMany(x => UnknownBoundaryIds(x.ResolvedBoundaryIds, boundaryIds)))
            .Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        if (bridgeUnknownBoundaries.Length > 0)
            throw new InvalidOperationException(
                "Construction Context thermal bridges reference boundaries no longer present in the current Building Model: " +
                string.Join(",", bridgeUnknownBoundaries) + ". Re-materialize Construction Assignment.");

        var bridgeUnknownZones = construction.LinearThermalBridges
                .SelectMany(x => UnknownZoneIds(x.ResolvedZoneIds, zoneIds))
            .Concat(construction.PointThermalBridges.SelectMany(x => UnknownZoneIds(x.ResolvedZoneIds, zoneIds)))
            .Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        if (bridgeUnknownZones.Length > 0)
            throw new InvalidOperationException(
                "Construction Context thermal bridges reference zones no longer present in the current Building Model: " +
                string.Join(",", bridgeUnknownZones) + ". Re-materialize Construction Assignment.");

        return ReferenceEquals(construction.BuildingModel, current)
            ? construction
            : construction with { BuildingModel = current };
    }

    private static IReadOnlyDictionary<string, EawUseContextDefinition> ValidateExplicitMap(BuildingModelSnapshot model, IReadOnlyDictionary<string, EawUseContextDefinition> map)
    {
        var known = model.Zones.Select(x => x.ZoneId).ToHashSet(StringComparer.Ordinal);
        var missing = known.Where(x => !map.ContainsKey(x)).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        var unknown = map.Keys.Where(x => !known.Contains(x)).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        if (missing.Length > 0 || unknown.Length > 0)
            throw new ArgumentException($"Indoor Conditions ownership mismatch. Missing=[{string.Join(",", missing)}]; unknown=[{string.Join(",", unknown)}].");
        return new Dictionary<string, EawUseContextDefinition>(map, StringComparer.Ordinal);
    }

    private static EawDiagnosticEntry ToDiagnostic(string text)
    {
        if (text.StartsWith("ERROR:", StringComparison.Ordinal))
            return EawDiagnosticsFactory.Error(DiagnosticCodes.ModelResolutionMessage, text);
        if (text.Contains("UNRESOLVED", StringComparison.OrdinalIgnoreCase) || text.Contains("PENDING", StringComparison.OrdinalIgnoreCase))
            return EawDiagnosticsFactory.Warning(DiagnosticCodes.ModelResolutionMessage, text);
        return EawDiagnosticsFactory.Info(DiagnosticCodes.ModelResolutionMessage, text);
    }

    private static object? Unwrap(object? value)
    {
        object? current = value;
        for (var i = 0; i < 5 && current is not null; i++)
        {
            if (current is IGH_Goo goo)
            {
                var next = goo.ScriptVariable();
                if (next is not null && !ReferenceEquals(next, current)) { current = next; continue; }
            }
            break;
        }
        return current;
    }
}

/// <summary>API-level explicit mixed-use assignment; production UI may materialize this internally.</summary>
public sealed record EawZoneIndoorConditionsAssignment(string ZoneId, EawUseContextDefinition Conditions);
