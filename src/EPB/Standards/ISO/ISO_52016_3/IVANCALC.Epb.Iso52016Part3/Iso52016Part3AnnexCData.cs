namespace IVANCALC.Epb.Iso52016Part3;

public sealed record Iso52016Part3AnnexCRadiationScenario(string ScenarioId,string ElementFamily,string ControlAbbreviation,string SpaceCategory,double NeThRlKlux,double NeThRhKlux,double NeTvRlKlux,double NeTvRhKlux,double CoThRlKlux,double CoThRhKlux,double CoTvRlKlux,double CoTvRhKlux,string SourcePage);
public sealed record Iso52016Part3AnnexCStatePosition(string TableNumber,string ElementFamily,string SpaceCategory,string ControlMode,string OccupancyCase,int StateNumber,string StateIdentifier,double FractionExtendedByRule,double OccupantCorrectionFraction,int StateExtensionNumber,string ManualUnoccupiedRule,string AutomatedUnoccupiedRule,string SourcePage);
public sealed record Iso52016Part3StateExtension(string ElementFamily,int StateExtensionNumber,string Table18DimensionId,string Description,double? SlatAngleDegrees,string SourceReference);
public sealed record Iso52016Part3AvfRule(string RuleId,string DayMode,string HcMode,string RadMode,string HeatFlowMode,string MainFunction,IReadOnlyList<string> CandidateAvfModes,bool RequiresIso52016Part1AirPathChoice,string SourceTable);

/// <summary>ISO 52016-3:2023 as amended by Amd 1:2025 / ÖNORM A1:2026 normative reference-control data. Annex C in A1 replaces the 2023 Annex C completely.</summary>
public static class Iso52016Part3AdaptiveReferenceData
{
    public const string AmendmentEdition = "ÖNORM EN ISO 52016-3/A1:2026-02-15 / EN ISO 52016-3:2023/A1:2025 / ISO 52016-3:2023/Amd 1:2025";
    public static IReadOnlyList<Iso52016Part3AnnexCRadiationScenario> AnnexC1Scenarios { get; } = new Iso52016Part3AnnexCRadiationScenario[]
    {
        new("XxYy-MAN-RES","*","MAN","residential",37.5d,72.5d,37.5d,72.5d,37.5d,72.5d,22.5d,47.5d,"A1:2026 p.3"),
        new("XxYy-MOT-RES","*","MOT","residential",30.0d,60.0d,30.0d,60.0d,30.0d,60.0d,17.5d,33.0d,"A1:2026 p.3"),
        new("XxYy-AUT-RES","*","AUT","residential",30.0d,60.0d,15.0d,30.0d,15.0d,30.0d,10.0d,15.0d,"A1:2026 p.3"),
        new("XxYy-MAN-OFFHE","*","MAN","office_heating",37.5d,72.5d,37.5d,72.5d,37.5d,72.5d,22.5d,47.5d,"A1:2026 p.3"),
        new("XxYy-MOT-OFFHE","*","MOT","office_heating",30.0d,60.0d,30.0d,60.0d,30.0d,60.0d,17.5d,33.0d,"A1:2026 p.3"),
        new("XxYy-AUT-OFFHE","*","AUT","office_heating",30.0d,60.0d,15.0d,30.0d,15.0d,30.0d,10.0d,15.0d,"A1:2026 p.3"),
        new("XxYy-MOT-OFFHECO","*","MOT","office_heating_cooling",15.0d,30.0d,15.0d,30.0d,10.0d,15.0d,10.0d,15.0d,"A1:2026 p.3"),
        new("XxYy-AUT-OFFHECO","*","AUT","office_heating_cooling",10.0d,15.0d,10.0d,15.0d,10.0d,15.0d,10.0d,15.0d,"A1:2026 p.3"),
    };

    public static IReadOnlyList<Iso52016Part3AnnexCStatePosition> AnnexC2ToC8StatePositions { get; } = BuildStatePositions();
    [Obsolete("Use AnnexC2ToC8StatePositions. A1:2025 replaces Annex C and adds Tables C.6-C.8.")] public static IReadOnlyList<Iso52016Part3AnnexCStatePosition> AnnexC2ToC5StatePositions => AnnexC2ToC8StatePositions;

