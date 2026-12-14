using System.Numerics;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Iso6946;

namespace IVANCALC.Epb.Iso13786;

public sealed class Iso13786DependencyRequiredException : InvalidOperationException
{
    public string RequiredStandardId { get; }
    public Iso13786DependencyRequiredException(string requiredStandardId, string message) : base(message) => RequiredStandardId = requiredStandardId;
}

public static class Iso13786Calculator
{
    public static EpbDynamicThermalPerformance CalculateDetailed(
        EpbOpaqueConstruction construction,
        double periodSeconds,
        double areaSquareMetres = 1.0,
        EpbDynamicComponentUse componentUse = EpbDynamicComponentUse.Envelope,
        EpbHeatFlowDirection heatFlowDirection = EpbHeatFlowDirection.Horizontal,
        EpbDynamicApplicabilityState applicability = EpbDynamicApplicabilityState.PlaneOneDimensional)
    {
        ArgumentNullException.ThrowIfNull(construction);
        construction.Validate();
        if (construction.ScopeKind != EpbConstructionScopeKind.OpaqueBuildingComponent)
            throw new ArgumentException("EN ISO 13786 simplified 1D component route accepts opaque building components; route other component types through their owning standard/model.", nameof(construction));
        Iso13786Equations.RequirePositive(periodSeconds, nameof(periodSeconds));
        Iso13786Equations.RequirePositive(areaSquareMetres, nameof(areaSquareMetres));
        if (applicability is EpbDynamicApplicabilityState.Unknown)
            throw new InvalidOperationException("EN ISO 13786 full 1D transfer-matrix calculation requires an explicit plane/1D applicability assertion. Unknown geometry is fail-closed.");
        if (applicability is EpbDynamicApplicabilityState.NonPlaneOrImportantThermalBridge)
            throw new Iso13786DependencyRequiredException("ISO_10211_PERIODIC_NUMERICAL_ROUTE", "Non-plane components or components with very important thermal bridges require a periodic numerical heat-transfer calculation using ISO 10211 modelling rules; no 2D/3D solver is implemented in Phase 7.5.");

        var diagnostics = new List<string>();
        var layerResults = construction.Layers.Select(layer => BuildLayer(layer, periodSeconds, heatFlowDirection)).ToArray();
        var matrices = layerResults.Select(x => x.TransferMatrix).ToArray();
        var surfaceToSurface = Iso13786Equations.Eq16ComponentMatrix(matrices);
        var reversedSurface = Iso13786Equations.Eq16ComponentMatrix(matrices.Reverse().ToArray());

        var surface = Iso6946Tables.SurfaceResistancesTable7(heatFlowDirection);
        var r1 = surface.Internal;
        var r2 = componentUse == EpbDynamicComponentUse.Envelope ? surface.External : surface.Internal;
        var environment = Iso13786Equations.Eq17EnvironmentMatrix(surfaceToSurface, r1, r2);
        var reversedEnvironment = Iso13786Equations.Eq17EnvironmentMatrix(reversedSurface, r1, r2);

        var (y11,y22)=Iso13786Equations.Eq19ThermalAdmittances(environment);
        var y12=Iso13786Equations.Eq24PeriodicThermalTransmittance(environment);
        var k1=Iso13786Equations.Eq22ArealHeatCapacitySide1(environment,periodSeconds);
        var k2=Iso13786Equations.Eq23ArealHeatCapacitySide2(environment,periodSeconds);
        var c1=Iso13786Equations.Eq9HeatCapacity(areaSquareMetres,k1);
        var c2=Iso13786Equations.Eq9HeatCapacity(areaSquareMetres,k2);
        var u0 = CalculateU0(construction, heatFlowDirection, componentUse, layerResults, r1, r2);
        var f = Iso13786Equations.Eq25DecrementFactor(y12,u0);
        var dt11=Iso13786Equations.Eq20AdmittanceTimeShift(y11,periodSeconds);
        var dt22=Iso13786Equations.Eq20AdmittanceTimeShift(y22,periodSeconds);
        var literal=Iso13786Equations.Eq26LiteralTimeShiftFromZ12(environment,periodSeconds);
        var semantic=Iso13786Equations.PeriodicTransmittanceTimeShiftFromY12(y12,periodSeconds);
        Complex? modified=componentUse==EpbDynamicComponentUse.InternalPartition ? Iso13786Equations.Eq21ModifiedInternalPartitionAdmittance(y11,y12) : null;

        diagnostics.Add("Layer 1 is side 1; for envelope components the authoring adapter must order layers from interior to exterior (ISO 13786 Clause 7.5).");
        diagnostics.Add("Rsi/Rse and air-layer resistance are supplied by the integrated EN ISO 6946 owner; dynamic material λ/ρ/c remain ISO 13786 inputs with their own provenance.");
        diagnostics.Add($"{Iso13786Standard.SourceIssueFormula26}: printed Formula (26) uses arg(Z12), while ISO/TR 52019-2 Annex I reported periodic-transmittance time shifts are consistent with arg(Y12=-1/Z12). Both values are preserved; no undocumented corrigendum is asserted.");
        if (applicability==EpbDynamicApplicabilityState.CurvatureRatioVerified) diagnostics.Add("1D applicability was explicitly verified by the upstream curvature/thickness criterion or equivalent engineering evidence.");

        return new EpbDynamicThermalPerformance(
            Iso13786Standard.StandardId, construction.Id, periodSeconds, areaSquareMetres, componentUse, heatFlowDirection, applicability,
            surfaceToSurface, environment, reversedSurface, reversedEnvironment,
            y11,y22,y12,modified,k1,k2,c1,c2,f,dt11,dt22,literal,semantic,EpbDynamicSourceIssueStatus.SourceAmbiguity,u0,layerResults,
            Iso13786Standard.Source("Clauses 6-8", note:"Full 1D complex transfer-matrix method; corrected 2018-03 edition."), diagnostics);
    }

