namespace IVANCALC.Epb.Iso52016Part3;

/// <summary>Typed Table 7 row: pre-calculated properties of one simplified adaptive-element state.</summary>
public sealed record Iso52016Part3Table7SimplifiedStateInput(
    string StateId,
    double ThermalTransmittanceWattsPerSquareMetreKelvin,
    double TotalSolarEnergyTransmittance,
    double DaylightTransmittance,
    string Provenance)
{
    public Iso52016Part3State Materialize()
    {
        var state=new Iso52016Part3State(StateId,ThermalTransmittanceWattsPerSquareMetreKelvin,TotalSolarEnergyTransmittance,DaylightTransmittance,Provenance);
        state.Validate(); return state;
    }
}

/// <summary>One conductance connection in the detailed Table 8 node model.</summary>
public sealed record Iso52016Part3DetailedNodeConductance(int FromNode,int ToNode,double ConductanceWattsPerSquareMetreKelvin)
{
    public void Validate(int nodeCount)
    {
        if(FromNode<1||FromNode>nodeCount||ToNode<1||ToNode>nodeCount||FromNode==ToNode)throw new ArgumentOutOfRangeException(nameof(FromNode));
        Positive(ConductanceWattsPerSquareMetreKelvin,nameof(ConductanceWattsPerSquareMetreKelvin));
    }
    private static void Positive(double x,string n){if(!(x>0)||!double.IsFinite(x))throw new ArgumentOutOfRangeException(n);}
}

/// <summary>Typed Table 8 component/state input. It is materialized and validated, but Clause 6.5.2 zone-matrix coupling remains deliberately fail-closed.</summary>
public sealed record Iso52016Part3Table8DetailedStateInput(
    string StateId,
    int NumberOfNodes,
    double InternalConvectiveCoefficientWattsPerSquareMetreKelvin,
    double InternalRadiativeCoefficientWattsPerSquareMetreKelvin,
    IReadOnlyList<Iso52016Part3DetailedNodeConductance> NodeConductances,
    double ExternalConvectiveCoefficientWattsPerSquareMetreKelvin,
    double ExternalRadiativeCoefficientWattsPerSquareMetreKelvin,
    IReadOnlyList<double> EffectiveSolarAbsorptanceByNode,
    double DirectSolarTransmittance,
    double DaylightTransmittance,
    IReadOnlyDictionary<string,double>? ExtraComponentData=null)
{
    public void Validate()
    {
        if(string.IsNullOrWhiteSpace(StateId))throw new ArgumentException("StateId required.");
        if(NumberOfNodes<2||NumberOfNodes>10)throw new ArgumentOutOfRangeException(nameof(NumberOfNodes));
        NonNeg(InternalConvectiveCoefficientWattsPerSquareMetreKelvin,nameof(InternalConvectiveCoefficientWattsPerSquareMetreKelvin));
        NonNeg(InternalRadiativeCoefficientWattsPerSquareMetreKelvin,nameof(InternalRadiativeCoefficientWattsPerSquareMetreKelvin));
        NonNeg(ExternalConvectiveCoefficientWattsPerSquareMetreKelvin,nameof(ExternalConvectiveCoefficientWattsPerSquareMetreKelvin));
        NonNeg(ExternalRadiativeCoefficientWattsPerSquareMetreKelvin,nameof(ExternalRadiativeCoefficientWattsPerSquareMetreKelvin));
        if(NodeConductances is null||NodeConductances.Count==0)throw new ArgumentException("At least one Table 8 node conductance is required.");
        foreach(var c in NodeConductances)c.Validate(NumberOfNodes);
        if(EffectiveSolarAbsorptanceByNode is null||EffectiveSolarAbsorptanceByNode.Count!=NumberOfNodes)throw new ArgumentException("Table 8 requires one effective solar absorptance per node.");
        foreach(var x in EffectiveSolarAbsorptanceByNode)Fraction(x,nameof(EffectiveSolarAbsorptanceByNode));
        Fraction(DirectSolarTransmittance,nameof(DirectSolarTransmittance)); Fraction(DaylightTransmittance,nameof(DaylightTransmittance));
        if(ExtraComponentData is not null)foreach(var x in ExtraComponentData.Values)if(!double.IsFinite(x))throw new ArgumentOutOfRangeException(nameof(ExtraComponentData));
    }
    private static void NonNeg(double x,string n){if(x<0||!double.IsFinite(x))throw new ArgumentOutOfRangeException(n);}
    private static void Fraction(double x,string n){if(x<0||x>1||!double.IsFinite(x))throw new ArgumentOutOfRangeException(n);}
}

