using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.Core.Occupancy;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso13370;
using IVANCALC.Epb.Iso52010;
using IVANCALC.Epb.Iso52016;
using System.Globalization;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>Unified climate authoring entry point: AT normative comparison pair or native hourly EPW.</summary>
public sealed class ClimateComponent : GH_Component
{
    private static readonly At2025ClimateDataRepository Repository = new();
    private static readonly At2025ClimateResultFactory Factory = new(Repository);

    private static readonly EawDynamicInputSpec ModeInput = new("Mode", "Mode", "AT_NORMATIVE or HOURLY_EPW.", GH_ParamAccess.item, EawDynamicInputKind.Text);
    private static readonly EawDynamicInputSpec PlaceInput = new("Place", "Place", "Austrian place name for AT normative site climate. Exact KGNR may be used instead. Misspelled names return nearest suggestions; they are never silently substituted.", GH_ParamAccess.item, EawDynamicInputKind.Text);
    private static readonly EawDynamicInputSpec KgnrInput = new("Cadastral Community", "KGNR", "Optional exact cadastral-community number for AT normative site climate.", GH_ParamAccess.item, EawDynamicInputKind.Integer);
    private static readonly EawDynamicInputSpec ElevationInput = new("Elevation", "z", "Project elevation [m] for AT normative site climate. If omitted, the cadastral elevation-range midpoint is used and reported.", GH_ParamAccess.item, EawDynamicInputKind.Number);
    private static readonly EawDynamicInputSpec DesignTemperatureInput = new("Design outdoor temperature", "NAT", "Optional declared site design outdoor temperature [°C]. Empty uses the AT location catalogue. Changes only site design sizing temperature, not reference climate or monthly weather. Currently qualified for the single-zone NWG monthly air-service and declared local instantaneous gas routes.", GH_ParamAccess.item, EawDynamicInputKind.Number);
    private static readonly EawDynamicInputSpec EpwInput = new("EPW", "EPW", "EPW path. This is the only climate-data input in HOURLY_EPW mode.", GH_ParamAccess.item, EawDynamicInputKind.Text);

    public ClimateComponent() : base(
        "Climate", "Climate",
        "Unified climate authoring. AT_NORMATIVE retains the mandatory Austrian Reference+Site monthly pair; HOURLY_EPW retains native EPW chronology. The input schema is physically mode-dependent in Rhino/Grasshopper: AT has no EPW port and EPW has no normative-location ports.",
        "EAW", "01 Climate") { }

    public override Guid ComponentGuid => new("BE688981-4603-5603-8820-1709FBDEEAFE");
    public override GH_Exposure Exposure => GH_Exposure.primary;

