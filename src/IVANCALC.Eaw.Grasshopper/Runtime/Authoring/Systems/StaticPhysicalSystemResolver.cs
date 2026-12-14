using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Static, immutable, owner-labelled values resolved before Calculate. This is a
/// projection of the exact typed H505x adapter inputs, never a second normative solver.</summary>
public sealed record EawStaticPhysicalValue(
    string ZoneId, string Service, string Section, string Key, string Label,
    double? Number, string Display, string Unit, string Origin, string Source,
    string Influence, bool IsResolved = true);

public sealed record EawStaticPhysicalSystemSnapshot(
    string ModelId, string NumericalPayloadFingerprint, string ValueFingerprint,
    IReadOnlyList<EawStaticPhysicalValue> Values, string SourceId)
{
    public IReadOnlyList<EawStaticPhysicalValue> For(IReadOnlyCollection<string> zoneIds,string service,string section) =>
        Values.Where(x=>zoneIds.Contains(x.ZoneId) && x.Service==service && x.Section==section).ToArray();
}

/// <summary>
/// Shared static physical resolver. Uses the same H505x catalogs and BF=0.8×BGF convention as
/// AT2025 StageC; values are advisory projections of the *same* canonical typed inputs that
/// StageC/Calculate consume. No annual kWh or simulated operating temperatures enter this graph.
/// </summary>
public static class StaticPhysicalSystemResolver
{
    public const string SourceId = "STAGEG/REPAIR12-REPAIR3/STATIC-PHYSICAL-RESOLVER";

    public static string NumericalFingerprint(EawCanonicalH505xNumericalAdapterResult adapter) =>
        EawFingerprint.Of(new {H5056=adapter.FinalHeatingDhwDefinitions ?? adapter.HeatingDhwDefinitions,
            H5057=adapter.FinalRltDefinitions ?? adapter.RltDefinitions,
            H5058=adapter.FinalCoolingDefinitions ?? adapter.CoolingDefinitions,
            H5059=adapter.FinalLightingDefinitions ?? adapter.LightingDefinitions});

