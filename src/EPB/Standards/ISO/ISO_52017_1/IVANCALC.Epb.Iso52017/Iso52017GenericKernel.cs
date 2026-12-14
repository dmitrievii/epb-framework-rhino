namespace IVANCALC.Epb.Iso52017;

/// <summary>Native generic transient equation kernels for ISO 52017-1 Formulae (1)-(34). No application-standard simplifications are introduced here.</summary>
public static class Iso52017GenericKernel
{
    public const double StefanBoltzmann = 5.670e-8;
    public const double LatentHeatVaporizationJPerKg = 2.466e6;

    public static double Eq1OperativeTemperature(double airFraction,double airC,double meanRadiantC) => FiniteFraction(airFraction)*Finite(airC)+(1-FiniteFraction(airFraction))*Finite(meanRadiantC);
    public static double Eq2MeanRadiantTemperature(IReadOnlyList<double> surfaceTemperaturesC,IReadOnlyList<double> areasM2)
    {
        Same(surfaceTemperaturesC,areasM2); var den=areasM2.Sum(Pos); if(!(den>0)) throw new ArgumentOutOfRangeException(nameof(areasM2));
        var num=0d; for(var i=0;i<areasM2.Count;i++) num+=Finite(surfaceTemperaturesC[i])*Pos(areasM2[i]); return num/den;
    }
    public static double Eq3SensibleAirBalanceResidual(IReadOnlyList<double> areas,IReadOnlyList<double> convectiveSurfaceFluxes,double ventilationW,double internalConvectiveW,double loadConvectiveW,double solarToAirW,double ventilatedLayerW,double thermalBridgeW,double cpAir,double rhoAir,double volume,double dThetaDt)
    {
        Same(areas,convectiveSurfaceFluxes); var lhs=0d; for(var i=0;i<areas.Count;i++) lhs+=Pos(areas[i])*Finite(convectiveSurfaceFluxes[i]);
        lhs+=Finite(ventilationW)+Finite(internalConvectiveW)+Finite(loadConvectiveW)+Finite(solarToAirW)+Finite(ventilatedLayerW)+Finite(thermalBridgeW);
        return lhs-Pos(cpAir)*Pos(rhoAir)*Pos(volume)*Finite(dThetaDt);
    }
    public static double Eq4InternalSurfaceBalanceResidual(double qLr,double qSol,double qC,double qCd,double qIntRad,double qLoadRad) => Finite(qLr)+Finite(qSol)+Finite(qC)+Finite(qCd)+Finite(qIntRad)+Finite(qLoadRad);
    public static double Eq5InternalRadiativeGainFlux(double phiIntRadW,double totalInternalAreaM2) => Finite(phiIntRadW)/Pos(totalInternalAreaM2);
    public static double Eq6RadiativeLoadFlux(double phiLoadRadW,double totalInternalAreaM2) => Finite(phiLoadRadW)/Pos(totalInternalAreaM2);
    public static double Eq7SolidLayerInterfaceResidual(double qCdPrev,double qCdNext,double qSol) => Finite(qCdPrev)+Finite(qCdNext)+Finite(qSol);
    public static double Eq8AirLayerSurfaceResidual(double qC,double qLr,double qCd,double qSol) => Finite(qC)+Finite(qLr)+Finite(qCd)+Finite(qSol);
    public static double Eq9ExternalSurfaceResidual(double qLr,double qSol,double qC,double qCd) => Finite(qLr)+Finite(qSol)+Finite(qC)+Finite(qCd);
    public static double[] Eq10SolveGlobalSystem(double[,] coefficientMatrix,double[] knownTerms) => Solve(coefficientMatrix,knownTerms);
    public static double Eq11ConductionFlux(double thermalConductivity,double temperatureGradientNormal) => -Pos(thermalConductivity)*Finite(temperatureGradientNormal);
    public static double Eq12TransientHeatEquationResidual(double thermalConductivity,double d2ThetaDx2,double d2ThetaDy2,double d2ThetaDz2,double sourceWm3,double density,double specificHeat,double dThetaDt) => Pos(thermalConductivity)*(Finite(d2ThetaDx2)+Finite(d2ThetaDy2)+Finite(d2ThetaDz2))+Finite(sourceWm3)-Pos(density)*Pos(specificHeat)*Finite(dThetaDt);
    public static double Eq13SurfaceConvectiveFlux(double hC,double surfaceC,double airC) => Pos(hC)*(Finite(surfaceC)-Finite(airC));
    public static double Eq14UnventilatedAirLayerFlux(double conductance,double deltaK) => NonNeg(conductance)*Finite(deltaK);
    public static double Eq15VentilatedAirLayerToZone(double massFlowKgS,double cpAir,double leavingC,double zoneC) => NonNeg(massFlowKgS)*Pos(cpAir)*(Finite(leavingC)-Finite(zoneC));
    public static (double First,double Second) Eq16VentilatedLayerSurfaceFlows(double hA,double area,double firstC,double secondC,double equivalentAirC) => (Pos(hA)*Pos(area)*(Finite(firstC)-Finite(equivalentAirC)),Pos(hA)*Pos(area)*(Finite(secondC)-Finite(equivalentAirC)));
    public static double Eq17ThermalBridgeHeatFlow(double hTb,double internalC,double externalC) => NonNeg(hTb)*(Finite(internalC)-Finite(externalC));
    public static double Eq18ThermalBridgeCoefficient(IReadOnlyList<double> lengths,IReadOnlyList<double> psi,IReadOnlyList<double>? chi=null)
    {
        Same(lengths,psi); var h=0d; for(var i=0;i<lengths.Count;i++)h+=NonNeg(lengths[i])*Finite(psi[i]); if(chi is not null)foreach(var x in chi)h+=Finite(x); return h;
    }
    public static double Eq19OpaqueExternalShortwave(double absorptance,double sunlitFactor,double directWm2,double diffuseWm2) => FiniteFraction(absorptance)*FiniteFraction(sunlitFactor)*(NonNeg(directWm2)+NonNeg(diffuseWm2));
    public static double Eq20SunlitFactor(double sunlitArea,double totalArea) => NonNeg(sunlitArea)/Pos(totalArea);
    public static double Eq21OpaqueInternalShortwave(double distributionFactor,double solarToAirFactor,double solarLossFactor,double phiDirect,double phiDiffuse,double area) => FiniteFraction(distributionFactor)*(1-FiniteFraction(solarToAirFactor))*(1-FiniteFraction(solarLossFactor))*(NonNeg(phiDirect)+NonNeg(phiDiffuse))/Pos(area);
    public static double Eq22DirectSolarEntering(IReadOnlyList<double> directIrradiance,IReadOnlyList<double> directTransmittance,IReadOnlyList<double> sunlitArea)
    { Same(directIrradiance,directTransmittance); Same(directIrradiance,sunlitArea); var s=0d;for(var i=0;i<directIrradiance.Count;i++)s+=NonNeg(directIrradiance[i])*FiniteFraction(directTransmittance[i])*NonNeg(sunlitArea[i]);return s; }
    public static double Eq23DiffuseSolarEntering(IReadOnlyList<double> diffuseIrradiance,IReadOnlyList<double> diffuseTransmittance,IReadOnlyList<double> area)
    { Same(diffuseIrradiance,diffuseTransmittance); Same(diffuseIrradiance,area); var s=0d;for(var i=0;i<diffuseIrradiance.Count;i++)s+=NonNeg(diffuseIrradiance[i])*FiniteFraction(diffuseTransmittance[i])*NonNeg(area[i]);return s; }
    public static double Eq24TransparentAbsorbedShortwave(double equivalentAbsorptance,double direct,double sunlitFactor,double diffuse) => FiniteFraction(equivalentAbsorptance)*(NonNeg(direct)*FiniteFraction(sunlitFactor)+NonNeg(diffuse));
    public static double Eq25SolarToAir(double solarToAirFactor,double solarLossFactor,double phiDirect,double phiDiffuse) => FiniteFraction(solarToAirFactor)*(1-FiniteFraction(solarLossFactor))*(NonNeg(phiDirect)+NonNeg(phiDiffuse));
    public static double Eq26ExternalLongwaveFlux(double hLr,double surfaceC,double externalAirC,double skyCorrection) => Pos(hLr)*(Finite(externalAirC)-Finite(surfaceC))-Finite(skyCorrection);
    public static double Eq27ExternalLongwaveCoefficient(double emissivity,double externalAirK,double surfaceK,double sigma=StefanBoltzmann) => 4*FiniteFraction(emissivity)*Pos(sigma)*Math.Pow((Pos(externalAirK)+Pos(surfaceK))/2.0,3);
    public static double Eq28SkyCorrection(double skyViewFactor,double emissivity,double externalAirK,double skyK,double sigma=StefanBoltzmann) => FiniteFraction(skyViewFactor)*4*FiniteFraction(emissivity)*Pos(sigma)*Math.Pow((Pos(externalAirK)+Pos(skyK))/2.0,3)*(Pos(externalAirK)-Pos(skyK));
    public static double Eq29InternalLongwaveFlux(IReadOnlyList<double> viewFactors,IReadOnlyList<double> radiosities,double ownRadiosity)
    { Same(viewFactors,radiosities);var s=0d;for(var i=0;i<viewFactors.Count;i++)s+=FiniteFraction(viewFactors[i])*Finite(radiosities[i]);return s-Finite(ownRadiosity); }
    public static double Eq30Radiosity(double reflectance,IReadOnlyList<double> viewFactors,IReadOnlyList<double> radiosities,double emissivity,double surfaceTemperatureK,double sigma=StefanBoltzmann)
    { Same(viewFactors,radiosities);var incident=0d;for(var i=0;i<viewFactors.Count;i++)incident+=FiniteFraction(viewFactors[i])*Finite(radiosities[i]);return FiniteFraction(reflectance)*incident+FiniteFraction(emissivity)*Pos(sigma)*Math.Pow(Pos(surfaceTemperatureK),4); }
    public static double Eq31AirLayerLongwaveFlux(double conductance,double deltaK) => NonNeg(conductance)*Finite(deltaK);
    public static double Eq32VentilationSensible(double cpAir,double rhoAir,double volumeFlowM3S,double supplyC,double internalC) => Pos(cpAir)*Pos(rhoAir)*NonNeg(volumeFlowM3S)*(Finite(supplyC)-Finite(internalC));
    public static double Eq33VentilationLatent(double rhoAir,double latentHeat,double volumeFlowM3S,double supplyMoisture,double internalMoisture) => Pos(rhoAir)*Pos(latentHeat)*NonNeg(volumeFlowM3S)*(NonNeg(supplyMoisture)-NonNeg(internalMoisture));
    public static double Eq34MoistureBalanceResidual(double rhoDryAir,double volumeFlowM3S,double supplyMoisture,double internalMoisture,double internalProductionKgS,double absorptionKgS,double humidificationLoadKgS,double internalVolumeM3,double dMoistureDt) =>
        Pos(rhoDryAir)*NonNeg(volumeFlowM3S)*(NonNeg(supplyMoisture)-NonNeg(internalMoisture))+Finite(internalProductionKgS)-Finite(absorptionKgS)+Finite(humidificationLoadKgS)-Pos(rhoDryAir)*Pos(internalVolumeM3)*Finite(dMoistureDt);