    public static IReadOnlyList<Iso52016Part3StateExtension> StateExtensions { get; } = new Iso52016Part3StateExtension[]
    {
        new("roller_or_chromogenic",1,"primary","no secondary state variation",null,"A1 Annex C"),
        new("shutter",1,"primary","no secondary state variation",null,"A1 Annex C"),
        new("external_or_integrated_venetian",1,"secondary_option_1","slats open",0.0d,"A1 Annex C"),
        new("external_or_integrated_venetian",2,"secondary_option_1","slats half open",45.0d,"A1 Annex C"),
        new("external_or_integrated_venetian",3,"secondary_option_1","slats closed",80.0d,"A1 Annex C"),
        new("internal_venetian_manual",1,"secondary_option_1","slats open",10.0d,"A1 Annex C"),
        new("internal_venetian_manual",2,"secondary_option_1","slats half open",30.0d,"A1 Annex C"),
        new("internal_venetian_manual",3,"secondary_option_1","slats closed",80.0d,"A1 Annex C"),
    };

    public static IReadOnlyList<Iso52016Part3AvfRule> AvfRules { get; } = new Iso52016Part3AvfRule[]
    {
        new("T34-DA-HE-RL","DA","HE","RL","ANY","warm_up_internal_surface",new[]{"AVF-IE","AVF-II"},true,"Table 34"),
        new("T34-DA-HE-RH","DA","HE","RH","ANY","harvest_solar_heat",new[]{"AVF-EI","AVF-II"},true,"Table 34"),
        new("T34-DA-CO-RL-HFLOUT","DA","CO","RL","HFLOUT","cool_down_cavity",new[]{"AVF-EI","AVF-EE"},true,"Table 34"),
        new("T34-DA-CO-RL-HFLIN","DA","CO","RL","HFLIN","cool_down_internal_surface",new[]{"AVF-IE","AVF-II"},true,"Table 34"),
        new("T34-DA-CO-RH","DA","CO","RH","ANY","reject_solar_heat",new[]{"AVF-IE","AVF-EE"},true,"Table 34"),
        new("T34-NI-HE","NI","HE","ANY","ANY","warm_up_internal_surface",new[]{"AVF-IE","AVF-II"},true,"Table 34"),
        new("T34-NI-CO-HFLOUT","NI","CO","ANY","HFLOUT","cool_down_cavity",new[]{"AVF-EI","AVF-EE"},true,"Table 34"),
        new("T34-NI-CO-HFLIN","NI","CO","ANY","HFLIN","cool_down_internal_surface",new[]{"AVF-IE","AVF-II"},true,"Table 34"),
    };