    public static IReadOnlyList<string> InputNamesForMode(string? mode) => DesiredInputs(CanonicalMode(mode)).Select(x => x.Name).ToArray();

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        Add(p, ModeInput);
        Add(p, PlaceInput);
        Add(p, KgnrInput);
        Add(p, ElevationInput);
#if GRASSHOPPER_STUBS
        // The stub API cannot mutate the parameter server. Register the union only for deterministic
        // unit testing; native Grasshopper uses the physically dynamic schema above.
        Add(p, EpwInput);
#endif
        Add(p, DesignTemperatureInput);
    }

    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        ScheduleModeControl(document);
        ScheduleModeSpecificControls(document, "AT_NORMATIVE");
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Climate", "Climate", "Unified climate context. AT normative contains both Reference and Site datasets; hourly contains the native EPW dataset.", GH_ParamAccess.item);
        p.AddTextParameter("Report", "Report", "Climate mode, temporal resolution, physical site/source, native count and provenance.", GH_ParamAccess.item);
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        var mode = CanonicalMode(EawDataAccess.Text(da, DynamicInputs.IndexOf(this, "Mode"), "AT_NORMATIVE"));
        if (!DynamicInputs.Ensure(this, DesiredInputs(mode), d => ScheduleModeSpecificControls(d, mode))) return;

        EawClimateContextDefinition result;
        if (mode == "AT_NORMATIVE")
        {
            var place = Text(da, "Place", string.Empty).Trim();
            var kgnr = Integer(da, "Cadastral Community", 0);
            var elevationOverride = NullableNumber(da, "Elevation");
            var (record, elevation, locationDiagnostics) = ResolveAtLocation(place, kgnr, elevationOverride);

            var reference = Factory.CreateReferenceClimate();
            var site = Factory.CreateSiteClimate(record.CadastralCommunityNumber, elevation);
            var coreLocation = new ClimateLocation(
                record.Name,
                null,
                elevation,
                ParseClimateRegion(record.ClimateRegionCode),
                record.CadastralCommunityNumber);
            var declaredNat=NullableNumber(da,"Design outdoor temperature");
            const string natSource="Declared project design outdoor temperature (Climate component)";
            if(declaredNat is double nat)
                site=new IVANCALC.Eaw.Orchestration.EawSiteDesignTemperature(nat,record.CadastralCommunityNumber,elevation,natSource).Apply(site);
            var diagnostics = new List<string>(locationDiagnostics)
            {
                "AT normative mode resolves REFERENCE and SITE together; both datasets are retained for the mandatory comparison path.",
                "Native normative temporal resolution: monthly (12 values).",
                "Reference/Site are datasets inside one normative context, not mutually exclusive calculation modes."
            };
            if(declaredNat.HasValue)diagnostics.Add($"Explicit site design temperature {declaredNat.Value:R} °C; reference climate and monthly weather unchanged.");
            result = new EawClimateContextDefinition(
                EawClimateModeKind.AtNormative,
                EawClimateTemporalResolution.Monthly,
                reference,
                site,
                null,
                coreLocation,
                record.CadastralCommunityNumber,
                elevation,
                "AT2025_B8110_5_REFERENCE+SITE",
                diagnostics){DeclaredSiteDesignTemperatureCelsius=declaredNat,DeclaredSiteDesignTemperatureSource=declaredNat.HasValue?natSource:null};
        }
        else
        {
            var path = Text(da, "EPW", string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("HOURLY_EPW mode requires EPW path.");
            var ds = new Iso52010EpwProvider().Load(path);
            result = new EawClimateContextDefinition(
                EawClimateModeKind.HourlyEpw,
                EawClimateTemporalResolution.Hourly,
                null,
                null,
                ds,
                null,
                null,
                null,
                "EPW_EXTERNAL",
                new[]
                {
                    "Native EPW chronology preserved. Monthly and annual views are derived downstream on request without replacing the hourly source chronology.",
                    "Location/time-zone/elevation are read from the EPW header; AT place/KGNR/elevation inputs do not exist in this mode."
                });
        }

        da.SetData(0, result);
        var siteText = result.Mode == EawClimateModeKind.AtNormative
            ? $"{result.Site!.Municipality} (KGNR {result.CadastralCommunityNumber}), {result.ElevationMetres:0.##} m"
            : $"{result.HourlyDataset!.Metadata?.StationName ?? result.HourlyDataset.Id}; {result.HourlyDataset.LatitudeDeg:0.####}/{result.HourlyDataset.LongitudeDeg:0.####}°, {result.HourlyDataset.ElevationM:0.##} m";
        da.SetData(1,
            $"Climate\nMode: {result.Mode}\nTemporal resolution: {result.TemporalResolution}\nNative count: {result.NativeCount}\nSite/source: {siteText}\nNormative pair: {(result.HasNormativeComparisonPair ? "REFERENCE + SITE" : "N/A")}\nProvenance: {result.Provenance}\nMonthly-to-hourly synthesis: NO\n" +
            string.Join("\n", result.Diagnostics));
    }

    private void ScheduleModeControl(GH_Document document) =>
        EawCanvasControlFactory.ScheduleValueList(document, this, DynamicInputs.IndexOf(this, "Mode"), "Climate Mode", new[]
        {
            new EawValueListItemSpec("AT normative — reference + site", "\"AT_NORMATIVE\"", true),
            new EawValueListItemSpec("Hourly weather — EPW", "\"HOURLY_EPW\"", false),
        });

    private void ScheduleModeSpecificControls(GH_Document document, string mode)
    {
        ScheduleModeControl(document);
        // AT authoring opens with a concrete, editable project-location example. EPW remains
        // intentionally unpopulated and uses Grasshopper's File Path primitive when available.
        if (mode == "AT_NORMATIVE")
            EawCanvasControlFactory.ScheduleTextPanel(document, this, DynamicInputs.IndexOf(this, "Place"), "AT Place", "Jakomini");
        else
            EawCanvasControlFactory.ScheduleFilePath(document, this, DynamicInputs.IndexOf(this, "EPW"), "EPW Path");
    }

    private static IReadOnlyList<EawDynamicInputSpec> DesiredInputs(string mode) => mode == "HOURLY_EPW"
        ? new[] { ModeInput, EpwInput }
        : new[] { ModeInput, PlaceInput, KgnrInput, ElevationInput, DesignTemperatureInput };

    private static void Add(GH_InputParamManager p, EawDynamicInputSpec spec)
    {
        var i = spec.Kind switch
        {
            EawDynamicInputKind.Text => p.AddTextParameter(spec.Name, spec.NickName, spec.Description, spec.Access),
            EawDynamicInputKind.Integer => p.AddIntegerParameter(spec.Name, spec.NickName, spec.Description, spec.Access),
            EawDynamicInputKind.Number => p.AddNumberParameter(spec.Name, spec.NickName, spec.Description, spec.Access),
            EawDynamicInputKind.Generic => p.AddGenericParameter(spec.Name, spec.NickName, spec.Description, spec.Access),
            _ => throw new ArgumentOutOfRangeException(),
        };
        p[i].Optional = spec.Optional;
    }

    private string Text(IGH_DataAccess da, string name, string fallback)
    {
        var i = DynamicInputs.IndexOf(this, name);
        return i < 0 ? fallback : EawDataAccess.Text(da, i, fallback);
    }
    private int Integer(IGH_DataAccess da, string name, int fallback)
    {
        var i = DynamicInputs.IndexOf(this, name);
        return i < 0 ? fallback : EawDataAccess.Integer(da, i, fallback);
    }
    private double? NullableNumber(IGH_DataAccess da, string name)
    {
        var i = DynamicInputs.IndexOf(this, name);
        return i < 0 ? null : EawDataAccess.NullableNumber(da, i);
    }

    private static string CanonicalMode(string? value)
    {
        var token = (value ?? string.Empty).Trim().ToUpperInvariant().Replace('-', '_').Replace(' ', '_');
        return token switch
        {
            "" or "AT" or "AT_NORMATIVE" or "NORMATIVE" => "AT_NORMATIVE",
            "EPW" or "HOURLY" or "HOURLY_EPW" or "HOURLY_WEATHER" => "HOURLY_EPW",
            _ => throw new ArgumentOutOfRangeException("Mode", value, "Use AT_NORMATIVE or HOURLY_EPW.")
        };
    }

    private static (LocationClimateRecord Record, double Elevation, IReadOnlyList<string> Diagnostics) ResolveAtLocation(string place, int kgnr, double? elevationOverride)
    {
        LocationClimateRecord record;
        if (kgnr > 0)
        {
            record = Repository.GetLocationByCadastralCommunityNumber(kgnr);
        }
        else
        {
            if (string.IsNullOrWhiteSpace(place))
                throw new ArgumentException("AT_NORMATIVE requires an Austrian Place name or exact KGNR so the physical site climate can be calculated together with the reference climate.");

            var nameMatches = Repository.FindLocationsByName(place);
            if (nameMatches.Count == 0)
                throw new InvalidOperationException($"No AT2025 climate location matches '{place}'.{NearestLocationSuggestion(place)}");

            var matches = nameMatches;
            if (elevationOverride.HasValue)
                matches = matches.Where(x => elevationOverride.Value >= x.ElevationMinimumMetres && elevationOverride.Value <= x.ElevationMaximumMetres).ToArray();
            if (matches.Count != 1)
            {
                if (matches.Count == 0 && elevationOverride.HasValue)
                {
                    var ranges = string.Join("; ", nameMatches.OrderBy(x => x.CadastralCommunityNumber).Take(8)
                        .Select(x => $"KGNR {x.CadastralCommunityNumber}: {x.ElevationMinimumMetres}..{x.ElevationMaximumMetres} m"));
                    throw new InvalidOperationException($"Location '{place}' exists, but no record covers elevation {elevationOverride.Value:0.##} m. Available records: {ranges}.");
                }
                throw new InvalidOperationException($"Location '{place}' is ambiguous ({matches.Count} records); supply KGNR. Candidates: {string.Join(", ", matches.Take(8).Select(x => x.CadastralCommunityNumber))}.");
            }
            record = matches[0];
        }

        var elevation = elevationOverride ?? 0.5 * (record.ElevationMinimumMetres + record.ElevationMaximumMetres);
        if (!double.IsFinite(elevation)) throw new ArgumentOutOfRangeException(nameof(elevationOverride));
        if (elevation < record.ElevationMinimumMetres || elevation > record.ElevationMaximumMetres)
            throw new ArgumentOutOfRangeException(nameof(elevationOverride), elevation, $"Elevation must lie within {record.ElevationMinimumMetres}..{record.ElevationMaximumMetres} m for KGNR {record.CadastralCommunityNumber}.");
        var diagnostics = new List<string>();
        if (!elevationOverride.HasValue && record.ElevationMinimumMetres != record.ElevationMaximumMetres)
            diagnostics.Add($"Elevation not supplied; cadastral-range midpoint {elevation:0.##} m is used. Connect Elevation when the project elevation is known.");
        return (record, elevation, diagnostics);
    }

    private static string NearestLocationSuggestion(string requested)
    {
        var normalized = requested.Trim();
        var candidates = Repository.Locations.Records
            .GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => new { Name = g.First().Name, Distance = EditDistance(normalized, g.First().Name) })
            .OrderBy(x => x.Distance).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .Take(3).ToArray();
        if (candidates.Length == 0) return string.Empty;
        var threshold = Math.Max(2, normalized.Length / 3);
        var close = candidates.Where(x => x.Distance <= threshold).Select(x => x.Name).ToArray();
        return close.Length == 0 ? string.Empty : $" Did you mean: {string.Join(", ", close)}?";
    }

    private static int EditDistance(string a, string b)
    {
        a = a.ToUpperInvariant(); b = b.ToUpperInvariant();
        var prev = Enumerable.Range(0, b.Length + 1).ToArray();
        var curr = new int[b.Length + 1];
        for (var i = 1; i <= a.Length; i++)
        {
            curr[0] = i;
            for (var j = 1; j <= b.Length; j++)
                curr[j] = Math.Min(Math.Min(curr[j - 1] + 1, prev[j] + 1), prev[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            (prev, curr) = (curr, prev);
        }
        return prev[b.Length];
    }

    private static ClimateRegion ParseClimateRegion(string code) => code.ToUpperInvariant() switch
    {
        "W" => ClimateRegion.West,
        "NF" => ClimateRegion.NorthFoehn,
        "N" => ClimateRegion.North,
        "ZA" => ClimateRegion.AlpineCentral,
        "SB" => ClimateRegion.SouthernBasins,
        "S/SO" or "SSO" => ClimateRegion.SouthEastSouth,
        "N/SO" or "NSO" => ClimateRegion.SouthEastNorth,
        _ => throw new InvalidDataException($"Unknown AT2025 climate region code '{code}'."),
    };
}


/// <summary>Minimal Phase 7.21 use-context bridge used by Ground Audit and the Hourly Full authoring graph. Full hourly schedules are added by the subsequent hourly-model layer.</summary>
public sealed class UseContextComponent : GH_Component
{
    private static readonly At2025UsageProfileService Profiles = new(new At2025ClimateDataRepository());

    public UseContextComponent() : base("Use Context", "Use",
        "Resolves a visible ÖNORM B 8110-5 usage profile for generic EPB preprocessing. Heating/cooling criteria come from the profile unless explicitly overridden; criteria do not imply installed systems.",
        "EAW", "02 Use") { }
    public override Guid ComponentGuid => new("9CC72851-FAF8-58FF-BE69-F265228878EE");
    public override GH_Exposure Exposure => GH_Exposure.hidden; // Stage B compatibility shim
    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddTextParameter("Profile", "Profile", "ÖNORM B 8110-5 usage-profile id.", GH_ParamAccess.item);
        p.AddNumberParameter("Heating Setpoint", "θH", "Optional heating criterion override [°C]. Leave unconnected to use the profile default.", GH_ParamAccess.item);
        p.AddNumberParameter("Cooling Setpoint", "θC", "Optional cooling criterion override [°C]. Leave unconnected to use the profile default. A criterion is not proof that cooling is installed.", GH_ParamAccess.item);
        p.AddGenericParameter("Operating Profile", "Operating", "Optional generic EpbOccupancyOperatingProfile override. When unconnected, Use Context resolves a transparent EN 16798-1 Annex-C bridge default where one is currently available; unsupported broad building-use profiles remain explicitly unresolved for the generic hourly path.", GH_ParamAccess.item);
        p[0].Optional=true; p[1].Optional=true; p[2].Optional=true; p[3].Optional=true;
    }
    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        var items=Profiles.List().Select(x=>new EawValueListItemSpec(
            x.Name,
            "\""+x.Id.Value.Replace("\"","\\\"")+"\"",
            string.Equals(x.Id.Value,"OFFICE",StringComparison.OrdinalIgnoreCase))).ToArray();
        EawCanvasControlFactory.ScheduleValueList(document,this,0,"Use Profile",items);
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Use Context", "Use", "Resolved use context for generic EPB preprocessing.", GH_ParamAccess.item);
        p.AddTextParameter("Report", "Report", "Profile defaults, overrides and provenance.", GH_ParamAccess.item);
    }
    protected override void SolveInstance(IGH_DataAccess da)
    {
        AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, ReportHarmonization.DeprecationMessage("Use Context", "Indoor Conditions"));
        var profileId=EawDataAccess.Text(da,0,"OFFICE").Trim().ToUpperInvariant();
        var profile=Profiles.Resolve(new UsageProfileId(profileId));
        var hOverride=EawDataAccess.NullableNumber(da,1);
        var cOverride=EawDataAccess.NullableNumber(da,2);
        if(hOverride is { } ho && !double.IsFinite(ho)) throw new ArgumentOutOfRangeException("Heating Setpoint");
        if(cOverride is { } co && !double.IsFinite(co)) throw new ArgumentOutOfRangeException("Cooling Setpoint");
        var h=hOverride ?? profile.HeatingSetpointCelsius;
        var c=cOverride ?? profile.CoolingSetpointCelsius;
        if(c is { } c2 && c2<h) throw new ArgumentException("Cooling criterion cannot be below heating criterion.");
        var diagnostics=new List<string>
        {
            "Use profile defaults resolved from ÖNORM B 8110-5 AT2025 catalogue.",
            "Installed heating/cooling-system availability is resolved separately from setpoint criteria."
        };
        if(hOverride.HasValue) diagnostics.Add("Heating criterion: PROJECT OVERRIDE.");
        if(cOverride.HasValue) diagnostics.Add("Cooling criterion: PROJECT OVERRIDE.");

        var explicitOperating=Unwrap(EawDataAccess.Object(da,3)) as EpbOccupancyOperatingProfile;
        EpbOccupancyOperatingProfile? operating=explicitOperating;
        string operatingSource;
        if(explicitOperating is not null)
        {
            operatingSource="EXPLICIT_EPB_OCCUPANCY_OPERATING_PROFILE";
            diagnostics.Add($"Hourly operating profile: explicit override '{explicitOperating.Id}'.");
        }
        else if(EawHourlyOperatingProfileResolver.TryResolveDefault(profile.Id.Value,out var automaticOperating,out operatingSource))
        {
            operating=automaticOperating;
            diagnostics.Add($"Hourly operating profile: {automaticOperating.Id} [{operatingSource}]. This EAW bridge default is not a normative equivalence table and may be overridden explicitly.");
        }
        else
        {
            diagnostics.Add($"HOURLY_OPERATING_PROFILE_UNRESOLVED: {profile.Id.Value} has no current EN 16798-1 Annex-C bridge default. Connect an Occupancy Profile for the generic hourly path.");
        }

        var use=new EawUseContextDefinition(profile.Id.Value,h,c,"AT2025_B8110_5_USAGE_PROFILE",diagnostics,operating,operatingSource,hOverride.HasValue,cOverride.HasValue);
        da.SetData(0,use);
        da.SetData(1,string.Join(Environment.NewLine,new[]
        {
            "Use Context — ÖNORM B 8110-5 + generic hourly operating context",
            $"Profile ID: {profile.Id.Value}",
            $"Profile name: {profile.Name}",
            $"Building-use group: {profile.Group}",
            $"Heating criterion: {h:0.###} °C [{(hOverride.HasValue?"OVERRIDE":"B 8110-5 PROFILE DEFAULT")} ]",
            $"Cooling criterion: {(c.HasValue?c.Value.ToString("0.###",CultureInfo.InvariantCulture)+" °C":"N/A")} [{(cOverride.HasValue?"OVERRIDE":"B 8110-5 PROFILE DEFAULT")} ]",
            $"Hourly operating profile: {(operating is null?"UNRESOLVED":operating.Id)} [{operatingSource}]",
            "Hourly thermal criteria: EN 16798 operating profile when available; explicit Use setpoint overrides have precedence.",
            $"Internal gains heating: {profile.InternalGainsHeatingWattsPerSquareMetre:0.###} W/m²",
            $"Internal gains cooling: {(profile.InternalGainsCoolingWattsPerSquareMetre.HasValue?profile.InternalGainsCoolingWattsPerSquareMetre.Value.ToString("0.###",CultureInfo.InvariantCulture)+" W/m²":"N/A")}",
            $"Hygienic airflow: {profile.HygienicAirChangePerHour:0.###} 1/h",
            $"DHW demand: {profile.DailyDhwHeatDemandWhPerSquareMetre:0.###} Wh/(m²·d)",
            $"Dataset: {profile.DatasetId.Value}",
            "System availability: NOT INFERRED FROM SETPOINTS"
        }));
    }

    private static object? Unwrap(object? value)
    {
        object? current=value;
        for(var i=0;i<5 && current is not null;i++)
        {
            if(current is IGH_Goo goo)
            {
                var next=goo.ScriptVariable();
                if(next is not null && !ReferenceEquals(next,current)){current=next;continue;}
            }
            break;
        }
        return current;
    }
}