public sealed record Iso52016Part3NaturalVentOpening(string Skin,string Location,double AreaSquareMetres)
{
    public void Validate(){if(string.IsNullOrWhiteSpace(Skin)||string.IsNullOrWhiteSpace(Location))throw new ArgumentException("Skin and location are required.");if(!(AreaSquareMetres>0)||!double.IsFinite(AreaSquareMetres))throw new ArgumentOutOfRangeException(nameof(AreaSquareMetres));}
}

/// <summary>Typed Table 9 ventilation-related input. Natural-opening data remain inputs to the external detailed airflow/property owner; no airflow correlation is invented here.</summary>
public sealed record Iso52016Part3Table9VentilationStateInput(
    string StateId,
    IReadOnlyList<Iso52016Part3NaturalVentOpening>? NaturalVentOpenings,
    double? MechanicalAirFlowRateCubicMetresPerSecond)
{
    public void Validate()
    {
        if(string.IsNullOrWhiteSpace(StateId))throw new ArgumentException("StateId required.");
        if(NaturalVentOpenings is not null)foreach(var x in NaturalVentOpenings)x.Validate();
        if(MechanicalAirFlowRateCubicMetresPerSecond is { } q && (q<0||!double.IsFinite(q)))throw new ArgumentOutOfRangeException(nameof(MechanicalAirFlowRateCubicMetresPerSecond));
        if((NaturalVentOpenings is null||NaturalVentOpenings.Count==0)&&MechanicalAirFlowRateCubicMetresPerSecond is null)throw new ArgumentException("Table 9 ventilation state requires natural opening data and/or a mechanical air-flow rate.");
    }
}

public sealed record Iso52016Part3Table10VentilationMode(string Identifier,string Name,string AirFlowDirection);
public sealed record Iso52016Part3Table11VentilationType(string Identifier,string Name,bool RequiresExternalDetailedAirflowPropertyOwner);
public sealed record Iso52016Part3Table12ControlType(string Identifier,Iso52016Part3ControlType ControlType,string Name,bool HasIsoReferenceScenario);
public sealed record Iso52016Part3Table13StateDefinition(int StateNumber,string Description,IReadOnlyDictionary<string,int>? SubstateNumbers=null,IReadOnlyDictionary<string,string>? SubstateDescriptions=null)
{
    public void Validate(){if(StateNumber<1)throw new ArgumentOutOfRangeException(nameof(StateNumber));if(string.IsNullOrWhiteSpace(Description))throw new ArgumentException("State description required.");}
}
public sealed record Iso52016Part3Table14Sensor(string Category,string Variable,string Symbol,string Unit,string SourceKind,string Comment);
public sealed record Iso52016Part3Table15MethodSelection(string Mode,string AssumedMethod,string ModelledMethod,string? Comment=null)
{
    public void Validate(){if(string.IsNullOrWhiteSpace(Mode)||string.IsNullOrWhiteSpace(AssumedMethod)||string.IsNullOrWhiteSpace(ModelledMethod))throw new ArgumentException("Table 15 mode and methods are required.");}
}
public sealed record Iso52016Part3Table16ControlInput(
    double? InternalOperativeTemperatureCelsius=null,
    IReadOnlyDictionary<int,double>? EnvironmentalConditionByState=null,
    double? HysteresisParameter=null,
    double? OccupantHeadHeightMetres=null,
    double? OccupantLateralPositionMetres=null,
    double? OccupantDistanceMetres=null)
{
    public void Validate()
    {
        if(InternalOperativeTemperatureCelsius is { } t && (!double.IsFinite(t)||t<0||t>50))throw new ArgumentOutOfRangeException(nameof(InternalOperativeTemperatureCelsius));
        if(EnvironmentalConditionByState is not null)foreach(var (k,v) in EnvironmentalConditionByState){if(k<1||!double.IsFinite(v))throw new ArgumentOutOfRangeException(nameof(EnvironmentalConditionByState));}
        if(HysteresisParameter is { } h && (h<0||!double.IsFinite(h)))throw new ArgumentOutOfRangeException(nameof(HysteresisParameter));
        Position(OccupantHeadHeightMetres,nameof(OccupantHeadHeightMetres));Position(OccupantLateralPositionMetres,nameof(OccupantLateralPositionMetres));Position(OccupantDistanceMetres,nameof(OccupantDistanceMetres));
    }
    private static void Position(double? x,string n){if(x is { } v&&(v<0||v>10||!double.IsFinite(v)))throw new ArgumentOutOfRangeException(n);}
}
public sealed record Iso52016Part3Table17ClimateInput(double WindVelocityMetresPerSecond,double WindDirectionDegrees,double CloudinessOkta)
{
    public void Validate(){if(WindVelocityMetresPerSecond<0||WindVelocityMetresPerSecond>50||!double.IsFinite(WindVelocityMetresPerSecond))throw new ArgumentOutOfRangeException(nameof(WindVelocityMetresPerSecond));if(WindDirectionDegrees<0||WindDirectionDegrees>360||!double.IsFinite(WindDirectionDegrees))throw new ArgumentOutOfRangeException(nameof(WindDirectionDegrees));if(CloudinessOkta<0||CloudinessOkta>1||!double.IsFinite(CloudinessOkta))throw new ArgumentOutOfRangeException(nameof(CloudinessOkta));}
}
public sealed record Iso52016Part3Table18StateDimension(string DimensionId,string Label,string Description,string CombinationRole);