    private static double[] Solve(double[,] matrix,double[] rhs)
    {
        if(matrix.GetLength(0)!=matrix.GetLength(1)||matrix.GetLength(0)!=rhs.Length)throw new ArgumentException("Square matrix size must match RHS.");
        var n=rhs.Length;var a=(double[,])matrix.Clone();var b=(double[])rhs.Clone();
        for(var k=0;k<n;k++){var p=k;var max=Math.Abs(a[k,k]);for(var i=k+1;i<n;i++){var v=Math.Abs(a[i,k]);if(v>max){max=v;p=i;}}if(max<1e-14)throw new InvalidOperationException("Singular system.");if(p!=k){for(var j=k;j<n;j++)(a[k,j],a[p,j])=(a[p,j],a[k,j]);(b[k],b[p])=(b[p],b[k]);}for(var i=k+1;i<n;i++){var f=a[i,k]/a[k,k];for(var j=k;j<n;j++)a[i,j]-=f*a[k,j];b[i]-=f*b[k];}}
        var x=new double[n];for(var i=n-1;i>=0;i--){var s=b[i];for(var j=i+1;j<n;j++)s-=a[i,j]*x[j];x[i]=s/a[i,i];}return x;
    }
    private static void Same<T,U>(IReadOnlyList<T> a,IReadOnlyList<U> b){if(a.Count!=b.Count||a.Count==0)throw new ArgumentException("Series must have equal non-zero length.");}
    private static double Finite(double x){if(!double.IsFinite(x))throw new ArgumentOutOfRangeException(nameof(x));return x;}
    private static double Pos(double x){if(!(x>0)||!double.IsFinite(x))throw new ArgumentOutOfRangeException(nameof(x));return x;}
    private static double NonNeg(double x){if(x<0||!double.IsFinite(x))throw new ArgumentOutOfRangeException(nameof(x));return x;}
    private static double FiniteFraction(double x){if(x<0||x>1||!double.IsFinite(x))throw new ArgumentOutOfRangeException(nameof(x));return x;}
}