public sealed class SoilComponent : GH_Component
{
    public SoilComponent() : base("Soil", "Soil",
        "Creates EN ISO 13370 ground properties. UNKNOWN resolves to Category 2 (sand/gravel) with explicit source provenance.",
        "EAW", "03 Building Physics") { }
    public override Guid ComponentGuid => new("F9258B24-4649-57AD-A11A-04DEEB3EA7C1");
    public override GH_Exposure Exposure => GH_Exposure.primary;
    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddTextParameter("Category", "Category", "UNKNOWN, CLAY_OR_SILT, SAND_OR_GRAVEL, HOMOGENEOUS_ROCK or CUSTOM.", GH_ParamAccess.item);
        p.AddNumberParameter("Thermal Conductivity", "λg", "Custom λg [W/(m·K)]. Required for CUSTOM.", GH_ParamAccess.item);
        p.AddNumberParameter("Volumetric Heat Capacity", "ρc", "Custom ρc [J/(m³·K)]. Required for CUSTOM.", GH_ParamAccess.item);
        p[0].Optional=true; p[1].Optional=true; p[2].Optional=true;
    }
    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document,this,0,"Soil",new[]
        {
            new EawValueListItemSpec("Unknown → Category 2","\"UNKNOWN\"",true),
            new EawValueListItemSpec("Clay or silt","\"CLAY_OR_SILT\"",false),
            new EawValueListItemSpec("Sand or gravel","\"SAND_OR_GRAVEL\"",false),
            new EawValueListItemSpec("Homogeneous rock","\"HOMOGENEOUS_ROCK\"",false),
            new EawValueListItemSpec("Custom","\"CUSTOM\"",false),
        });
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Soil", "Soil", "Typed EN ISO 13370 ground properties.", GH_ParamAccess.item);
        p.AddTextParameter("Report", "Report", "Resolved values and exact default provenance.", GH_ParamAccess.item);
    }
    protected override void SolveInstance(IGH_DataAccess da)
    {
        var raw=EawDataAccess.Text(da,0,"UNKNOWN").Trim().ToUpperInvariant();
        EpbGroundProperties value;
        string source;
        if(raw=="CUSTOM")
        {
            var lambda=EawDataAccess.NullableNumber(da,1); var cap=EawDataAccess.NullableNumber(da,2);
            if(!(lambda is >0) || !(cap is >0) || !double.IsFinite(lambda.Value) || !double.IsFinite(cap.Value))
                throw new ArgumentException("CUSTOM soil requires finite positive λg and ρc.");
            value=new(lambda.Value,cap.Value,new EpbSourceReference("PROJECT",null,EvidenceStatus:EpbSourceEvidenceStatus.DeclaredProductData,Note:"Ground-property override"),EpbGroundSoilCategory.Custom);
            source="PROJECT OVERRIDE";
        }
        else
        {
            var category=raw switch
            {
                "UNKNOWN"=>EpbGroundSoilCategory.SandOrGravel,
                "CLAY_OR_SILT"=>EpbGroundSoilCategory.ClayOrSilt,
                "SAND_OR_GRAVEL"=>EpbGroundSoilCategory.SandOrGravel,
                "HOMOGENEOUS_ROCK"=>EpbGroundSoilCategory.HomogeneousRock,
                _=>throw new ArgumentOutOfRangeException("Category",raw,"Unknown soil category."),
            };
            value=Iso13370Calculator.GroundPropertiesFromTable(category);
            source=raw=="UNKNOWN"?"EN ISO 13370 §6.4.1 / Table 7 — unknown ground → Category 2":"EN ISO 13370 Table 7";
        }
        da.SetData(0,value);
        da.SetData(1,$"Soil — EN ISO 13370\nCategory: {value.SoilCategory}\nλg: {value.ThermalConductivityWattsPerMetreKelvin:0.###} W/(m·K)\nρc: {value.VolumetricHeatCapacityJoulesPerCubicMetreKelvin:0.###} J/(m³·K)\nSource: {source}");
    }
}