public sealed record Iso52016Part3MaterializedInput(
    IReadOnlyList<Iso52016Part3State> SimplifiedStates,
    IReadOnlyList<Iso52016Part3Table8DetailedStateInput> DetailedStates,
    IReadOnlyList<Iso52016Part3Table9VentilationStateInput> VentilationStates,
    Iso52016Part3Table11VentilationType? VentilationType,
    Iso52016Part3Table12ControlType ControlType,
    IReadOnlyList<Iso52016Part3Table13StateDefinition> StateDefinitions,
    IReadOnlyList<Iso52016Part3Table14Sensor> Sensors,
    IReadOnlyList<Iso52016Part3Table15MethodSelection> Methods,
    Iso52016Part3Table16ControlInput? ControlInput,
    IReadOnlyList<Iso52016Part3Table17ClimateInput> Climate,
    IReadOnlyList<Iso52016Part3Table18StateDimension> StateDimensions);

/// <summary>Native, typed materialization surface for ISO 52016-3 Tables 7-18. It owns schema/selection semantics, not external M2-8 or detailed AVF physics.</summary>
public static class Iso52016Part3Tables7To18
{
    public static IReadOnlyList<Iso52016Part3Table10VentilationMode> VentilationModes { get; }=new[]{
        new Iso52016Part3Table10VentilationMode("AVF_BUF","Buffer mode","no_cavity_ventilation"),
        new("AVF_IE","Exhaust mode","internal_to_external"),new("AVF_EI","Supply mode","external_to_internal"),new("AVF_II","Internal circulation","internal_to_internal"),new("AVF_EE","External circulation","external_to_external")};
    public static IReadOnlyList<Iso52016Part3Table11VentilationType> VentilationTypes { get; }=new[]{
        new Iso52016Part3Table11VentilationType("AVF_NAT","Natural ventilation",true),new("AVF_HYB","Hybrid ventilation",true),new("AVF_MECH","Mechanical ventilation",false)};
    public static IReadOnlyList<Iso52016Part3Table12ControlType> ControlTypes { get; }=new[]{
        new Iso52016Part3Table12ControlType("CNTRL_PAS",Iso52016Part3ControlType.Passive,"Environmentally activated control",true),
        new("CNTRL_MAN",Iso52016Part3ControlType.Manual,"Manual operation with manual control",true),new("CNTRL_MOT",Iso52016Part3ControlType.Motorized,"Motorized operation with manual control",true),new("CNTRL_AUTO",Iso52016Part3ControlType.Automatic,"Automated control",true),new("CNTRL_INTEGR",Iso52016Part3ControlType.Integrated,"Integrated control",false)};
    public static IReadOnlyList<Iso52016Part3Table14Sensor> Sensors { get; }=new[]{
        new Iso52016Part3Table14Sensor("external","External solar irradiance on adaptive building envelope element","Isol;w","W/m2","climatic_input_data","Total hemispherical, incident on the adaptive building envelope element (A1 corrected wording)."),
        new("external","External global horizontal solar irradiance","Isol;hor","W/m2","climatic_input_data","Part of climatic input data."),
        new("external","External global illuminance on adaptive building envelope element","EV;e;w","lx","calculated_from_irradiance","Calculated from irradiance on the adaptive element."),
        new("external","External global horizontal illuminance","EV;e;hor","lx","calculated_from_irradiance","Calculated from irradiance."),
        new("external","External outdoor air temperature","θe;a","°C","climatic_input_data","Part of climatic input data."),
        new("external","Cloudiness of the sky","okta","okta","climatic_input_data","Part of climatic input data."),
        new("external","Wind speed at location","uwind","m/s","climatic_input_data","Part of climatic input data."),
        new("internal","Indoor air temperature","θint;a","°C","calculated_iso52016_1","Calculated."),new("internal","Internal operative temperature","θint;op","°C","calculated_iso52016_1","Calculated."),
        new("internal","Temperature set-point for heating","θint;set;H","°C","input_data","Part of input data."),new("internal","Temperature set-point for cooling","θint;set;C","°C","input_data","Part of input data."),
        new("internal","Sensible hourly heating load","ΦH;ld","W","calculated_iso52016_1","Calculated."),new("internal","Sensible hourly cooling load","ΦC;ld","W","calculated_iso52016_1","Calculated."),
        new("internal","Occupancy","Oc","-","input_data","Part of input data."),new("internal","Internal horizontal daylight illuminance on work plane","EV;int,wp","lx","special_calculation","Special calculation."),new("internal","Internal daylight illuminance behind adaptive building envelope element","EV;int;w","lx","special_calculation","Special calculation."),new("internal","Other technology-specific building parameter","technology_specific","varies","technology_specific_calculated","Technology-specific calculated parameter.")};
    public static IReadOnlyList<Iso52016Part3Table18StateDimension> StateDimensions { get; }=new[]{
        new Iso52016Part3Table18StateDimension("primary","Primary","Covering the transparent area or not","base_dimension"),
        new("secondary_option_1","Secondary, option 1","Change of properties, e.g. slat position of venetian blinds","optional_property_dimension"),
        new("secondary_option_2","Secondary, option 2","A secondary solar-shading component covering the transparent area or not","optional_covering_dimension"),
        new("tertiary","Tertiary","Combination of primary, secondary option 2 and secondary option 1","combined_dimension")};

