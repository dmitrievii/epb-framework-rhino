using System.Globalization;
using System.Numerics;
using System.Text;
using IVANCALC.Epb.Core.Building;

namespace IVANCALC.Epb.Iso13786;

public static class Iso13786Reporting
{
    public static string Summary(EpbDynamicThermalPerformance p)
    {
        var sb=new StringBuilder();
        sb.AppendLine("EN ISO 13786 — dynamic thermal characteristics");
        sb.AppendLine($"Period: {F(p.PeriodSeconds/3600.0)} h | use: {p.ComponentUse} | heat flow: {p.HeatFlowDirection}");
        sb.AppendLine("Period semantics: sinusoidal component-property period; not the timestep of the AT2025 calculation engine.");
        sb.AppendLine($"κ1={F(p.ArealHeatCapacitySide1JoulesPerSquareMetreKelvin/1000.0)} kJ/(m²K); κ2={F(p.ArealHeatCapacitySide2JoulesPerSquareMetreKelvin/1000.0)} kJ/(m²K)");
        sb.AppendLine($"|Y11|={F(Complex.Abs(p.ThermalAdmittanceSide1WattsPerSquareMetreKelvin))}; |Y22|={F(Complex.Abs(p.ThermalAdmittanceSide2WattsPerSquareMetreKelvin))}; |Y12|={F(Complex.Abs(p.PeriodicThermalTransmittanceWattsPerSquareMetreKelvin))} W/(m²K)");
        sb.AppendLine($"f={F(p.DecrementFactor)}; semantic Δtf={F(p.PeriodicTransmittanceSemanticTimeShiftSeconds/3600.0)} h; literal Formula(26)={F(p.Formula26LiteralTimeShiftSeconds/3600.0)} h");
        sb.AppendLine($"U0={F(p.SteadyStateThermalTransmittanceU0WattsPerSquareMetreKelvin)} W/(m²K) (ISO 6946, no linear/point thermal bridges)");
        sb.Append($"Time-shift source status: {p.TimeShiftSourceIssueStatus} / {Iso13786Standard.SourceIssueFormula26}");
        return sb.ToString();
    }

    private static string F(double x)=>x.ToString("0.###",CultureInfo.InvariantCulture);
}
