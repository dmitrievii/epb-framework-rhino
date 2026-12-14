using IVANCALC.Epb.Core.Building;

namespace IVANCALC.Epb.Iso52022;
public static class Iso52022Reporting
{
    public static double Report3(double value)=>Math.Round(value,3,MidpointRounding.AwayFromZero);
    public static double Report2(double value)=>Math.Round(value,2,MidpointRounding.AwayFromZero);
    public static IReadOnlyDictionary<string,double> Table4(Iso52022DetailedResult result)=>new Dictionary<string,double>
    {
        ["tau_e"]=Report3(result.Performance.DirectSolarTransmittance),
        ["g_th"]=Report3(result.Performance.ThermalRadiationFactor!.Value),
        ["g_c"]=Report3(result.Performance.ConvectionFactor!.Value),
        ["g_v"]=Report3(result.Performance.VentilationFactor!.Value),
        ["q_i_factor"]=Report3(result.Performance.SecondaryInternalHeatTransferFactor),
        ["g_tot"]=Report2(result.Performance.TotalSolarEnergyTransmittance),
        ["tau_v_tot"]=Report2(result.Performance.TotalVisibleTransmittance),
    };
}