    public static EawStaticPhysicalSystemSnapshot Resolve(BuildingModelSnapshot model,
        EawCanonicalH505xNumericalAdapterResult adapter, EawBuildingSystems? systems = null)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(adapter);
        var values = new List<EawStaticPhysicalValue>();
        var zones=model.Zones.ToDictionary(z=>z.ZoneId,StringComparer.Ordinal);
        void Put(string zone,string service,string section,string key,string label,double? v,string unit,
            string origin,string source,string influence,string? display=null)
        {
            if(v.HasValue && !double.IsFinite(v.Value))throw new InvalidOperationException($"Nonfinite static value: {zone}/{service}/{key}");
            values.Add(new(zone,service,section,key,label,v,
                display ?? (v.HasValue?$"{v.Value:0.###}{(unit.Length>0?" "+unit:"")}":"Not source-resolved"),
                unit,origin,source,influence,v.HasValue||display is not null));
        }
        // H5056 zone geometry is independently materialized by StageC using exactly this
        // BuildingCreator FloorAreaM2 as BGF and B8110's explicit GrossFloorAreaFactor basis.
        foreach(var d in adapter.FinalHeatingDhwDefinitions ?? adapter.HeatingDhwDefinitions)
        {
            var id=d.ZoneId.Value;
            if(!zones.TryGetValue(id,out var zone))throw new InvalidOperationException($"Static resolver: H5056 zone '{id}' not found in Building Model.");
            var bgf=zone.FloorAreaM2;
            if(!double.IsFinite(bgf)||bgf<=0)throw new InvalidOperationException($"Static resolver: invalid BGF in zone '{id}'.");
            var bf=B8110ReferenceGeometryConventions.ReferenceFloorAreaFromGrossFloorArea(bgf);
            Put(id,"Heating","Distribution","BF","Reference floor area BF",bf,"m²","GEOMETRY_DERIVED","B8110: BF = 0.8 × BGF","Basis for H5056 Table 26 pipe lengths");
            Put(id,"Heating","Distribution","BGF","Conditioned gross floor area",bgf,"m²","GEOMETRY_DERIVED","BuildingCreator / StageC","Basis for H5056 Table 25 pipe diameters");
            try
            {
                var e=H5056ResolvedHeatingEquipment.Emission(d);
                Put(id,"Heating","Emission","EmissionLoss","Emitter loss qH,Ab",H5056ExactDefaultCatalog.EmitterLossWattsPerSquareMetre(e.EmitterType),"W/m²","NORMATIVE_DERIVED","H5056 Table 23","Contribution to emission losses");
                Put(id,"Heating","Emission","ControlLoss","Regulation loss qH,Reg",H5056ExactDefaultCatalog.RoomControlLossWattsPerSquareMetre(e.RoomControlType),"W/m²","NORMATIVE_DERIVED","H5056 Table 22","Contribution to regulation losses");
                Put(id,"Heating","Emission","AccountingLoss","Accounting loss qH,Abrechnung",H5056ExactDefaultCatalog.HeatingCostAccountingLossWattsPerSquareMetre(e.HeatingCostAccountingType),"W/m²","NORMATIVE_DERIVED","H5056 Table 24","Contribution to emission/usage loss");
            }
            catch(InvalidOperationException ex){Put(id,"Heating","Emission","EmissionStatus","H5056 emission closure",null,"","UNRESOLVED","H5056 emission catalog",ex.Message);}
            try
            {
                var p=d.HeatingDistributionAuthoring;
                var r=H5056ResolvedHeatingEquipment.Distribution(d);
                var units=r.SystemUnitCount;
                if(units<=0)throw new InvalidOperationException("H5056 distribution requires positive system-unit count.");
                var flow=d.Overrides?.HeatingFlowTemperatureCelsius??r.DesignFlowTemperatureCelsius;
                var ret=d.Overrides?.HeatingReturnTemperatureCelsius??r.DesignReturnTemperatureCelsius;
                Put(id,"Heating","Distribution","FlowDesign","Design flow temperature",flow,"°C",p?.DesignFlowTemperatureCelsius is not null||d.Overrides?.HeatingFlowTemperatureCelsius is not null?"OVERRIDE":"NORMATIVE_PRESET","H5056 Table 25 / project override","Boundary condition for heating circuit model");
                Put(id,"Heating","Distribution","ReturnDesign","Design return temperature",ret,"°C",p?.DesignReturnTemperatureCelsius is not null||d.Overrides?.HeatingReturnTemperatureCelsius is not null?"OVERRIDE":"NORMATIVE_PRESET","H5056 Table 25 / project override","Boundary condition for heating circuit model");
                Put(id,"Heating","Distribution","DesignMean","Design mean circuit temperature",0.5*(flow+ret),"°C","DERIVED","H5056 constant-temperature design point","Design state; real mean temperature is calculated dynamically");
                Put(id,"Heating","Distribution","CircuitControl","Circuit control",null,"","NORMATIVE_PRESET","H5056 Table 25","Constant vs variable flow-temperature response",r.CircuitControlMode.ToString());
                Put(id,"Heating","Distribution","SystemUnits","Distribution system units",units,"-","NORMATIVE_PRESET","H5056 Table 25","Length and diameter normalization");
                foreach(var section in new[]{H5056PipeSection.Distribution,H5056PipeSection.Riser,H5056PipeSection.Branch})
                {
                    var name=section.ToString();
                    var pipe=H5056ResolvedHeatingEquipment.ResolvePipe(d,r,bf,bgf,units,section);
                    Put(id,"Heating","Distribution",name+"Length",name+" pipe length",pipe.LengthMetres,"m",pipe.ExplicitLength?"OVERRIDE":"NORMATIVE_DERIVED","H5056 Table 26","Multiplies linear pipe heat loss");
                    Put(id,"Heating","Distribution",name+"Diameter",name+" outside pipe diameter",pipe.DiameterMillimetres,"mm","NORMATIVE_DERIVED","H5056 Table 25","Determines pipe heat emission");
                    Put(id,"Heating","Distribution",name+"Q",name+" pipe conductance",pipe.LinearConductanceWattsPerMetreKelvin,"W/(m·K)","NORMATIVE_DERIVED","H5056 Table 27","Linear pipe loss per kelvin");
                    Put(id,"Heating","Distribution",name+"F",name+" equivalent-length factor",pipe.EquivalentLengthFactor,"-","NORMATIVE_DERIVED","H5056 Table 28","Allowance for fittings");
                    Put(id,"Heating","Distribution",name+"Insulation",name+" pipe insulation δ/d",null,"","NORMATIVE_PRESET","H5056 Tables 27–28","Heat emission and fittings loss",PhysicalSystemUiCatalog.PipeInsulationLabel(pipe.Insulation));
                }
            }
            catch(InvalidOperationException ex){Put(id,"Heating","Distribution","DistributionStatus","H5056 distribution closure",null,"","UNRESOLVED","H5056 Tables 25–28",ex.Message);}
            // Repair4: nominal nameplate power and explicitly declared maximum available
            // output are separate: a test rating is not a temperature-dependent power curve.
            var typedGenerator=systems?.Heating.Where(h => !h.IsPlaceholder && h.Data is not null &&
                h.Data.ZoneIds.Any(z => z.Value == id)).Select(h=>h.Data!.Generator).SingleOrDefault();
            var nominalKw=d.Overrides?.NominalHeatingPowerKilowatts ??
                d.GeneratorClassification?.NominalPowerKilowatts ?? typedGenerator?.RatedPowerKilowatts;
            Put(id,"Heating","Generation","NominalThermalCapacity",
                "Declared nominal thermal output",nominalKw,"kW",
                d.Overrides?.NominalHeatingPowerKilowatts is not null?"OVERRIDE":"TYPED_PROVIDER",
                "H5056 generator classification / project rating",
                "Plant nominal capacity at rated conditions; not automatically peak delivered load");
            if(typedGenerator is not null)
            {
                var capacity=global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.GeneratorCapacityEnvelopeResolver.Resolve(typedGenerator);
                Put(id,"Heating","Generation","MaximumAvailableThermalLoad",
                    "Maximum available thermal output (declared design point)",
                    capacity.CombinedAvailableMaximumKilowatts,"kW",
                    capacity.CombinedAvailableMaximumKilowatts is null?"UNDECLARED":"PROJECT_DESIGN",
                    "Generator declared maximum capacity",
                    "Caps generator dispatch at declared operating point; hourly temperature-dependent capacity belongs to Calculate");
                if(typedGenerator.Secondary is not null)
                {
                    Put(id,"Heating","Generation","PrimaryRatedCapacity",
                        "Primary generator rated thermal power",capacity.PrimaryNominalKilowatts,"kW",
                        "TYPED_PROVIDER","Bivalent primary equipment", "Primary source nameplate capacity");
                    Put(id,"Heating","Generation","SecondaryRatedCapacity",
                        "Secondary generator rated thermal power",capacity.SecondaryNominalKilowatts,"kW",
                        "TYPED_PROVIDER","Bivalent secondary equipment", "Backup/peak source nameplate capacity");
                    Put(id,"Heating","Generation","PrimaryAvailableCapacity",
                        "Primary maximum available thermal power",capacity.PrimaryAvailableMaximumKilowatts,"kW",
                        capacity.PrimaryAvailableMaximumKilowatts.HasValue?"PROJECT_DESIGN":"UNDECLARED",
                        "Bivalent generator capacity constraint","Primary supply limit at declared design condition");
                    Put(id,"Heating","Generation","SecondaryAvailableCapacity",
                        "Secondary maximum available thermal power",capacity.SecondaryAvailableMaximumKilowatts,"kW",
                        capacity.SecondaryAvailableMaximumKilowatts.HasValue?"PROJECT_DESIGN":"UNDECLARED",
                        "Bivalent generator capacity constraint","Secondary/peak supply limit at declared design condition");
                    Put(id,"Heating","Generation","BivalencePoint",
                        "Bivalence outdoor temperature",capacity.BivalenceTemperatureCelsius,"°C",
                        "PROJECT_DESIGN","H5056 §9.4.1 / §9.4.2","Static switch / dispatch threshold");
                    Put(id,"Heating","Generation","BivalentMode","Bivalent operating mode",null,"",
                        "TYPED_PROVIDER","H5056 bivalent design declaration",
                        "Alternative: switch; parallel: simultaneous peak assistance",capacity.Mode);
                    Put(id,"Heating","Generation","NormativeDispatchStatus","H5056 dispatch readiness",null,"",
                        capacity.CanCalculateCertifiedH5056?"SOURCE_REGISTERED":"UNSUPPORTED",
                        "H5056 source-registered generation route",
                        "Unsupported combinations must fail closed, never be simulated as HP + wood boiler",capacity.RegulatoryStatus);
                }
            }
            // Generation data is static at the rated/design point. HP thermodynamics
            // are separate from boiler full-load efficiency and never shown as boiler η.
            var classification=d.GeneratorClassification;
            if(classification?.HeatPumpSourceSinkFamily is { } family)
            {
                var quality=d.Overrides?.HeatPumpThermodynamicQualityFactor;
                if(quality is null && classification.ConstructionYear is { } year)
                    quality=H5056HeatPumpTable41.DefaultThermodynamicQualityFactor(family,
                        H5056HeatPumpTable41.PeriodFromConstructionYear(year));
                Put(id,"Heating","Generation","HeatPumpF0","Heat-pump quality factor f0",quality,"-",
                    d.Overrides?.HeatPumpThermodynamicQualityFactor is not null?"OVERRIDE":"NORMATIVE_DERIVED",
                    "H5056 Table 41","Design-point Carnot COP multiplier");
                Put(id,"Heating","Generation","DeclaredTestCop","Heat-pump declared test COP",
                    d.Overrides?.HeatPumpTestCop,"-","OVERRIDE","H5056 project heat-pump test point",
                    "Performance reference, not annual SPF");
            }
            else
            {
                double? eta=d.Overrides?.GeneratorEfficiencyAtFullLoad;
                var origin=eta.HasValue?"OVERRIDE":"NORMATIVE_DERIVED";
                if(eta is null && classification?.Section18BoilerSelector is { } selector)
                    eta=H5056Section18BoilerDefaultCatalog.Resolve(selector).EfficiencyAtFullLoad;
                if(eta is null && classification?.IndependentProductionGenerator!=true)
                    eta=H5056NormativeDefaults.Resolve(H5056HeatingDhwCatalog.Metadata(d.Preset)).GeneratorEfficiencyAtFullLoad;
                Put(id,"Heating","Generation","FullLoadEta","Full-load generator efficiency η",eta,"-",origin,
                    "H5056 §18","Nominal reference efficiency, not effective annual efficiency");
            }
            if(H5056HeatingStorageCatalog.TryResolve(d.Preset,d.HeatingStorageAuthoring,out var store))
            {
                // A store with sizing from generator power cannot be assigned a volume
                // until that typed power is available. Never fabricate it from zone area.
                var volume=store.ExplicitVolumeLitres;
                if(volume is null && d.Overrides?.NominalHeatingPowerKilowatts is { } kw)
                    volume=H5056HeatingStorageCatalog.DefaultVolumeLitres(store.SizingRoute,kw);
                Put(id,"Heating","Storage","Volume","Heating storage volume",volume,"l",
                    store.ExplicitVolumeLitres is not null?"OVERRIDE":"NORMATIVE_DERIVED",
                    "H5056 Table 29–34","Heat-storage capacity / standing losses");
                if(volume is > 0)
                    Put(id,"Heating","Storage","TestLoss","Heating storage test loss",
                        H5056HeatingStorageCatalog.DailyTestLossKilowattHoursPerDay(store.AgeClass,volume.Value),
                        "kWh/day","NORMATIVE_DERIVED","H5056 Eq.71–72","Rated 45 K standing loss, not annual kWh");
                Put(id,"Heating","Storage","Connections","Storage connection heat-loss coefficient",
                    H5056HeatingStorageCatalog.ConnectionLossWattsPerKelvin(store),"W/K",
                    "NORMATIVE_DERIVED","H5056 Table 34","Storage connection heat loss");
            }
            // StageC/Phase43 attaches the final topology after StageG. Its StageG
            // typed DHW source is already available in the calculation-ready Systems
            // payload. The UI must resolve the source now, not await Calculate.
            var dhwSources=systems?.Dhw.Where(x=>x.Data is not null &&
                x.Data.ZoneIds.Any(z=>z.Value==id)).Select(x=>x.Data!).ToArray()
                ?? Array.Empty<EawDhwSystemData>();
            if(dhwSources.Length>1)throw new InvalidOperationException($"Zone {id} has multiple typed DHW sources.");
            var h=d.DhwTopology?.LossInput ?? dhwSources.FirstOrDefault()?.AuthoredLossInput;
            if(h is null && dhwSources.Length==1 && H5056DhwLossCatalog.TryResolve(d.Preset,out var presetDhw))
                h=presetDhw;
            if(h is not null)
            {
                var units=Math.Max(1,h.SystemUnitCount);
                // The DHW calculator explicitly prefers project BGF/system, otherwise the
                // current zone's gross area divided by declared H5056 system units.
                var bgfPerSystem=h.GrossFloorAreaPerSystemSquareMetres??bgf/units;
                var bfPerSystem=B8110ReferenceGeometryConventions.ReferenceFloorAreaFromGrossFloorArea(bgfPerSystem);
                Put(id,"DHW","Distribution","BFPerSystem","DHW BF per system",bfPerSystem,"m²",h.GrossFloorAreaPerSystemSquareMetres.HasValue?"OVERRIDE":"GEOMETRY_DERIVED","H5056 BF = 0.8 × BGF/system","Normative pipe dimensions");
                Put(id,"DHW","Emission","FittingLoss","DHW draw-off fitting loss",
                    H5056DhwLossCatalog.FittingLossWattsPerSquareMetre(h.FittingType),"W/m²",
                    "NORMATIVE_DERIVED","H5056 Table 4","Water draw-off and useful-energy auxiliary loss");
                Put(id,"DHW","Emission","AccountingLoss","DHW accounting loss",
                    H5056DhwLossCatalog.AccountingLossWattsPerSquareMetre(h.AccountingType),"W/m²",
                    "NORMATIVE_DERIVED","H5056 Table 5","Water consumption accounting loss");
                Put(id,"DHW","Distribution","HasCirculation","Circulation enabled",null,"",
                    "TYPED_PROVIDER","H5056 physical topology","Enables circulation pipe and pump operation",
                    h.HasCirculation?"Yes":"No");

                foreach(var (name,section,actual,enabled) in new (string,H5056DhwPipeSection,double?,bool)[]{
                    ("Distribution",H5056DhwPipeSection.Distribution,h.DistributionLengthMetres,h.DistributionAndRiserApplicable),
                    ("Riser",H5056DhwPipeSection.Riser,h.RiserLengthMetres,h.DistributionAndRiserApplicable),
                    ("Branch",H5056DhwPipeSection.Branch,h.BranchLengthMetres,true),
                    ("CirculationDistribution",H5056DhwPipeSection.CirculationDistribution,h.CirculationDistributionLengthMetres,h.HasCirculation&&h.DistributionAndRiserApplicable),
                    ("CirculationRiser",H5056DhwPipeSection.CirculationRiser,h.CirculationRiserLengthMetres,h.HasCirculation&&h.DistributionAndRiserApplicable)})
                {
                    var length=enabled?(actual??H5056DhwLossCatalog.DefaultLengthMetres(bfPerSystem,section,h.UsageCategory)):0.0;
                    Put(id,"DHW","Distribution",name+"Length",name+" pipe length",length,"m",!enabled?"NOT_APPLICABLE":actual.HasValue?"OVERRIDE":"NORMATIVE_DERIVED","H5056 Table 6","Pipe heat loss / circulation use");
                }
                Put(id,"DHW","Distribution","CirculationInstalled","DHW circulation installed",null,"","PHYSICAL_TOPOLOGY","H5056 service topology","Controls circulation operation",h.HasCirculation?"Yes":"No");
                if(h.StorageType!=H5056DhwStorageType.None && h.StorageVolumeLitres is { } vl && h.StorageType!=H5056DhwStorageType.MultipleSmallElectric)
                    Put(id,"DHW","Storage","TestLoss","DHW storage daily test loss",H5056DhwLossCatalog.StorageDailyStandbyLossKilowattHours(h.StorageType,vl,1),"kWh/day","NORMATIVE_DERIVED","H5056 storage catalog","Standby loss at test conditions, not annual demand");
            }
        }
        foreach(var c in adapter.FinalCoolingDefinitions ?? adapter.CoolingDefinitions)
        foreach(var id in c.ZoneIds.Select(z=>z.Value))
        {
            Put(id,"Cooling","Emission","Efficiency","Cooling emission efficiency",c.EmissionEfficiency,"-","TYPED_PROVIDER","H5058 definition","Scales room cooling demand");
            Put(id,"Cooling","Distribution","Efficiency","Cooling distribution efficiency",c.DistributionEfficiency,"-","TYPED_PROVIDER","H5058 definition","Scales required generator cooling");
            Put(id,"Cooling","Generation","NominalEer","Nominal declared EER",c.UseNormativeGenerationDefaults?null:c.GenerationEnergyEfficiencyRatio,"-","TYPED_PROVIDER","H5058 generator route","Source EER; load-dependent part load remains Calculate",c.UseNormativeGenerationDefaults?"Normative EER depends on machine/operating point":null);
            Put(id,"Cooling","Emission","RoomUnit","Room cooling terminal",null,"","TYPED_PROVIDER","H5058 physical room-unit kind","Determines how the room cooling load is emitted",c.RoomUnitKind.ToString());
            Put(id,"Cooling","Emission","SystemKind","Cooling system type",null,"","TYPED_PROVIDER","H5058 system declaration","Determines available generator / emission routes",c.SystemKind.ToString());
            Put(id,"Cooling","Distribution","ChilledWaterTemperatures","Chilled-water design temperature pair",null,"","TYPED_PROVIDER","H5058 chilled-water temperature selection","Rated circuit boundary; instantaneous temperatures are dynamic",c.ChilledWaterTemperatures.ToString());
            Put(id,"Cooling","Distribution","AirDistribution","Air distribution route",null,"","TYPED_PROVIDER","H5058 distribution declaration","Air-side transport heat gains and fan auxiliary conditions",c.AirDistributionKind.ToString());
            Put(id,"Cooling","Generation","NominalCapacity","Declared generator capacity",c.NominalCoolingCapacityKilowatts>0?c.NominalCoolingCapacityKilowatts:null,"kW","TYPED_PROVIDER","H5058 cooling capacity resolution","Static capacity input; a demand-derived capacity is calculated only if explicitly configured");
            Put(id,"Cooling","Generation","CapacityMode","Cooling capacity definition",null,"","TYPED_PROVIDER",c.CapacityResolutionSource,"Whether rated capacity is declared or derived",c.CapacityResolutionMode.ToString());
            Put(id,"Cooling","Generation","CoolingWaterTemperatures","Cooling-water design temperature pair",null,"","TYPED_PROVIDER","H5058 cooling water selection","Rated heat-rejection boundary",c.CoolingWaterTemperatures.ToString());
            Put(id,"Cooling","Generation","PartLoadControl","Part-load control",null,"","TYPED_PROVIDER","H5058 partial-load declaration","Determines calculation-time part-load response",c.PartLoadControlKind.ToString());
            Put(id,"Cooling","Generation","RegulationFactor","Regulation factor",c.RegulationFactor,"-","TYPED_PROVIDER","H5058 regulation definition","Controls system regulation losses");
            Put(id,"Cooling","Generation","HeatRejection","Heat rejection route",null,"","TYPED_PROVIDER","H5058 heat-rejection declaration","Choice of heat-rejection machine and auxiliary energy",c.HeatRejectionKind.ToString());
            Put(id,"Cooling","Generation","OperatingTime","Cooling operating time control",null,"","TYPED_PROVIDER","H5058 operating-time contract","Controls operation before dynamic demand evaluation",c.CoolingOperatingTimeKind.ToString());
            Put(id,"Cooling","Generation","NightSetback","Night setback",c.NightSetbackHoursPerDay,"h/day","TYPED_PROVIDER","H5058 definition","Operating schedule boundary");
            Put(id,"Cooling","Generation","WeekendSetback","Weekend setback",c.WeekendSetbackHoursPerWeek,"h/week","TYPED_PROVIDER","H5058 definition","Operating schedule boundary");
        }
        // RLT is ventilation-ID owned and may serve multiple zones. Resolve the actual
        // StageG Systems zone ownership; never broadcast one RLT source to all system sets.
        foreach(var r in adapter.FinalRltDefinitions ?? adapter.RltDefinitions)
        {
            var owningZones=systems?.Ventilation.Where(x=>x.CoreVentilation is not null &&
                x.CoreVentilation.Id==r.VentilationId)
                .SelectMany(x=>x.CoreVentilation!.ZoneIds.Select(z=>z.Value)).Distinct(StringComparer.Ordinal).ToArray()
                ?? Array.Empty<string>();
            // No matching zone ownership: retain the unassigned physical system in the
            // trace without assigning its numbers to a random zone.
            foreach(var id in owningZones.Length>0?owningZones:new[]{"UNOWNED_VENT:"+r.VentilationId.Value})
            {
            Put(id,"Ventilation","Heat Recovery","EtaT","Declared sensible recovery",r.HeatRecoveryFraction,"-","TYPED_PROVIDER","H5057 RLT definition","Applies to sensible ventilation heat transfer");
            Put(id,"Ventilation","Heat Recovery","EtaX","Declared moisture recovery",r.MoistureRecoveryFraction,"-","TYPED_PROVIDER","H5057 RLT definition","Moisture transfer");
            Put(id,"Ventilation","Fans","SupplySfp","Supply SFP",r.SupplySpecificFanPowerWattsPerCubicMetrePerSecond,"W/(m³/s)","TYPED_PROVIDER","H5057 RLT definition","Fan electricity demand");
            Put(id,"Ventilation","Fans","ExtractSfp","Extract SFP",r.ExtractSpecificFanPowerWattsPerCubicMetrePerSecond,"W/(m³/s)","TYPED_PROVIDER","H5057 RLT definition","Fan electricity demand");
            Put(id,"Ventilation","Airflow & Infiltration","MaxAirflow","Design maximum airflow",r.MaximumVolumeFlowCubicMetresPerHour,"m³/h","TYPED_PROVIDER","H5057 RLT definition","Ventilation design airflow");
            Put(id,"Ventilation","Airflow & Infiltration","OperatingHours","Daily RLT operation",r.DailyRltHoursOverride,"h/day","TYPED_PROVIDER","H5057 RLT definition","Declared static schedule; profile-derived hours must be resolved separately");
            Put(id,"Ventilation","Air Treatment","HeatingSupplyLimit","Heating supply-air limit",r.HeatingSupplyTemperatureLimitCelsius,"°C","TYPED_PROVIDER","H5057 RLT definition","Supply air temperature boundary");
            Put(id,"Ventilation","Air Treatment","CoolingSupplyLimit","Cooling supply-air limit",r.CoolingSupplyTemperatureLimitCelsius,"°C","TYPED_PROVIDER","H5057 RLT definition","Supply air temperature boundary");
            }
        }
        foreach(var l in adapter.FinalLightingDefinitions ?? adapter.LightingDefinitions)
        {
            var id=l.H5059.ZoneId.Value;var def=l.H5059;
            Put(id,"Lighting","Equipment","AreaShare","Lighting segment area fraction",def.AreaFraction,"-","TYPED_PROVIDER","H5059 lighting definition","Multiplication of segment-specific power and operation");
            Put(id,"Lighting","Equipment","ConnectedPower","Connected lighting power",def.SpecificConnectedLightingPowerWattsPerSquareMetre,"W/m²","TYPED_PROVIDER","H5059 lighting definition","Electrical power design input");
            Put(id,"Lighting","Equipment","LuminaireEfficiency","Luminaire efficiency",
                IVANCALC.Eaw.Normative.At2025.H5059_1.H5059LightingCatalog.LuminaireEfficiency(def.LuminaireType),"-",
                "NORMATIVE_DERIVED","H5059 Table 2","Determines installed lighting power");
            Put(id,"Lighting","Equipment","LampEfficacy","Lamp efficacy",
                IVANCALC.Eaw.Normative.At2025.H5059_1.H5059LightingCatalog.LampLuminousEfficacy(def.LampType),"lm/W",
                "NORMATIVE_DERIVED","H5059 Table 3","Installed power at target illuminance");
            Put(id,"Lighting","Control","ConstantLightFactor","Constant-light factor",
                IVANCALC.Eaw.Normative.At2025.H5059_1.H5059LightingCatalog.ConstantLightFactor(def.ConstantLightSystem),"-",
                "NORMATIVE_DERIVED","H5059 Table 5","Control factor for lighting operation");
            Put(id,"Lighting","Control","Occupancy","Occupancy control",null,"","TYPED_PROVIDER","H5059 lighting definition","Operating hours and power",def.OccupancyControl.ToString());
            Put(id,"Lighting","Control","Daylight","Constant-light control",null,"","TYPED_PROVIDER","H5059 lighting definition","Lighting demand and daylight controls",def.ConstantLightSystem.ToString());
        }
        var fingerprint=NumericalFingerprint(adapter);
        return new(model.ModelId,fingerprint,EawFingerprint.Of(new{model.ModelId,fingerprint,Values=values}),
            values,SourceId);
    }
}
