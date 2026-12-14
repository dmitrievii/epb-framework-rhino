using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.PublicResources;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso10077;
using IVANCALC.Epb.Iso6946;
using IVANCALC.Epb.Iso52016;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

public static class OpaqueConstructionFactory
{
    public static EawOpaqueConstruction Create(string? name,IReadOnlyList<EawMaterialLayerData> layers,double? declaredU,string? cClassRaw,string? massRaw,string? colourRaw,out IReadOnlyList<EawDiagnosticEntry> diagnostics)
    {
        var d=new List<EawDiagnosticEntry>();
        var n=string.IsNullOrWhiteSpace(name)?"Opaque Construction":name.Trim();
        foreach(var layer in layers) d.AddRange(EawMaterialLayerLibrary.Validate(layer));
        if(declaredU is { } u && (!(u>0d)||!double.IsFinite(u))) d.Add(EawDiagnosticsFactory.Error("EAW-STGB-OCON-001","U-value must be finite and > 0 W/(m²·K)."));

        EpbOpaqueConstruction? construction=null;
        EpbConstructionThermalPerformance? performance=null;
        EpbThermalTransmittanceSourceKind sourceKind=EpbThermalTransmittanceSourceKind.ProjectOverride;
        string uSource="UNRESOLVED";
        var resistance=layers.Sum(x=>x.ThicknessMetres/x.ThermalConductivityWattsPerMetreKelvin);

        if(layers.Count>0 && !d.Any(x=>x.Severity.Equals("Error",StringComparison.OrdinalIgnoreCase)))
        {
            var epbLayers=layers.Select((x,i)=>ToEpbLayer(n,x,i)).Cast<IEpbConstructionLayer>().ToArray();
            construction=new EpbOpaqueConstruction("CONSTR-"+EawFingerprint.Short(new{n,layers}),n,epbLayers,
                new EpbSourceReference("PROJECT_CONSTRUCTION",null,EvidenceStatus:EpbSourceEvidenceStatus.Derived,Note:"Stage-B opaque construction assembled from typed material layers."));
            if(declaredU is null)
            {
                performance=Iso6946Calculator.CalculateOpaqueConstruction(construction,Iso6946ChoiceSet.InformativeAnnexB);
                declaredU=performance.Horizontal.ThermalTransmittanceWattsPerSquareMetreKelvin;
                sourceKind=EpbThermalTransmittanceSourceKind.CalculatedByStandard;
                uSource="EN ISO 6946:2017";
            }
            else
            {
                performance=Iso52016OpaqueAuthoringFallback.DeclaredUPerformance(declaredU.Value,n);
                uSource="PROJECT_DECLARED_U; physical layers retained for dynamics";
            }
        }
        else if(declaredU is { } uu && double.IsFinite(uu) && uu>0d)
        {
            performance=Iso52016OpaqueAuthoringFallback.DeclaredUPerformance(uu,n);
            uSource="PROJECT_DECLARED_U";
        }
        else if(!d.Any(x=>x.Severity.Equals("Error",StringComparison.OrdinalIgnoreCase)))
            d.Add(EawDiagnosticsFactory.Error("EAW-STGB-OCON-002","Provide material layers or a declared U-value."));

        EawMassDistributionResolution? mass=null;
        var massToken=string.IsNullOrWhiteSpace(massRaw)?"AUTO":massRaw.Trim().ToUpperInvariant();
        if(construction is not null)
        {
            try { mass=EawConstructionAuthoringProperties.ResolveMassDistribution(construction,massToken); }
            catch(Exception ex){ d.Add(EawDiagnosticsFactory.Error("EAW-STGB-OCON-MASS",ex.Message)); }
        }
        else
        {
            try
            {
                var cls=Iso52016OpaqueAuthoringFallback.ParseMassDistribution(massToken);
                mass=new EawMassDistributionResolution(massToken,cls,"PROJECT_OVERRIDE",0,resistance,-1,"N/A",0,0,0,1,"Explicit distribution for U-only ISO 52016 simplified opaque-element route.");
            }
            catch(Exception ex){d.Add(EawDiagnosticsFactory.Error("EAW-STGB-OCON-MASS",ex.Message));}
        }

        var cclass=Iso52016OpaqueAuthoringFallback.Parse(cClassRaw);
        double? kappaPhysical=null;
        if(construction is not null)
        {
            var incomplete=construction.Layers.OfType<EpbMaterialLayer>().Any(x=>x.DynamicProperty is null);
            if(!incomplete) kappaPhysical=ConstructionAssignmentMaterializer.ArealHeatCapacity(construction);
        }
        double? kappa;
        string kSource;
        string cResolved;
        if(kappaPhysical is { } kp && kp>0d)
        {
            kappa=kp; kSource="PHYSICAL_LAYERS_ρ_c_d"; cResolved="PHYSICAL";
            if(cclass!=Iso52016OpaqueHeatCapacityClass.Auto)
                d.Add(EawDiagnosticsFactory.Warning("EAW-STGB-OCON-C-010","C Class input is ignored because complete physical ρ/c/thickness data are available; physical areal heat capacity has priority."));
        }
        else
        {
            kappa=Iso52016OpaqueAuthoringFallback.ResolveArealHeatCapacity(cclass);
            kSource=kappa.HasValue?"EN ISO 52016-1 Table B.14":"UNRESOLVED"; cResolved=cclass.ToString();
            if(!kappa.HasValue) d.Add(EawDiagnosticsFactory.Error("EAW-STGB-OCON-C-001","A construction without complete ρ/c layer data requires an explicit ISO 52016 C Class (Very Light, Light, Medium, Heavy or Very Heavy)."));
        }

        var colour=EawConstructionAuthoringProperties.ResolveSurfaceColour(colourRaw);
        var resolvedU=declaredU ?? double.NaN;
        var data=new EawOpaqueConstructionData(n,"UNASSIGNED",layers,resolvedU,uSource,resistance)
        {
            EpbConstruction=construction,EpbThermalPerformance=performance,ThermalTransmittanceSourceKind=sourceKind,MassDistribution=mass,
            SurfaceColourClass=colour.Colour,SolarAbsorptance=colour.SolarAbsorptance,SolarAbsorptanceSource=colour.Source,
            ResolvedArealHeatCapacityJoulesPerSquareMetreKelvin=kappa,HeatCapacityClass=cResolved,HeatCapacitySource=kSource,
            SupportsIso13786DynamicCalculation=construction is not null && construction.Layers.OfType<EpbMaterialLayer>().All(x=>x.DynamicProperty is not null),
            SupportsIso52016HourlyOpaqueRoute=performance is not null && mass is not null && kappa is >0d,
        };
        d.Add(EawDiagnosticsFactory.Info("EAW-STGB-OCON-100",$"Role/type is not owned by Opaque Construction; role is assigned only by Construction Set. U={Fmt(resolvedU)}, κm;op={(kappa.HasValue?(kappa.Value/1000d).ToString("0.###")+" kJ/(m²K)":"UNRESOLVED")}, mass={(mass?.ResolvedClass.ToString()??"UNRESOLVED")}."));
        diagnostics=d;
        return new EawOpaqueConstruction($"{n}: U={Fmt(resolvedU)} W/(m²K); κm;op={(kappa.HasValue?(kappa.Value/1000d).ToString("0.###"):"?")} kJ/(m²K); mass={(mass?.ResolvedClass.ToString()??"?")}; layers={layers.Count}",EawFingerprint.Of(data),d.Any(x=>x.Severity.Equals("Error",StringComparison.OrdinalIgnoreCase))){Data=data};
    }

    public static EawOpaqueConstruction WithNominalThickness(EawOpaqueConstruction construction,double? thicknessMetres,string source)
    {
        if(thicknessMetres is null)return construction;
        if(!(thicknessMetres.Value>0d)||!double.IsFinite(thicknessMetres.Value))throw new ArgumentOutOfRangeException(nameof(thicknessMetres),"Nominal thickness must be finite and > 0 m.");
        var data=construction.Data??throw new InvalidOperationException("Opaque construction has no data payload.");
        var updated=data with{NominalThicknessMetres=thicknessMetres,NominalThicknessSource=string.IsNullOrWhiteSpace(source)?"PROJECT_DECLARED_GEOMETRY":source};
        return construction with{Data=updated,ValueFingerprint=EawFingerprint.Of(updated),Summary=construction.Summary+$"; d_nom={thicknessMetres.Value:0.###} m"};
    }

    private static EpbMaterialLayer ToEpbLayer(string n,EawMaterialLayerData x,int i)
    {
        var source=new EpbSourceReference(x.SourceId,x.SourceTitle,EvidenceStatus:x.IsNormativeCatalogValue?EpbSourceEvidenceStatus.Normative:EpbSourceEvidenceStatus.DeclaredProductData,
            Note:x.IsNormativeCatalogValue?$"Library snapshot {x.LibraryId} {x.LibraryVersion}; {x.SourceDocumentIdentifier}":"Project-declared material layer.");
        var layer=new EpbMaterialLayer($"{n}-L{i+1}",x.Name,x.ThicknessMetres,new EpbMaterialThermalProperty(x.ThermalConductivityWattsPerMetreKelvin,null,source),source);
        if(x.DensityKilogramsPerCubicMetre is { } rho && x.SpecificHeatCapacityJoulesPerKilogramKelvin is { } c)
            layer=layer with{DynamicProperty=new EpbMaterialDynamicProperty(rho,c,source)};
        return layer;
    }
    private static string Fmt(double x)=>double.IsFinite(x)?x.ToString("0.###"):"UNRESOLVED";
}

public static class WindowConstructionFactory
{
    public static EawWindowConstruction Create(
        string? name,string glazingType,string framePreset,string spacer,
        double? width,double? height,double? frameWidth,
        EawGlazingOpticalOverrideDefinition? optics,
        string? customThermalGlazing,string? customEmissivity,double? customGapMm,string? customGas,
        double? overrideUw,double? overrideUf,double? overrideUg,
        out IReadOnlyList<EawDiagnosticEntry> diagnostics)
    {
        var d=new List<EawDiagnosticEntry>();
        var mode=(glazingType??"B01").Trim().ToUpperInvariant();
        var n=string.IsNullOrWhiteSpace(name)?$"Window {mode}":name.Trim();
        double? g=null,tv=null,ug=null;
        string glazingThermal="double_glazing", emissivity="<=0.10", gas=(customGas??"argon").Trim().ToLowerInvariant(); double gap=customGapMm??16d;
        string glazingSource;
        if(mode=="CUSTOM")
        {
            glazingThermal=(customThermalGlazing??"DOUBLE").Trim().ToUpperInvariant() switch{"SINGLE"=>"single_glazing","DOUBLE"=>"double_glazing","TRIPLE"=>"triple_glazing",var x=>throw new ArgumentOutOfRangeException(nameof(customThermalGlazing),x,"Use SINGLE, DOUBLE or TRIPLE.")};
            emissivity=MapEmissivity(customEmissivity??"LE_010");
            if(customGapMm is null) gap=glazingThermal=="triple_glazing"?12d:16d;
            if(glazingThermal=="single_glazing") { gap=16d; gas="argon"; }
            g=optics?.SolarEnergyTransmittance; tv=optics?.VisibleTransmittance;
            glazingSource="CUSTOM_ISO10077_THERMAL";
            if(g is null)
            {
                g=InformativeIso52016G(glazingThermal,emissivity);
                d.Add(EawDiagnosticsFactory.Info("EAW-STGB-WIN-G-010",$"No explicit optical override: g={g:0.##} uses the explicitly documented EN ISO 52016-1 Annex-B informative normal-incidence authoring default for {glazingThermal}/{emissivity}. Connect Glazing Optical Override to replace it with product data."));
            }
        }
        else if(mode=="OVERRIDE")
        {
            if(overrideUw is not >0d || overrideUg is not >0d || overrideUf is not >0d) d.Add(EawDiagnosticsFactory.Error("EAW-STGB-WIN-OVR-001","Override glazing requires positive Uw, Uf and Ug."));
            ug=overrideUg; g=optics?.SolarEnergyTransmittance; tv=optics?.VisibleTransmittance; glazingSource="PROJECT_WINDOW_OVERRIDE";
        }
        else
        {
            if(!B8110PublicWindowCatalog.TryResolve(mode,out var row)) {d.Add(EawDiagnosticsFactory.Error("EAW-STGB-WIN-CAT-001",$"Unknown glazing type '{mode}'.")); glazingSource="UNRESOLVED";}
            else
            {
                ug=row.GlazingThermalTransmittanceUgWattsPerSquareMetreKelvin; g=row.SolarEnergyTransmittance; tv=row.VisibleTransmittance; glazingSource=row.SourceReference;
                if(mode=="A01") glazingThermal="single_glazing";
                else if(row.DisplayName.Contains("Uncoated",StringComparison.OrdinalIgnoreCase) || row.DisplayName.Contains("Box window",StringComparison.OrdinalIgnoreCase) || row.DisplayName.Contains("Coupled window",StringComparison.OrdinalIgnoreCase)) emissivity="0.89";
                else if(row.DisplayName.Contains("Low-E",StringComparison.OrdinalIgnoreCase)) emissivity="<=0.10";
                else
                {
                    // Thermal Ug/g/Tv remain fully source-backed; only ψg family resolution is not proven by Table 15.
                    d.Add(EawDiagnosticsFactory.Warning("EAW-STGB-WIN-PSI-010",$"{mode} supplies source-backed Ug/g/Tv, but its EN ISO 10077 Annex-G glazing class is not explicit in the current catalogue label. Whole-window calculation uses the conservative existing low-e authoring family only when Ug<=2; review/report provenance or use Override for a declared Uw."));
                    emissivity=ug<=2d?"<=0.10":"0.89";
                }
            }
        }
        if(optics?.SolarEnergyTransmittance is { } og) g=og;
        if(optics?.VisibleTransmittance is { } otv) tv=otv;
        if(g is not >0d or >1d) d.Add(EawDiagnosticsFactory.Error("EAW-STGB-WIN-G-001","Resolved glazing g must be within (0,1]. Catalogue glazing supplies it automatically; CUSTOM uses the documented informative fallback when no optical override is connected, while OVERRIDE requires Glazing Optical Override."));
        if(tv is { } t && (t<0d||t>1d||!double.IsFinite(t))) d.Add(EawDiagnosticsFactory.Error("EAW-STGB-WIN-TV-001","Visible transmittance must be within [0,1]."));

        EpbFenestrationThermalPerformance? thermal=null;
        double? ag=null,af=null,lg=null;
        // Window overall W/H belong to Building Model geometry. Construction authoring uses the ISO 10077
        // 1.23 x 1.48 m reference-window basis; optional Frame Width is a product/profile property.
        var referenceWidth=1.23d; var referenceHeight=1.48d;
        var calculationFrameWidth=frameWidth;
        try
        {
            if(mode=="OVERRIDE" && overrideUw is >0d && overrideUf is >0d && overrideUg is >0d)
            {
                var src=new EpbSourceReference("PROJECT_WINDOW_OVERRIDE",null,EvidenceStatus:EpbSourceEvidenceStatus.DeclaredProductData,Note:"Declared Uw/Uf/Ug. ψg is intentionally not exposed as ordinary Window Construction input.");
                thermal=new EpbFenestrationThermalPerformance("PROJECT_DECLARED_WINDOW",EpbFenestrationProductKind.Window,overrideUw.Value,null,null,overrideUg,overrideUf,null,null,EpbThermalTransmittanceSourceKind.ProjectOverride,src,
                    new[]{new EpbFenestrationComponentValue("Ug","Glazing thermal transmittance",overrideUg.Value,"W/(m²·K)",src),new EpbFenestrationComponentValue("Uf","Frame thermal transmittance",overrideUf.Value,"W/(m²·K)",src)},new[]{"Declared whole-window override route; no independent ψg user input."});
            }
            else
            {
                var req=new Iso10077SimplifiedWindowRequest(
                    GlazingType:glazingThermal,EmissivityGroup:emissivity,GasGapMillimetres:gap,Gas:gas,
                    FramePreset:MapFrame(framePreset),FrameFamily:"wood_or_pvc",SpacerType:MapSpacer(spacer),FrameAreaFractionPercent:30d,
                    GlazingUOverride:ug,ProductWidthMetres:calculationFrameWidth.HasValue?referenceWidth:null,ProductHeightMetres:calculationFrameWidth.HasValue?referenceHeight:null,FrameWidthMetres:calculationFrameWidth);
                try { thermal=Iso10077Calculator.CalculateSimplifiedWindow(req); }
                catch(InvalidOperationException ex) when(!calculationFrameWidth.HasValue && ex.Message.Contains("Annex-H reference-window table cell",StringComparison.OrdinalIgnoreCase))
                {
                    calculationFrameWidth=FrameWidthForFraction(referenceWidth,referenceHeight,0.30d);
                    req=req with{ProductWidthMetres=referenceWidth,ProductHeightMetres=referenceHeight,FrameWidthMetres=calculationFrameWidth};
                    thermal=Iso10077Calculator.CalculateSimplifiedWindow(req);
                    d.Add(EawDiagnosticsFactory.Info("EAW-STGB-WIN-10077-REF",$"No exact Annex-H cell for the resolved Ug/Uf/spacer combination. No interpolation was used: Uw was calculated by EN ISO 10077-1 Eq. (2) on the 1.23 x 1.48 m reference-window geometry with 30% frame area. Original exact-lookup message: {ex.Message}"));
                }
            }
            if(calculationFrameWidth.HasValue)
            {
                (ag,af,lg)=Iso10077Calculator.RectangularSingleLightGeometry(referenceWidth,referenceHeight,calculationFrameWidth.Value);
                d.Add(EawDiagnosticsFactory.Info("EAW-STGB-WIN-GEO-010",$"Uw reference geometry: 1.23 x 1.48 m with frame width {calculationFrameWidth.Value:0.###} m. Opening W/H are owned by Building Model and are not Window Construction inputs."));
            }
            else if(thermal is not null)
                d.Add(EawDiagnosticsFactory.Info("EAW-STGB-WIN-GEO-011","Uw uses an exact Annex-H reference-window table cell. Opening W/H are owned by Building Model and are not Window Construction inputs."));
        }
        catch(Exception ex){d.Add(EawDiagnosticsFactory.Error("EAW-STGB-WIN-10077",ex.Message));}

        // EN ISO 52022 consumes Ug as a thermal dependency of the glazing optical state.
        // For CUSTOM glazing Ug is calculated above by the owning EN ISO 10077 route rather than
        // authored as an override, so propagate that resolved product quantity instead of leaving
        // the parallel optical contract incomplete. No new/default Ug is synthesized here.
        ug ??= thermal?.GlazingThermalTransmittanceWattsPerSquareMetreKelvin;

        EpbGlazingOpticalProperties? generic=null;
        if(optics is not null && AllDirect(optics))
        {
            try
            {
                generic=new EpbGlazingOpticalProperties("GLAZING-"+EawFingerprint.Short(optics),g??double.NaN,
                    new EpbBidirectionalOpticalProperties(optics.TauEFront!.Value,optics.TauEBack!.Value,optics.RhoEFront!.Value,optics.RhoEBack!.Value),
                    new EpbBidirectionalOpticalProperties(optics.TauVFront!.Value,optics.TauVBack!.Value,optics.RhoVFront!.Value,optics.RhoVBack!.Value),ug,
                    new EpbSourceReference(optics.Source,null,EvidenceStatus:EpbSourceEvidenceStatus.DeclaredProductData),new[]{"Detailed glazing optical override; thermal Uw remains separately owned."});
                generic.Validate();
            }catch(Exception ex){d.Add(EawDiagnosticsFactory.Error("EAW-STGB-WIN-OPT",ex.Message));}
        }
        var fg=ag.HasValue&&af.HasValue?ag.Value/(ag.Value+af.Value):0.70;
        var uw=thermal?.ThermalTransmittanceWattsPerSquareMetreKelvin ?? overrideUw ?? double.NaN;
        var data=new EawWindowConstructionData(n,mode,uw,g??double.NaN,fg,tv,thermal?.Source.Note??glazingSource)
        {
            EpbThermalPerformance=thermal,ThermalTransmittanceSourceKind=thermal?.SourceKind??EpbThermalTransmittanceSourceKind.ProjectOverride,EpbSolarOpticalProperties=generic,
            GlazingAreaSquareMetres=ag,FrameAreaSquareMetres=af,GlassEdgeLengthMetres=lg,ProductWidthMetres=width,ProductHeightMetres=height,FrameWidthMetres=frameWidth,
            GlazingAuthoringMode=mode is "CUSTOM" or "OVERRIDE"?mode:"CATALOG",FramePresetId=framePreset,SpacerId=spacer,
        };
        d.Add(EawDiagnosticsFactory.Info("EAW-STGB-WIN-100",$"Glazing {mode}: Ug={(ug?.ToString("0.###")??"?")}, g={(g?.ToString("0.###")??"?")}, Tv={(tv?.ToString("0.###")??"?")}; Uw={(double.IsFinite(uw)?uw.ToString("0.###"):"UNRESOLVED")}; Fg={fg:0.###}. ψg is internal ISO 10077 product data and is not exposed as a building thermal-bridge input."));
        diagnostics=d;
        return new EawWindowConstruction($"{n}: {mode}; Uw={(double.IsFinite(uw)?uw.ToString("0.###"):"?")}; Ug={(ug?.ToString("0.###")??"?")}; g={(g?.ToString("0.###")??"?")}; Tv={(tv?.ToString("0.###")??"?")}; Fg={fg:0.###}",EawFingerprint.Of(data),d.Any(x=>x.Severity.Equals("Error",StringComparison.OrdinalIgnoreCase))){Data=data};
    }

    private static string MapFrame(string? x)=>(x??"PVC_3_CHAMBER").Trim().ToUpperInvariant() switch
    {
        "PVC_3_CHAMBER"=>"pvc_hollow_profile_three_chambers","PVC_2_CHAMBER"=>"pvc_hollow_profile_two_chambers","PUR_METAL_CORE"=>"pur_metal_core_thickness_ge_5mm",
        var z=>throw new ArgumentOutOfRangeException(nameof(x),z,"Use PVC_3_CHAMBER, PVC_2_CHAMBER or PUR_METAL_CORE.")
    };
    private static string MapSpacer(string? x)=>(x??"THERMALLY_IMPROVED").Trim().ToUpperInvariant() switch{"THERMALLY_IMPROVED"=>"thermally_improved","USUAL_ALUMINIUM_OR_STEEL"=>"usual_aluminium_or_steel",var z=>throw new ArgumentOutOfRangeException(nameof(x),z,"Unknown spacer.")};
    private static string MapEmissivity(string x)=>x.Trim().ToUpperInvariant() switch{"NORMAL" or "E_089" or "UNCOATED_089"=>"0.89","LE_020"=>"<=0.20","LE_015"=>"<=0.15","LE_010"=>"<=0.10","LE_005"=>"<=0.05",var z=>throw new ArgumentOutOfRangeException(nameof(x),z,"Use UNCOATED_089/NORMAL, LE_020, LE_015, LE_010 or LE_005.")};
    private static double InformativeIso52016G(string glazingThermal,string emissivity)=>glazingThermal switch
    {
        "single_glazing"=>0.85,
        "double_glazing"=>emissivity=="0.89"?0.75:0.67,
        "triple_glazing"=>emissivity=="0.89"?0.70:0.50,
        _=>throw new ArgumentOutOfRangeException(nameof(glazingThermal),glazingThermal,"Unsupported glazing type for ISO 52016 informative g authoring default.")
    };
    private static double FrameWidthForFraction(double width,double height,double frameFraction)
    {
        var targetGlazing=(1d-frameFraction)*width*height;
        var b=-2d*(width+height); var c=width*height-targetGlazing;
        var disc=b*b-16d*c; if(disc<0)throw new InvalidOperationException("Reference frame fraction cannot be converted to a rectangular frame width.");
        return (-b-Math.Sqrt(disc))/8d;
    }
    private static bool AllDirect(EawGlazingOpticalOverrideDefinition x)=>new[]{x.TauEFront,x.TauEBack,x.RhoEFront,x.RhoEBack,x.TauVFront,x.TauVBack,x.RhoVFront,x.RhoVBack}.All(v=>v.HasValue);
}