public sealed class GroundEdgeInsulationComponent : GH_Component
{
    public GroundEdgeInsulationComponent() : base("Ground Edge Insulation", "Ground Edge",
        "Defines one EN ISO 13370 Annex-D horizontal or vertical edge-insulation alternative. Multiple alternatives may be supplied to Ground Override and are evaluated independently.",
        "EAW", "03 Building Physics") { }
    public override Guid ComponentGuid => new("691F0A71-EAE1-5583-877C-6697601A97BC");
    public override GH_Exposure Exposure => GH_Exposure.primary;
    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddTextParameter("Kind", "Kind", "HORIZONTAL or VERTICAL.", GH_ParamAccess.item);
        p.AddNumberParameter("Width / Depth", "D", "Horizontal width or vertical depth [m].", GH_ParamAccess.item);
        p.AddNumberParameter("Thickness", "dn", "Insulation thickness [m].", GH_ParamAccess.item);
        p.AddNumberParameter("Thermal Resistance", "Rn", "Insulation thermal resistance [m²K/W].", GH_ParamAccess.item);
    }
    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document,this,0,"Edge Kind",new[]
        {
            new EawValueListItemSpec("Horizontal","\"HORIZONTAL\"",true),new EawValueListItemSpec("Vertical","\"VERTICAL\"",false)
        });
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Edge Insulation", "Edge", "Typed Annex-D edge-insulation alternative.", GH_ParamAccess.item);
        p.AddTextParameter("Report", "Report", "Edge-insulation definition.", GH_ParamAccess.item);
    }
    protected override void SolveInstance(IGH_DataAccess da)
    {
        var kind=EawDataAccess.Text(da,0,"HORIZONTAL").Trim().ToUpperInvariant() switch
        {
            "HORIZONTAL"=>EpbGroundEdgeInsulationKind.Horizontal,
            "VERTICAL"=>EpbGroundEdgeInsulationKind.Vertical,
            _=>throw new ArgumentOutOfRangeException("Kind")
        };
        var d=EawDataAccess.Number(da,1); var dn=EawDataAccess.Number(da,2); var r=EawDataAccess.Number(da,3);
        if(!(d>0&&dn>0&&r>0) || !double.IsFinite(d+dn+r)) throw new ArgumentException("D, dn and Rn must be finite and positive.");
        var edge=new EpbGroundEdgeInsulation(kind,d,dn,r,Iso13370Standard.Source("Annex D"));
        da.SetData(0,edge); da.SetData(1,$"Ground Edge Insulation — Annex D\nKind: {kind}\nD: {d:0.###} m\ndn: {dn:0.###} m\nRn: {r:0.###} m²K/W");
    }
}