    private static IReadOnlyList<Iso52016Part3AnnexCStatePosition> BuildStatePositions()
    {
        var rows=new List<Iso52016Part3AnnexCStatePosition>(322);
        var ids=new[]{"DA-HE-TX-RX-GN-LX","DA-HE-TX-RX-GY-LX","DA-NE-TN-RX-GN-LX","DA-NE-TN-RX-GY-LX","DA-NE-TH-RL-GX-LX","DA-NE-TH-RH-GX-LN","DA-NE-TH-RH-GX-LL","DA-NE-TV-RL-GX-LX","DA-NE-TV-RH-GX-LN","DA-NE-TV-RH-GX-LL","DA-CO-TN-RX-GN-LX","DA-CO-TN-RX-GY-LX","DA-CO-TH-RL-GX-LX","DA-CO-TH-RH-GX-LN","DA-CO-TH-RH-GX-LL","DA-CO-TV-RL-GX-LX","DA-CO-TV-RH-GX-LN","DA-CO-TV-RH-GX-LL","NI-HE-TX-RX-GX-LX","NI-NE-Tx-RX-GX-LX","NI-NE-TV-RX-GX-LX","NI-CO-Tx-RX-GX-LX","NI-CO-TV-RX-GX-LX"};
        void Add(string table,string family,string space,string page,(double mf,double mc,int me,double af,double ac,int ae)[] data)
        {
            const string mr="same_position_as_last_occupied_hour";
            var ar=space=="office"?"same_as_OCC_AW_except_no_GY_no_LL_no_occupant_correction":"same_as_occupied_because_no_occupancy_sensor_assumed_without_occupant_correction";
            for(var i=0;i<23;i++){var d=data[i]; rows.Add(new(table,family,space,"manual","occupied_awake",i+1,ids[i],d.mf,d.mc,d.me,mr,ar,page)); rows.Add(new(table,family,space,"automated","occupied_awake",i+1,ids[i],d.af,d.ac,d.ae,mr,ar,page));}
        }
        Add("Table C.2","external_or_integrated_roller_or_chromogenic","residential","A1:2026 p.4-5",new (double,double,int,double,double,int)[]{(0.00d,0.10d,1,0.00d,0.00d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(1.00d,-0.40d,1,1.00d,0.00d,1),(1.00d,-0.40d,1,1.00d,-0.20d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(1.00d,-0.40d,1,1.00d,0.00d,1),(1.00d,-0.40d,1,1.00d,-0.20d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(1.00d,-0.40d,1,1.00d,0.00d,1),(1.00d,-0.40d,1,1.00d,-0.20d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(1.00d,-0.20d,1,1.00d,0.00d,1),(1.00d,-0.20d,1,1.00d,-0.20d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(0.00d,0.10d,1,0.00d,0.00d,1)});
        Add("Table C.3","external_shutter","residential","A1:2026 p.5-6",new (double,double,int,double,double,int)[]{(0.00d,0.10d,1,0.00d,0.00d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(1.00d,-0.40d,1,1.00d,0.00d,1),(1.00d,-0.40d,1,1.00d,-0.20d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(1.00d,-0.40d,1,1.00d,0.00d,1),(1.00d,-0.40d,1,1.00d,-0.20d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(1.00d,-0.40d,1,1.00d,0.00d,1),(1.00d,-0.40d,1,1.00d,-0.20d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(1.00d,-0.20d,1,1.00d,0.00d,1),(1.00d,-0.20d,1,1.00d,-0.20d,1),(1.00d,0.00d,1,1.00d,0.00d,1),(1.00d,0.00d,1,1.00d,0.00d,1),(1.00d,0.00d,1,0.50d,0.00d,1),(1.00d,0.00d,1,1.00d,0.00d,1),(0.50d,0.00d,1,0.50d,0.00d,1)});
        Add("Table C.4","external_or_integrated_venetian","residential","A1:2026 p.7",new (double,double,int,double,double,int)[]{(0.00d,0.10d,1,0.00d,0.00d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(1.00d,-0.40d,2,1.00d,0.00d,2),(1.00d,-0.40d,2,1.00d,0.00d,2),(0.00d,0.10d,1,0.00d,0.00d,1),(1.00d,-0.40d,2,1.00d,0.00d,3),(1.00d,-0.40d,2,1.00d,-0.20d,2),(0.00d,0.10d,1,0.00d,0.00d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(1.00d,-0.40d,1,0.00d,0.00d,1),(1.00d,-0.40d,2,1.00d,0.00d,3),(1.00d,-0.40d,2,1.00d,-0.20d,2),(1.00d,-0.40d,1,0.00d,0.00d,1),(1.00d,-0.20d,3,1.00d,0.00d,3),(1.00d,-0.20d,3,1.00d,-0.20d,2),(0.00d,0.10d,3,1.00d,0.00d,3),(0.00d,0.10d,3,1.00d,0.00d,3),(0.00d,0.10d,3,0.50d,0.00d,1),(0.00d,0.10d,3,1.00d,0.00d,3),(0.00d,0.10d,2,0.00d,0.00d,1)});
        Add("Table C.5","internal_roller_or_chromogenic","residential","A1:2026 p.8",new (double,double,int,double,double,int)[]{(0.00d,0.10d,1,0.00d,0.00d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(1.00d,-0.40d,1,1.00d,0.00d,1),(1.00d,-0.40d,1,1.00d,-0.20d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(1.00d,-0.40d,1,1.00d,0.00d,1),(1.00d,-0.40d,1,1.00d,-0.20d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(1.00d,-0.40d,1,1.00d,0.00d,1),(1.00d,-0.40d,1,1.00d,-0.20d,1),(0.00d,0.10d,1,0.00d,0.00d,1),(1.00d,-0.20d,1,1.00d,0.00d,1),(1.00d,-0.20d,1,1.00d,-0.20d,1),(1.00d,-0.20d,1,0.00d,0.00d,1),(1.00d,-0.20d,1,0.00d,0.00d,1),(1.00d,-0.20d,1,0.00d,0.00d,1),(1.00d,-0.20d,1,0.00d,0.00d,1),(1.00d,-0.20d,1,0.00d,0.00d,1)});
        Add("Table C.6","internal_venetian","residential","A1:2026 p.9",new (double,double,int,double,double,int)[]{(1.00d,-0.20d,1,0.00d,0.00d,1),(1.00d,-0.20d,1,0.00d,0.00d,1),(1.00d,-0.20d,1,0.00d,0.00d,1),(1.00d,-0.20d,1,0.00d,0.00d,1),(1.00d,-0.20d,1,0.00d,0.00d,1),(1.00d,-0.20d,2,1.00d,0.00d,2),(1.00d,-0.20d,2,1.00d,0.00d,2),(1.00d,-0.20d,1,0.00d,0.00d,1),(1.00d,-0.20d,2,1.00d,0.00d,3),(1.00d,-0.20d,2,1.00d,-0.20d,2),(1.00d,-0.20d,1,0.00d,0.00d,1),(1.00d,-0.20d,1,0.00d,0.00d,1),(1.00d,-0.20d,1,1.00d,0.00d,1),(1.00d,-0.20d,2,1.00d,0.00d,3),(1.00d,-0.20d,2,1.00d,-0.20d,2),(1.00d,-0.20d,1,1.00d,0.00d,1),(1.00d,-0.20d,3,1.00d,0.00d,3),(1.00d,-0.20d,3,1.00d,-0.20d,2),(1.00d,-0.20d,3,1.00d,0.00d,3),(1.00d,-0.20d,3,1.00d,0.00d,3),(1.00d,-0.20d,3,0.50d,0.00d,1),(1.00d,-0.20d,3,1.00d,0.00d,3),(1.00d,-0.20d,2,1.00d,0.00d,1)});
        Add("Table C.7","roller_or_chromogenic_or_external_shutter","office","A1:2026 p.10",new (double,double,int,double,double,int)[]{(0.00d,0.20d,1,0.00d,0.00d,1),(1.00d,-0.50d,1,1.00d,-0.40d,1),(0.00d,0.20d,1,0.00d,0.00d,1),(1.00d,-0.50d,1,1.00d,-0.40d,1),(0.00d,0.20d,1,0.00d,0.00d,1),(1.00d,-0.50d,1,1.00d,0.00d,1),(1.00d,-0.50d,1,1.00d,-0.40d,1),(0.00d,0.20d,1,0.00d,0.00d,1),(1.00d,-0.50d,1,1.00d,0.00d,1),(1.00d,-0.50d,1,1.00d,-0.40d,1),(0.00d,0.20d,1,0.00d,0.00d,1),(1.00d,-0.50d,1,1.00d,-0.40d,1),(0.00d,0.20d,1,0.00d,0.00d,1),(1.00d,-0.50d,1,1.00d,0.00d,1),(1.00d,-0.50d,1,1.00d,-0.40d,1),(0.00d,0.20d,1,0.00d,0.00d,1),(1.00d,-0.50d,1,1.00d,0.00d,1),(1.00d,-0.50d,1,1.00d,-0.40d,1),(1.00d,-0.50d,1,1.00d,0.00d,1),(1.00d,-0.50d,1,1.00d,0.00d,1),(1.00d,-0.50d,1,1.00d,0.00d,1),(1.00d,-0.50d,1,1.00d,0.00d,1),(1.00d,-0.50d,1,1.00d,0.00d,1)});
        Add("Table C.8","venetian","office","A1:2026 p.11",new (double,double,int,double,double,int)[]{(0.00d,0.20d,3,1.00d,0.00d,1),(1.00d,-0.50d,2,1.00d,0.00d,2),(0.00d,0.20d,3,1.00d,0.00d,1),(1.00d,-0.50d,2,1.00d,0.00d,2),(0.00d,0.20d,3,1.00d,0.00d,1),(1.00d,-0.50d,3,1.00d,0.00d,3),(1.00d,-0.50d,3,1.00d,0.00d,2),(0.00d,0.20d,3,1.00d,0.00d,1),(1.00d,-0.50d,3,1.00d,0.00d,3),(1.00d,-0.50d,3,1.00d,0.00d,2),(0.00d,0.20d,3,1.00d,0.00d,1),(1.00d,-0.50d,2,1.00d,0.00d,2),(0.00d,0.20d,3,1.00d,0.00d,1),(1.00d,-0.50d,3,1.00d,0.00d,3),(1.00d,-0.50d,3,1.00d,0.00d,2),(0.00d,0.20d,3,1.00d,0.00d,1),(1.00d,-0.50d,3,1.00d,0.00d,3),(1.00d,-0.50d,3,1.00d,0.00d,2),(1.00d,-0.50d,3,1.00d,0.00d,3),(1.00d,-0.50d,3,1.00d,0.00d,3),(1.00d,-0.50d,3,1.00d,0.00d,3),(1.00d,-0.50d,3,1.00d,0.00d,3),(1.00d,-0.50d,3,1.00d,0.00d,3)});
        if(rows.Count!=322)throw new InvalidOperationException($"A1 Annex C state census expected 322 rows, got {rows.Count}."); return rows;
    }

    public static Iso52016Part3AnnexCRadiationScenario MaterializeRadiationScenario(string scenarioId)
    {
        if(string.IsNullOrWhiteSpace(scenarioId))throw new ArgumentException("ScenarioId required."); var p=scenarioId.Split('-'); if(p.Length!=3)throw new FormatException($"A1 Annex C scenario id must be <element>-<control>-<space>; got {scenarioId}.");
        var family=ElementFamilyFromScenarioPrefix(p[0]); var space=p[2] switch{"RES"=>"residential","OFFHE"=>"office_heating","OFFHECO"=>"office_heating_cooling",_=>throw new KeyNotFoundException($"Unsupported A1 space code {p[2]}.")};
        var pattern=$"XxYy-{p[1]}-{p[2]}"; var r=AnnexC1Scenarios.SingleOrDefault(x=>x.ScenarioId==pattern)??throw new KeyNotFoundException($"No A1 Table C.1 reference scenario pattern {pattern}.");
        return r with{ScenarioId=scenarioId,ElementFamily=family};
    }
    public static string ElementFamilyFromScenarioPrefix(string prefix)=>prefix switch{
        "ExRoChr"=>"external_or_integrated_roller_or_chromogenic","InRoChr"=>"internal_roller_or_chromogenic","ExShu"=>"external_shutter","ExVen"=>"external_or_integrated_venetian","InVen"=>"internal_venetian",_=>throw new KeyNotFoundException($"Unsupported A1 Annex C element prefix {prefix}.")};
    public static string CanonicalSpaceCategory(string scenarioSpace)=>scenarioSpace=="residential"?"residential":scenarioSpace.StartsWith("office",StringComparison.Ordinal)?"office":throw new KeyNotFoundException($"Unsupported space {scenarioSpace}.");
    public static string ResolveStateTable(string elementFamily,string spaceCategory)
    {
        if(spaceCategory=="residential") return elementFamily switch{"external_or_integrated_roller_or_chromogenic"=>"Table C.2","external_shutter"=>"Table C.3","external_or_integrated_venetian"=>"Table C.4","internal_roller_or_chromogenic"=>"Table C.5","internal_venetian"=>"Table C.6",_=>throw new KeyNotFoundException($"No residential A1 Annex C table for {elementFamily}.")};
        if(spaceCategory=="office") return elementFamily switch{"external_or_integrated_roller_or_chromogenic" or "internal_roller_or_chromogenic" or "external_shutter"=>"Table C.7","external_or_integrated_venetian" or "internal_venetian"=>"Table C.8",_=>throw new KeyNotFoundException($"No office A1 Annex C table for {elementFamily}.")};
        throw new KeyNotFoundException($"No A1 Annex C table for space {spaceCategory}.");
    }
    public static Iso52016Part3AnnexCStatePosition GetStatePosition(string tableNumber,string controlMode,int stateNumber){var rows=AnnexC2ToC8StatePositions.Where(x=>x.TableNumber==tableNumber&&x.ControlMode==controlMode&&x.StateNumber==stateNumber).ToArray(); return rows.Length==1?rows[0]:throw new KeyNotFoundException($"Expected exactly one A1 Annex C state row for {tableNumber}/{controlMode}/{stateNumber}; found {rows.Length}.");}
    public static double GetRadiationThresholdKlux(string scenarioId,string hcMode,string tintMode,string radMode)
    {var row=MaterializeRadiationScenario(scenarioId); return (hcMode.ToUpperInvariant(),tintMode.ToUpperInvariant(),radMode.ToUpperInvariant()) switch{("NE","TH","RL")=>row.NeThRlKlux,("NE","TH","RH")=>row.NeThRhKlux,("NE","TV","RL")=>row.NeTvRlKlux,("NE","TV","RH")=>row.NeTvRhKlux,("CO","TH","RL")=>row.CoThRlKlux,("CO","TH","RH")=>row.CoThRhKlux,("CO","TV","RL")=>row.CoTvRlKlux,("CO","TV","RH")=>row.CoTvRhKlux,_=>throw new ArgumentOutOfRangeException(nameof(hcMode),"A1 Table C.1 supports HC=NE/CO, TINT=TH/TV and RAD=RL/RH.")};}
    public static Iso52016Part3AvfRule LookupAvfRule(string dayMode,string hcMode,string radMode,string heatFlowMode){static bool M(string p,string v)=>p=="ANY"||p==v;var rows=AvfRules.Where(x=>M(x.DayMode,dayMode)&&M(x.HcMode,hcMode)&&M(x.RadMode,radMode)&&M(x.HeatFlowMode,heatFlowMode)).ToArray();return rows.Length==1?rows[0]:throw new KeyNotFoundException($"Expected one Table 34 AVF rule for {dayMode}/{hcMode}/{radMode}/{heatFlowMode}; found {rows.Length}.");}
}