    public static Iso52016Part3MaterializedInput Materialize(
        IEnumerable<Iso52016Part3Table7SimplifiedStateInput>? table7,
        IEnumerable<Iso52016Part3Table8DetailedStateInput>? table8,
        IEnumerable<Iso52016Part3Table9VentilationStateInput>? table9,
        string? table11VentilationTypeIdentifier,
        string table12ControlIdentifier,
        IEnumerable<Iso52016Part3Table13StateDefinition> table13,
        IEnumerable<string> table14SensorSymbols,
        IEnumerable<Iso52016Part3Table15MethodSelection> table15,
        Iso52016Part3Table16ControlInput? table16,
        IEnumerable<Iso52016Part3Table17ClimateInput>? table17,
        IEnumerable<string>? table18DimensionIds=null)
    {
        var simplified=(table7??Array.Empty<Iso52016Part3Table7SimplifiedStateInput>()).Select(x=>x.Materialize()).ToArray();
        var detailed=(table8??Array.Empty<Iso52016Part3Table8DetailedStateInput>()).ToArray();foreach(var x in detailed)x.Validate();
        var ventilation=(table9??Array.Empty<Iso52016Part3Table9VentilationStateInput>()).ToArray();foreach(var x in ventilation)x.Validate();
        var ventType=string.IsNullOrWhiteSpace(table11VentilationTypeIdentifier)?null:VentilationTypes.SingleOrDefault(x=>x.Identifier==table11VentilationTypeIdentifier)??throw new KeyNotFoundException($"Unknown Table 11 ventilation type '{table11VentilationTypeIdentifier}'.");
        var control=ControlTypes.SingleOrDefault(x=>x.Identifier==table12ControlIdentifier)??throw new KeyNotFoundException($"Unknown Table 12 control type '{table12ControlIdentifier}'.");
        var states=(table13??throw new ArgumentNullException(nameof(table13))).ToArray();if(states.Length==0)throw new ArgumentException("Table 13 requires at least one state.");foreach(var x in states)x.Validate();if(states.Select(x=>x.StateNumber).Distinct().Count()!=states.Length)throw new ArgumentException("Duplicate Table 13 state number.");
        var sensorIds=(table14SensorSymbols??throw new ArgumentNullException(nameof(table14SensorSymbols))).ToArray();var sensors=sensorIds.Select(id=>Sensors.SingleOrDefault(x=>x.Symbol==id)??throw new KeyNotFoundException($"Unknown Table 14 sensor symbol '{id}'.")).ToArray();
        var methods=(table15??throw new ArgumentNullException(nameof(table15))).ToArray();foreach(var x in methods)x.Validate();
        table16?.Validate();
        var climate=(table17??Array.Empty<Iso52016Part3Table17ClimateInput>()).ToArray();foreach(var x in climate)x.Validate();
        var dimensions=(table18DimensionIds??new[]{"primary"}).Select(id=>StateDimensions.SingleOrDefault(x=>x.DimensionId==id)??throw new KeyNotFoundException($"Unknown Table 18 dimension '{id}'.")).ToArray();
        if(detailed.Length>0&&simplified.Length>0)throw new InvalidOperationException("Tables 7 and 8 represent alternative simplified/detailed adaptive-element routes and cannot both own the same materialized model.");
        if(ventType is not null&&ventilation.Length==0)throw new InvalidOperationException("An AVF Table 11 ventilation type requires Table 9 ventilation-state input.");
        return new(simplified,detailed,ventilation,ventType,control,states,sensors,methods,table16,climate,dimensions);
    }
}
