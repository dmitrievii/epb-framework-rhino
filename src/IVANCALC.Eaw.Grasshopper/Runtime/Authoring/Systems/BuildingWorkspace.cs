using IVANCALC.Eaw.Grasshopper.Goo;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

// Read-only building projection and source-backed preset choices; no equipment authority.
internal static class BuildingWorkspace
{
    internal sealed record Preset(string Service,string Technology,string Emission,string Label);
    internal sealed record Configuration(string Id,string Heating,string Cooling,string Ventilation,string Dhw,string Label)
    {
        internal string Preview => "Heating: "+SystemPresetCatalog.DisplayName(Heating)+" / "+PhysicalSystemUiCatalog.TemplateEmission("Heating",Heating)+" / "+PhysicalSystemUiCatalog.TemplateDistribution("Heating",Heating)+
            "\nCooling: "+SystemPresetCatalog.DisplayName(Cooling)+"\nDHW: "+SystemPresetCatalog.DisplayName(Dhw)+"; storage and pipe dimensions from existing source defaults\nVentilation: "+SystemPresetCatalog.DisplayName(Ventilation)+"; lighting and functional profile unchanged";
    }
    internal static IReadOnlyList<Configuration> Configurations()=>new Configuration[]{
        new("DISTRICT_DX","DISTRICT_HEATING","AIR_COOLED_ROOM_COMPRESSION","NATURAL","SAME_AS_HEATING","District heating + DX cooling – natural ventilation"),
        new("DISTRICT_NO_COOLING","DISTRICT_HEATING","NOT_INSTALLED","NATURAL","SAME_AS_HEATING","District heating + shared DHW – no cooling"),
        new("GAS_NO_COOLING","GAS_CONDENSING_BOILER","NOT_INSTALLED","NATURAL","SAME_AS_HEATING","Gas condensing boiler + shared DHW – no cooling"),
        new("ELECTRIC_NO_COOLING","DIRECT_ELECTRIC","NOT_INSTALLED","NATURAL","SAME_AS_HEATING","Direct electric heating + shared DHW – no cooling")};
    internal static IReadOnlyList<Preset> Presets()
    {
        var rows=new List<Preset>();
        foreach(var service in new[]{"Heating","Cooling"})
        foreach(var technology in (service=="Heating"?SystemPresetCatalog.HeatingIds:SystemPresetCatalog.CoolingIds))
        {
            var label=SystemPresetCatalog.DisplayName(technology);
            rows.Add(new(service,technology,"TEMPLATE",label+" — "+PhysicalSystemUiCatalog.TemplateEmission(service,technology).Replace(" (H5056-2 service topology)","")+" (source defaults)"));
            foreach(var emitter in PhysicalSystemUiCatalog.EmissionOptions(service,technology).Where(x=>x.Enabled&&x.Id!="TEMPLATE"))
                rows.Add(new(service,technology,emitter.Id,label+" — "+emitter.Label));
        }
        return rows.OrderBy(x=>x.Label,StringComparer.OrdinalIgnoreCase).ToArray();
    }
    internal static IReadOnlyList<EquipmentUiPresentation.BuildingRow> Summary(EawZoneAssignmentPlan? plan,string section,string saved)
    {
        if(plan is null||plan.IsPlaceholder)return Array.Empty<EquipmentUiPresentation.BuildingRow>();
        var rows=EquipmentUiPresentation.BuildingRows(plan,section,saved).ToList();
        if(plan.Systems is not {} s)return rows;
        if(section=="AHU")
        {
            foreach(var a in s.Rlt.Where(x=>!x.IsPlaceholder&&x.Data is not null).Select(x=>x.Data!))
                rows.Add(new(a.SystemKind.ToString(),$"{(a.DesignAirFlowCubicMetresPerHour is double q?q.ToString("0.##")+" m³/h":"Auto airflow")} · {a.ZoneIds.Count} zone(s)"));
            if(rows.Count==0&&s.Ventilation.Any(x=>x.CoreVentilation?.MechanicalVentilatedVolumeFraction>0))rows.Add(new("Mechanical ventilation","Airflow from resolved ventilation source"));
        }
        if(section=="Renewables")
        {
            foreach(var a in s.Photovoltaic.Where(x=>!x.IsPlaceholder&&x.Data is not null).Select(x=>x.Data!))rows.Add(new("Photovoltaics",$"{a.TotalPeakPowerKilowatts:0.##} kWp · {a.TotalAreaSquareMetres:0.##} m²"));
            foreach(var a in s.SolarThermal.Where(x=>!x.IsPlaceholder&&x.Data is not null).Select(x=>x.Data!))rows.Add(new("Solar thermal",$"{a.CollectorAreaSquareMetres:0.##} m² · {a.ServedService}"));
        }
        if(section=="Storage")foreach(var a in s.Battery.Where(x=>!x.IsPlaceholder&&x.Data is not null).Select(x=>x.Data!))rows.Add(new("Electrical storage",$"{a.UsableCapacityKilowattHours:0.##} kWh · external"));
        return rows;
    }
    internal sealed record CylinderRow(string Id,string Name,string Generator,string Circuit,double Litres,string Location,int Zones);
    internal static IReadOnlyList<CylinderRow> Cylinders(string saved)
    {
        // The legacy cylinder transaction can only mutate boiler-only topology. In a mixed
        // contract retain the per-device field editor rather than hiding or dropping HP storage.
        if(!IndependentPlantAuthoring.CanUseBoilerTopologyEditor(saved))return Array.Empty<CylinderRow>();
        return IndependentPlantAuthoring.DeclaredGroups(saved).Select((g,i)=>{
            var top=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedMonthlyBuildingBalance.ResolveTopology(g.Owner,g.BuildingId,g.Emissions.Select(e=>e.Id).ToArray());
            var generator=g.Generator.Fuel==IVANCALC.Eaw.Normative.At2025.H5056_1.H5056BoilerFuel.Gas?"Gas boiler":"Biomass boiler";
            return new CylinderRow(top.Storage.Id,$"DHW cylinder {i+1:00}",generator+$" {i+1:00}",$"DHW {i+1:00}",g.Physical.DhwNetwork.StorageVolumeLitres!.Value,g.Physical.DhwNetwork.StorageLocation.ToString(),g.Emissions.Count);
        }).ToArray();
    }
    internal sealed record CircuitOperation(string Circuit,string Generators,string Strategy,string Rating);
    // Only actual source-backed circuit/generator relationships; not a new dispatch model.
    internal static IReadOnlyList<CircuitOperation> Operations(string saved)
    {
        if(string.IsNullOrWhiteSpace(saved))return Array.Empty<CircuitOperation>();
        var independent=IndependentPlantAuthoring.IsContract(saved)?IndependentPlantAuthoring.Parse(saved):null;
        var groups=independent?.Groups??IndependentPlantAuthoring.DeclaredGroups(saved);
        var rows=new List<CircuitOperation>();
        for(int i=0;i<groups.Count;i++){
            var g=groups[i];var name=g.Generator.Fuel==IVANCALC.Eaw.Normative.At2025.H5056_1.H5056BoilerFuel.Gas?"Gas boiler":"Biomass boiler";
            var power=$"{g.Generator.NominalPowerPerSystemKilowatts:0.##} kW (shared)";
            rows.Add(new($"Heating {i+1:00}",name+$" {i+1:00}","Monovalent",power));
            rows.Add(new($"DHW {i+1:00}",name+$" {i+1:00}","Monovalent / shared with heating",power));
        }
        if(independent is not null)
        {
            foreach(var heatPumpGroup in independent.HeatPumps??Array.Empty<IVANCALC.Eaw.Orchestration.H5056IndependentMonthlyPlantGroups.HeatPumpGroup>())
            {
                var owner=IVANCALC.Eaw.Orchestration.H5056IndependentMonthlyPlantGroups.ResolveHeatPumpOwnership(heatPumpGroup);
                var backup=heatPumpGroup.Services.EffectiveBackup;
                foreach(var circuit in owner.Circuits)
                {
                    var connected=heatPumpGroup.Graph.GeneratorUnits.Where(g=>circuit.GeneratorIds.Contains(g.Id)).ToArray();
                    var rating=string.Join(" / ",connected.Select(g=>g.Id==heatPumpGroup.GeneratorId?$"{heatPumpGroup.Classification.NominalPowerKilowatts:0.##} kW":g.Id==backup?.GeneratorId?$"{backup.NominalThermalKw:0.##} kW":"Declared rating"));
                    rows.Add(new(circuit.Id,string.Join(" + ",connected.Select(g=>g.TechnologyId+" · "+g.Id)),backup is not null&&circuit.GeneratorIds.Contains(backup.GeneratorId)?backup.Dispatch.ToString():"Shared compressor / service calendar",rating));
                }
            }
            return rows;
        }
        if(rows.Count>0||T59AuthoringRuntime.IsContract(saved))return rows;
        var local=InstalledEquipmentAuthoring.Parse(saved);
        if(local.Equipment.GeneratorKind==IVANCALC.Eaw.Normative.At2025.H5056_1.H5056GeneratorKind.BivalentHeatPump&&local.ClimateAndAssessment.LocalHeatPumpEquipment is {} hp){
            var rating=$"{hp.NominalHeatPumpKilowatts:0.##} / {hp.BackupBoilerKilowatts:0.##} kW";
            rows.Add(new("Heating 01","Air/water heat pump + log boiler","Bivalent alternative",rating));
            rows.Add(new("DHW 01","Coupled heat pump + log boiler","Existing combined plant operator",rating));
        }
        return rows;
    }
    internal sealed record PipeRow(string Circuit,string Section,string Location,BuildingEquipmentAuthoring.Field Length,BuildingEquipmentAuthoring.Field Insulation);
    internal static IReadOnlyList<PipeRow> DeclaredPipes(string saved)
    {
        if(string.IsNullOrWhiteSpace(saved))return Array.Empty<PipeRow>();
        bool independent=IndependentPlantAuthoring.IsContract(saved);
        if(!independent&&!MonthlyEquipmentAuthoring.IsShared(saved))return Array.Empty<PipeRow>();
        var groups=independent?IndependentPlantAuthoring.Parse(saved).Groups:new[]{MonthlyEquipmentAuthoring.ParseShared(saved)};
        var fields=BuildingEquipmentAuthoring.Fields(saved).ToDictionary(x=>x.Path,StringComparer.Ordinal);
        var rows=new List<PipeRow>();
        for(int i=0;i<groups.Count;i++){
            var group=groups[i];var h=group.Physical.HeatingNetwork;var d=group.Physical.DhwNetwork;
            string root=(independent?$"/groups/{i}":"")+"/sharedMonthly/physical/";
            void Add(string service,string section,string length,string insulation,string location)=>rows.Add(new(service+" "+(i+1).ToString("00"),section,location,fields[root+length],fields[root+insulation]));
            Add("Heating","Main","mainLengthMetres","heatingNetwork/distributionInsulation",h.DistributionLocation.ToString());
            Add("Heating","Riser","riserLengthMetres","heatingNetwork/riserInsulation",h.RiserLocation.ToString());
            Add("DHW","Main","dhwNetwork/distributionLengthMetres","dhwNetwork/distributionInsulation",d.DistributionLocation.ToString());
            Add("DHW","Riser","dhwNetwork/riserLengthMetres","dhwNetwork/riserInsulation",d.RiserLocation.ToString());
            if(d.HasCirculation){
                // The circulation operator consumes the same insulation properties as the DHW supply network.
                Add("DHW","Circulation main","dhwNetwork/circulationDistributionLengthMetres","dhwNetwork/distributionInsulation",d.DistributionLocation.ToString());
                Add("DHW","Circulation riser","dhwNetwork/circulationRiserLengthMetres","dhwNetwork/riserInsulation",d.RiserLocation.ToString());
            }
        }
        return rows;
    }
    internal sealed record Section(string Label,string Target);
    // Functional flow only: actual component order and filter geometry are not established by this draft.
    internal static IReadOnlyList<Section> AirPath(NormativeVentilationDraft a,bool normativeHeat,bool normativeHumidity)
    {
        var s=new List<Section>();
        if(a.SystemTypeId==NormativeVentilationDraft.SystemTypeIdChoice.NATURAL)return s;
        if(a.HeatRecoveryMode is NormativeVentilationDraft.HeatRecoveryModeChoice.SENSIBLE or NormativeVentilationDraft.HeatRecoveryModeChoice.HEAT_AND_MOISTURE || a.HeatRecoveryMode==NormativeVentilationDraft.HeatRecoveryModeChoice.TEMPLATE&&a.SystemTypeId==NormativeVentilationDraft.SystemTypeIdChoice.MECHANICAL_AIR_RENEWAL)
            s.Add(new(a.HeatRecoveryTemperatureEfficiency is double e?$"Recovery · {e:P0}":"Recovery · source", "AHU"));
        var h=a.HourlySections;
        if(h.Enabled)
        {
            if(!string.IsNullOrEmpty(h.HeatingGeneratorId)||h.HeatingHydraulics.Enabled)s.Add(new("Heating coil","Physical sections"));
            if(h.Cooling!=AhuPhysicalSectionsDraft.CoolingKind.None)s.Add(new(h.Cooling==AhuPhysicalSectionsDraft.CoolingKind.Wet?"Cooling / dehumidification":"Cooling coil","Physical sections"));
            if(h.Humidification!=AhuPhysicalSectionsDraft.HumidifierKind.None)s.Add(new("Humidifier","Physical sections"));
        }
        else
        {
            if(normativeHeat||a.AirTreatmentMode is NormativeVentilationDraft.AirTreatmentModeChoice.HEATING or NormativeVentilationDraft.AirTreatmentModeChoice.HEATING_HUMIDIFICATION_COOLING)s.Add(new("Heating / air treatment","Normative air heater"));
            if(a.AirTreatmentMode==NormativeVentilationDraft.AirTreatmentModeChoice.HEATING_HUMIDIFICATION_COOLING)s.Add(new("Cooling / air treatment","AHU"));
            if(normativeHumidity||a.AirTreatmentMode==NormativeVentilationDraft.AirTreatmentModeChoice.HEATING_HUMIDIFICATION_COOLING)s.Add(new("Humidification","Normative humidifier"));
        }
        s.Add(new("Supply fan","AHU"));return s;
    }
}