public sealed class GroundOverrideComponent : GH_Component
{
    public GroundOverrideComponent() : base("Ground Override", "Ground Override",
        "Optional EN ISO 13370 override set. Leave unconnected for geometry-derived ground type and standard soil fallback. Type-specific values are only consumed by the selected ground route.",
        "EAW", "03 Building Physics") { }
    public override Guid ComponentGuid => new("2CE28A68-89CA-5B1C-AD5F-5446DECDB52E");
    public override GH_Exposure Exposure => GH_Exposure.primary;
    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddTextParameter("Ground Type", "Type", "AUTO, SLAB_ON_GROUND, SUSPENDED_FLOOR, HEATED_BASEMENT, UNHEATED_BASEMENT, PARTLY_HEATED_BASEMENT.", GH_ParamAccess.item);
        p.AddGenericParameter("Soil", "Soil", "Optional Soil object.", GH_ParamAccess.item);
        p.AddGenericParameter("Edge Insulations", "Edges", "Zero or more Annex-D alternatives; alternatives are evaluated independently, never summed.", GH_ParamAccess.list);
        p.AddNumberParameter("Wall Thickness", "dw,e", "Explicit full external-wall thickness [m].", GH_ParamAccess.item);
        p.AddNumberParameter("Ground-base R", "Rgbase", "Suspended-floor ground-base insulation resistance [m²K/W].", GH_ParamAccess.item);
        p.AddNumberParameter("Underfloor Wall U", "Uw,uf", "Suspended-floor underfloor-wall U [W/(m²K)].", GH_ParamAccess.item);
        p.AddNumberParameter("Ventilation Opening / P", "ε", "Suspended-floor ventilation opening area per perimeter [m²/m].", GH_ParamAccess.item);
        p.AddNumberParameter("Wind Speed", "v", "Wind speed [m/s].", GH_ParamAccess.item);
        p.AddNumberParameter("Wind Shielding", "fw", "Wind-shielding factor.", GH_ParamAccess.item);
        p.AddNumberParameter("Basement Wall Height Above Ground", "h", "Basement wall height above ground [m].", GH_ParamAccess.item);
        p.AddNumberParameter("Basement Wall Above-ground U", "Uw,b", "Above-ground basement-wall U [W/(m²K)].", GH_ParamAccess.item);
        p.AddNumberParameter("Basement ACH", "n", "Unheated-basement ventilation [1/h].", GH_ParamAccess.item);
        p.AddNumberParameter("Basement Air Volume", "V", "Basement air volume [m³].", GH_ParamAccess.item);
        p.AddNumberParameter("Floor to Basement U", "Uf,int", "Floor between conditioned zone and unheated basement U [W/(m²K)].", GH_ParamAccess.item);
        p.AddNumberParameter("Heated Ground Fraction", "fH", "Partly heated basement: heated fraction 0..1. No implicit default.", GH_ParamAccess.item);
        for(var i=0;i<15;i++) p[i].Optional=true;
    }
    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document,this,0,"Ground Type",new[]
        {
            new EawValueListItemSpec("Auto","\"AUTO\"",true),new EawValueListItemSpec("Slab on ground","\"SLAB_ON_GROUND\"",false),
            new EawValueListItemSpec("Suspended floor","\"SUSPENDED_FLOOR\"",false),new EawValueListItemSpec("Heated basement","\"HEATED_BASEMENT\"",false),
            new EawValueListItemSpec("Unheated basement","\"UNHEATED_BASEMENT\"",false),new EawValueListItemSpec("Partly heated basement","\"PARTLY_HEATED_BASEMENT\"",false)
        });
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Ground Override", "Override", "Typed optional ground override for Construction Assignment.", GH_ParamAccess.item);
        p.AddTextParameter("Report", "Report", "Resolved override values.", GH_ParamAccess.item);
    }
    protected override void SolveInstance(IGH_DataAccess da)
    {
        var typeRaw=EawDataAccess.Text(da,0,"AUTO").Trim().ToUpperInvariant();
        EpbGroundContactType? type=typeRaw switch
        {
            "AUTO"=>null,"SLAB_ON_GROUND"=>EpbGroundContactType.SlabOnGround,"SUSPENDED_FLOOR"=>EpbGroundContactType.SuspendedFloor,
            "HEATED_BASEMENT"=>EpbGroundContactType.HeatedBasement,"UNHEATED_BASEMENT"=>EpbGroundContactType.UnheatedBasement,
            "PARTLY_HEATED_BASEMENT"=>EpbGroundContactType.PartlyHeatedBasement,_=>throw new ArgumentOutOfRangeException("Ground Type")
        };
        var soil=Unwrap(EawDataAccess.Object(da,1)) as EpbGroundProperties;
        var edges=EawDataAccess.ObjectList(da,2).Select(Unwrap).OfType<EpbGroundEdgeInsulation>().ToArray();
        var f=EawDataAccess.NullableNumber(da,14); if(f is { } ff && (!(ff>=0&&ff<=1)||!double.IsFinite(ff))) throw new ArgumentOutOfRangeException("Heated Ground Fraction");
        var value=new EawGroundOverrideDefinition(type,soil,EawDataAccess.NullableNumber(da,3),edges,
            EawDataAccess.NullableNumber(da,4),EawDataAccess.NullableNumber(da,5),EawDataAccess.NullableNumber(da,6),EawDataAccess.NullableNumber(da,7),EawDataAccess.NullableNumber(da,8),
            EawDataAccess.NullableNumber(da,9),EawDataAccess.NullableNumber(da,10),EawDataAccess.NullableNumber(da,11),EawDataAccess.NullableNumber(da,12),EawDataAccess.NullableNumber(da,13),f,
            new EpbSourceReference("PROJECT",null,EvidenceStatus:EpbSourceEvidenceStatus.DeclaredProductData,Note:"Phase 7.21 Ground Override"));
        da.SetData(0,value);
        da.SetData(1,$"Ground Override\nType: {(type?.ToString()??"AUTO")}\nSoil: {(soil?.SoilCategory.ToString()??"automatic/default")}\nEdge alternatives: {edges.Length}\nWall thickness: {F(value.WallThicknessMetres)}\nHeated ground fraction: {F(value.HeatedGroundFraction)}");
    }
    private static object? Unwrap(object? value){object? c=value;for(int i=0;i<5&&c!=null;i++){if(c is IGH_Goo goo){var n=goo.ScriptVariable();if(n!=null&&!ReferenceEquals(n,c)){c=n;continue;}}break;}return c;}
    private static string F(double? v)=>v.HasValue?v.Value.ToString("0.###",CultureInfo.InvariantCulture):"N/A";
}