    public static EpbAnnexCHeatCapacityPerformance CalculateAnnexCEffectiveThickness(
        EpbOpaqueConstruction construction,
        double periodSeconds,
        double areaSquareMetres,
        double thicknessToFirstInsulatingLayerSide1Metres,
        double thicknessToFirstInsulatingLayerSide2Metres,
        EpbHeatFlowDirection heatFlowDirection = EpbHeatFlowDirection.Horizontal,
        EpbDynamicComponentUse componentUse = EpbDynamicComponentUse.Envelope,
        Iso13786ChoiceSet? choices = null,
        double additionalMasslessResistanceSide1 = 0,
        double additionalMasslessResistanceSide2 = 0)
    {
        choices ??= Iso13786ChoiceSet.InformativeAnnexB;
        if (!choices.AllowEffectiveThicknessMethod) throw new InvalidOperationException("Selected ISO 13786 Annex-A/profile choice does not allow the Annex C effective-thickness method.");
        construction.Validate(); Iso13786Equations.RequirePositive(periodSeconds,nameof(periodSeconds)); Iso13786Equations.RequirePositive(areaSquareMetres,nameof(areaSquareMetres));
        Iso13786Equations.RequireNonNegative(thicknessToFirstInsulatingLayerSide1Metres,nameof(thicknessToFirstInsulatingLayerSide1Metres));
        Iso13786Equations.RequireNonNegative(thicknessToFirstInsulatingLayerSide2Metres,nameof(thicknessToFirstInsulatingLayerSide2Metres));
        var totalThickness=construction.Layers.Sum(x=>x.ThicknessMetres);
        var max1=choices.UseTableC1MaximumEffectiveThicknessForAllMaterials ? Iso13786Tables.TableC1MaximumEffectiveThicknessMetres(periodSeconds) : MaterialSpecificMax(construction.Layers[0],periodSeconds);
        var max2=choices.UseTableC1MaximumEffectiveThicknessForAllMaterials ? Iso13786Tables.TableC1MaximumEffectiveThicknessMetres(periodSeconds) : MaterialSpecificMax(construction.Layers[^1],periodSeconds);
        var d1=Math.Min(0.5*totalThickness,Math.Min(thicknessToFirstInsulatingLayerSide1Metres,max1));
        var d2=Math.Min(0.5*totalThickness,Math.Min(thicknessToFirstInsulatingLayerSide2Metres,max2));
        var before1=CapacityWithinThickness(construction.Layers,d1);
        var before2=CapacityWithinThickness(construction.Layers.Reverse().ToArray(),d2);
        var surface=Iso6946Tables.SurfaceResistancesTable7(heatFlowDirection);
        var r1=surface.Internal;
        var r2=componentUse==EpbDynamicComponentUse.Envelope ? surface.External : surface.Internal;
        var eq1=Iso13786Equations.C5EquivalentArealHeatCapacity(before1,periodSeconds,r1,additionalMasslessResistanceSide1);
        var eq2=Iso13786Equations.C5EquivalentArealHeatCapacity(before2,periodSeconds,r2,additionalMasslessResistanceSide2);
        return new EpbAnnexCHeatCapacityPerformance(Iso13786Standard.StandardId,construction.Id,EpbDynamicCalculationMethod.AnnexCEffectiveThickness,periodSeconds,areaSquareMetres,
            before1,before2,eq1,eq2,areaSquareMetres*eq1,areaSquareMetres*eq2,d1,d2,
            Iso13786Standard.Source("Annex C",note:"Normative simplified heat-capacity approximation; not suitable for product characterization."),
            new[]{"Annex C result is a rough estimate and is not appropriate for product characterization.",choices.Basis});
    }

    public static EpbDynamicThermalPerformance CalculateDetailedReversed(EpbOpaqueConstruction construction, double periodSeconds, double areaSquareMetres=1.0, EpbHeatFlowDirection direction=EpbHeatFlowDirection.Horizontal)
    {
        var reversed=new EpbOpaqueConstruction(construction.Id+"-REVERSED",construction.Name+" (reversed)",construction.Layers.Reverse().ToArray(),construction.Source){ScopeKind=construction.ScopeKind};
        return CalculateDetailed(reversed,periodSeconds,areaSquareMetres,EpbDynamicComponentUse.Envelope,direction,EpbDynamicApplicabilityState.PlaneOneDimensional);
    }

