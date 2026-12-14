namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Table 42 W10/W35 nominal point and Eq. 137 actual interval runtime. Table 58 standard groundwater pump, only for the explicitly declared Table 45 configuration. The COP test boundary still requires evidence of the portion excluded from COP.</summary>
internal sealed record H5056GroundwaterHeatingOnlyAuxiliaryBasis(double NominalThermalPowerKilowatts, double ThermodynamicQualityFactor, IReadOnlyList<double> HeatingRuntimeHours)
{
    public double NominalCop => H5056NormativeEquationKernel.HeatPumpCoefficientOfPerformance(ThermodynamicQualityFactor, 35, 10);
    public double NominalElectricalPowerKilowatts => NominalThermalPowerKilowatts / NominalCop;
    public double StandardPumpPowerKilowatts => H5056NormativeEquationKernel.Table58HeatPumpAuxiliaryPowerKilowatts(NominalElectricalPowerKilowatts, false, true);
}