public sealed class ConstructionAssignmentComponent : GH_Component
{
    public ConstructionAssignmentComponent() : base("Construction Assignment", "Construction Set",
        "Central Phase 7.21 construction context: assigns opaque/window constructions, ψ/χ bridges and optional Ground Override to analytical building geometry, preserving directional ISO 6946 performance for ISO 52016 materialization.",
        "EAW", "03 Building Physics") { }
    public override Guid ComponentGuid => new("75257824-1096-5CCC-B6FC-3157EF3AA3D7");
    public override GH_Exposure Exposure => GH_Exposure.hidden; // Stage B compatibility shim
    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("Building Model", "Model", "BuildingModelSnapshot from Zone Generator.", GH_ParamAccess.item);
        p.AddGenericParameter("External Wall", "Wall", "Opaque construction assigned to outdoor walls.", GH_ParamAccess.item);
        p.AddGenericParameter("Roof", "Roof", "Opaque roof construction.", GH_ParamAccess.item);
        p.AddGenericParameter("Ground Floor", "GrFl", "Opaque ground-floor construction.", GH_ParamAccess.item);
        p.AddGenericParameter("Ground Wall", "GrWall", "Optional basement/ground-wall construction.", GH_ParamAccess.item);
        p.AddGenericParameter("Internal Wall", "IntWall", "Optional internal-wall construction.", GH_ParamAccess.item);
        p.AddGenericParameter("Interzone Floor", "IntFloor", "Optional interzone-floor construction.", GH_ParamAccess.item);
        p.AddGenericParameter("Floor over Outdoor", "FloorOut", "Optional floor over outdoor air.", GH_ParamAccess.item);
        p.AddGenericParameter("Floor over Unconditioned", "FloorUnc", "Optional floor over unconditioned space / unheated basement.", GH_ParamAccess.item);
        p.AddGenericParameter("Window", "Window", "Window Construction.", GH_ParamAccess.item);
        p.AddGenericParameter("Linear Thermal Bridges", "ψ", "Resolved linear thermal bridges. Junction/zone ownership is enriched from Building Model when BridgeId matches JunctionId.", GH_ParamAccess.list);
        p.AddGenericParameter("Point Thermal Bridges", "χ", "Resolved point thermal bridges.", GH_ParamAccess.list);
        p.AddGenericParameter("Ground Override", "Ground", "Optional Ground Override. Leave unconnected for automatic ground resolution.", GH_ParamAccess.item);
        for(var i=0;i<13;i++) p[i].Optional=i!=0;
    }
    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Construction Context", "Constructions", "Resolved construction/boundary context.", GH_ParamAccess.item);
        p.AddTextParameter("Summary", "Summary", "Resolved construction summary.", GH_ParamAccess.item);
        p.AddTextParameter("ISO 52016 Node Audit", "Nodes", "5-node/2-node materialization audit.", GH_ParamAccess.item);
        p.AddTextParameter("Report", "Report", "Full construction assignment report.", GH_ParamAccess.item);
    }
    protected override void SolveInstance(IGH_DataAccess da)
    {
        AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, ReportHarmonization.DeprecationMessage("Construction Assignment", "Physics Override / EPB Model"));
        var model=Unwrap(EawDataAccess.Object(da,0)) as BuildingModelSnapshot ?? throw new ArgumentException("Building Model is required.");
        var wall=Opaque(EawDataAccess.Object(da,1),EawConstructionRole.ExternalWall,"External Wall");
        var roof=Opaque(EawDataAccess.Object(da,2),EawConstructionRole.Roof,"Roof");
        var ground=Opaque(EawDataAccess.Object(da,3),EawConstructionRole.GroundFloor,"Ground Floor",allowNull:true);
        var others=new[]{
            Opaque(EawDataAccess.Object(da,4),EawConstructionRole.GroundWall,"Ground Wall",true),
            Opaque(EawDataAccess.Object(da,5),EawConstructionRole.InternalWall,"Internal Wall",true),
            Opaque(EawDataAccess.Object(da,6),EawConstructionRole.InterzoneFloor,"Interzone Floor",true),
            Opaque(EawDataAccess.Object(da,7),EawConstructionRole.FloorOverOutdoorAir,"Floor over Outdoor",true),
            Opaque(EawDataAccess.Object(da,8),EawConstructionRole.FloorOverUnconditionedSpace,"Floor over Unconditioned",true)};
        var opaque=new List<EawAssignedOpaqueConstruction>(); if(wall!=null) opaque.Add(wall); if(roof!=null) opaque.Add(roof); if(ground!=null) opaque.Add(ground); opaque.AddRange(others.OfType<EawAssignedOpaqueConstruction>());
        var window=Window(EawDataAccess.Object(da,9));
        var junctions=model.AnalyticalJunctions.ToDictionary(x=>x.JunctionId,StringComparer.Ordinal);
        var linear=new List<EawAssignedLinearThermalBridge>();
        foreach(var raw in EawDataAccess.ObjectList(da,10).Select(Unwrap))
        {
            if(raw is EawAssignedLinearThermalBridge assigned){linear.Add(assigned);continue;}
            if(raw is EpbLinearThermalBridgePerformance p)
            {
                junctions.TryGetValue(p.BridgeId,out var j);
                linear.Add(new(p,p.BridgeId,j?.ZoneIds,j?.BoundaryIds,j?.OpeningIds));
            }
        }
        var point=EawDataAccess.ObjectList(da,11).Select(Unwrap).Select(x=>x switch{EawAssignedPointThermalBridge a=>a,EpbPointThermalBridgePerformance p=>new EawAssignedPointThermalBridge(p),_=>null}).OfType<EawAssignedPointThermalBridge>().ToArray();
        var groundOverride=Unwrap(EawDataAccess.Object(da,12)) as EawGroundOverrideDefinition;
        var result=ConstructionAssignmentMaterializer.Create(model,opaque,window,linear,point,groundOverride);
        da.SetData(0,result); da.SetData(1,result.Report); da.SetData(2,NodeReport(result)); da.SetData(3,result.Report);
    }
    private static EawAssignedOpaqueConstruction? Opaque(object? raw,EawConstructionRole role,string shortName,bool allowNull=false)
    {
        raw=Unwrap(raw); if(raw is null){if(allowNull)return null;throw new ArgumentException($"{shortName} construction is required.");}
        EawOpaqueConstructionData? data=raw switch{EawOpaqueConstruction v=>v.Data,EawOpaqueConstructionGoo g=>g.Value.Data,EawOpaqueConstructionData d=>d,_=>null};
        if(data?.EpbThermalPerformance is null) throw new ArgumentException($"{shortName} has no resolved thermal performance.");
        if(data.MassDistribution is null || data.ResolvedArealHeatCapacityJoulesPerSquareMetreKelvin is not > 0)
            throw new ArgumentException($"{shortName} requires resolved C Class/physical κm;op and Mass Distribution. A layer-based ISO 6946 construction is not mandatory when declared U + explicit thermal-mass semantics are supplied.");
        var connection=role switch{EawConstructionRole.GroundFloor or EawConstructionRole.GroundWall=>"Ground",EawConstructionRole.InternalWall or EawConstructionRole.InterzoneFloor=>"AdjacentZone",EawConstructionRole.FloorOverUnconditionedSpace=>"InteriorUnmodelledSpace",_=>"Outdoors"};
        return new(role,data.Name.Length>0?data.Name:shortName,data.EpbConstruction,data.EpbThermalPerformance,data.MassDistribution.ResolvedClass,EawLayerAuthoringDirection.ExteriorToInterior,data.SurfaceColourClass,data.SolarAbsorptance,connection,data.EpbThermalPerformance.Source,data.ResolvedArealHeatCapacityJoulesPerSquareMetreKelvin,data.HeatCapacitySource){NominalThicknessMetres=data.NominalThicknessMetres,NominalThicknessSource=data.NominalThicknessSource};
    }
    private static EawAssignedWindowConstruction? Window(object? raw)
    {
        raw=Unwrap(raw); if(raw is null)return null;
        EawWindowConstructionData? d=raw switch{EawWindowConstruction v=>v.Data,EawWindowConstructionGoo g=>g.Value.Data,EawWindowConstructionData x=>x,_=>null};
        if(d?.EpbThermalPerformance is null) throw new ArgumentException("Window requires an ISO 10077-calculated Window Construction.");
        return new(EawConstructionRole.Window,d.Name,d.EpbThermalPerformance,d.SolarEnergyTransmittance,d.VisibleTransmittance,d.EffectiveGlazingFraction,"Outdoors",d.EpbThermalPerformance.Source);
    }
    private static object? Unwrap(object? value){object? c=value;for(int i=0;i<5&&c!=null;i++){if(c is IGH_Goo goo){var n=goo.ScriptVariable();if(n!=null&&!ReferenceEquals(n,c)){c=n;continue;}}break;}return c;}
    private static string NodeReport(EawConstructionAssignment a){var l=new List<string>{"ISO 52016 node audit","Shortname | Role | Pln | hpl | κpl | αsol,pl | τsol"};foreach(var n in a.NodeAudit)l.Add($"{n.ShortName} | {n.Role} | {n.NodeCount} | {string.Join(",",n.ConductancesWattsPerSquareMetreKelvin.Select(F))} | {string.Join(",",n.NodeHeatCapacitiesJoulesPerSquareMetreKelvin.Select(F))} | {string.Join(",",n.NodeSolarAbsorptances.Select(F))} | {F(n.EffectiveSolarTransmittance)}");return string.Join(Environment.NewLine,l);}    
    private static string F(double? v)=>v.HasValue?v.Value.ToString("0.###",CultureInfo.InvariantCulture):"N/A";
}