    private static EpbDynamicLayerResult BuildLayer(IEpbConstructionLayer layer, double periodSeconds, EpbHeatFlowDirection direction)
    {
        switch(layer)
        {
            case EpbMaterialLayer m:
                m.Validate();
                if (m.ThermalProperty.DesignThermalConductivityWattsPerMetreKelvin is not { } lambda)
                    throw new InvalidOperationException($"Layer '{m.Name}' has only an R-value. EN ISO 13786 Clause 6.3/Table 4 and Formula (14) require design thermal conductivity λ; λ is not inferred from a possibly product-level R-value.");
                if (m.DynamicProperty is not { } dyn)
                    throw new InvalidOperationException($"Layer '{m.Name}' is missing density ρ and/or specific heat capacity c required by EN ISO 13786 Table 4.");
                dyn.Validate();
                var delta=Iso13786Equations.Eq11PeriodicPenetrationDepth(periodSeconds,lambda,dyn.DensityKilogramsPerCubicMetre,dyn.SpecificHeatCapacityJoulesPerKilogramKelvin);
                var xi=Iso13786Equations.Eq13ThicknessRatio(m.ThicknessMetres,delta);
                var matrix=Iso13786Equations.Eq14HomogeneousLayerMatrix(m.ThicknessMetres,lambda,delta);
                return new(m.Id,m.Name,m.Kind,delta,xi,m.ThicknessMetres/lambda,matrix,m.Source);
            case EpbAirLayer air:
                air.Validate();
                if (air.VentilationKind != EpbAirLayerVentilationKind.Unventilated)
                    throw new InvalidOperationException("EN ISO 13786 Formula (15) is for a plane air cavity represented by Ra. The current source-closed adapter accepts only unventilated serial air layers resolved by ISO 6946; ventilated cavities require their owning whole-component route.");
                if (!air.SimplifiedTableApplicabilityConfirmed) throw new InvalidOperationException("Air-layer Table-8 applicability must be confirmed before ISO 6946 Ra can feed ISO 13786 Formula (15).");
                if (air.SurfaceEmissivity1 < .8 || air.SurfaceEmissivity2 < .8) throw new InvalidOperationException("Low-emissivity air-space Ra requires the ISO 6946 Annex-D detailed air-space route; the current typed air-layer payload does not carry a pre-resolved detailed Ra.");
                var ra=Iso6946Tables.StillAirLayerResistanceTable8(air.ThicknessMetres*1000.0,direction);
                return new(air.Id,air.Name,air.Kind,null,null,ra,Iso13786Equations.Eq15AirLayerMatrix(ra),air.Source);
            default: throw new NotSupportedException($"Unsupported construction layer type {layer.GetType().FullName}.");
        }
    }

    private static double CalculateU0(EpbOpaqueConstruction construction,EpbHeatFlowDirection direction,EpbDynamicComponentUse use,IReadOnlyList<EpbDynamicLayerResult> layers,double r1,double r2)
    {
        if (use==EpbDynamicComponentUse.Envelope)
            return Iso6946Calculator.CalculateOpaqueConstruction(construction,Iso6946ChoiceSet.InformativeAnnexB).For(direction).ThermalTransmittanceWattsPerSquareMetreKelvin;
        var total=r1+r2+layers.Sum(x=>x.ThermalResistanceSquareMetreKelvinPerWatt);
        return 1.0/total;
    }

    private static double MaterialSpecificMax(IEpbConstructionLayer layer,double periodSeconds)
    {
        if (layer is not EpbMaterialLayer m || m.DynamicProperty is not { } d || m.ThermalProperty.DesignThermalConductivityWattsPerMetreKelvin is not { } lambda)
            throw new InvalidOperationException("Formula (C.3) material-specific dT,max requires a material layer with explicit λ, ρ and c adjacent to the surface.");
        return Iso13786Equations.C3MaximumEffectiveThickness(periodSeconds,lambda,d.DensityKilogramsPerCubicMetre,d.SpecificHeatCapacityJoulesPerKilogramKelvin);
    }

    private static double CapacityWithinThickness(IReadOnlyList<IEpbConstructionLayer> layers,double effectiveThickness)
    {
        double remaining=effectiveThickness,sum=0;
        foreach(var layer in layers)
        {
            if (remaining<=1e-15) break;
            var part=Math.Min(layer.ThicknessMetres,remaining);
            if (layer is EpbMaterialLayer m)
            {
                if (m.DynamicProperty is not { } dyn) throw new InvalidOperationException($"Layer '{m.Name}' lacks ρ/c required by Annex C Formula (C.4).");
                sum+=part*dyn.DensityKilogramsPerCubicMetre*dyn.SpecificHeatCapacityJoulesPerKilogramKelvin;
            }
            remaining-=part;
        }
        return sum;
    }
}