public sealed class GroundAuditComponent : GH_Component
{
    public GroundAuditComponent() : base("Ground Audit", "Ground Audit",
        "Universal EN ISO 13370 ground audit for slab, suspended floor and basement routes. Monthly temperature overrides are optional; otherwise Climate + Use Context resolve the preprocessing reference boundary.",
        "EAW", UiNormalization.AuditPanel) { }
    public override Guid ComponentGuid => new("7DED44DB-5A55-54FB-9264-B94653045493");
    public override GH_Exposure Exposure => GH_Exposure.secondary;
    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("Construction Context", "Constructions", "Construction Assignment output.", GH_ParamAccess.item);
        p.AddGenericParameter("Climate", "Climate", "Optional full-year EpbClimateDataset.", GH_ParamAccess.item);
        p.AddGenericParameter("Use Context", "Use", "Optional Use Context.", GH_ParamAccess.item);
        p.AddNumberParameter("Monthly Internal Override", "θint,m", "Optional 12 monthly internal reference temperatures [°C]. Must be supplied together with external override.", GH_ParamAccess.list);
        p.AddNumberParameter("Monthly External Override", "θe,m", "Optional 12 monthly external temperatures [°C].", GH_ParamAccess.list);
        p.AddNumberParameter("Minimum External Temperature Month", "τ", "Optional month number of minimum external temperature.", GH_ParamAccess.item);
        for(var i=1;i<6;i++) p[i].Optional=true;
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Ground Audit", "Ground", "Typed universal ground-audit result.", GH_ParamAccess.item);
        p.AddTextParameter("Summary", "Summary", "Ground case summary.", GH_ParamAccess.item);
        p.AddTextParameter("Monthly Table", "Monthly", "12-month periodic ground table.", GH_ParamAccess.item);
        p.AddGenericParameter("Hourly Handoff", "Hourly", "Annex-F hourly handoff records; basement routes remain fail-closed until distinct floor/wall hourly materialization is available.", GH_ParamAccess.list);
        p.AddTextParameter("Report", "Report", "Full ground audit and provenance.", GH_ParamAccess.item);
    }
    protected override void SolveInstance(IGH_DataAccess da)
    {
        var construction=Unwrap(EawDataAccess.Object(da,0)) as EawConstructionAssignment ?? throw new ArgumentException("Construction Context is required.");
        var climate=Unwrap(EawDataAccess.Object(da,1)) as EpbClimateDataset;
        var use=Unwrap(EawDataAccess.Object(da,2)) as EawUseContextDefinition;
        var ti=EawDataAccess.NumberList(da,3); var te=EawDataAccess.NumberList(da,4);
        IReadOnlyList<double>? tio=ti.Count==0?null:ti; IReadOnlyList<double>? teo=te.Count==0?null:te;
        var result=GroundAuditMaterializer.Calculate(construction,climate,use,tio,teo,EawDataAccess.NullableNumber(da,5));
        da.SetData(0,result); da.SetData(1,result.Summary); da.SetData(2,result.MonthlyTable); da.SetDataList(3,result.Cases.Select(x=>x.HourlyHandoff)); da.SetData(4,result.Report);
    }
    private static object? Unwrap(object? value){object? c=value;for(int i=0;i<5&&c!=null;i++){if(c is IGH_Goo goo){var n=goo.ScriptVariable();if(n!=null&&!ReferenceEquals(n,c)){c=n;continue;}}break;}return c;}
}
