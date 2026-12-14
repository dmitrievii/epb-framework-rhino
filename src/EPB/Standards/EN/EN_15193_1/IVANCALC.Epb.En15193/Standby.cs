using System;
using System.Collections.Generic;
using System.Linq;
using static Ivancalc.Epb.En15193.InputGuard;

namespace Ivancalc.Epb.En15193;

public static class LightingStandby
{
    // Eq. 2
    public static double EmergencyStandbyPowerW(IEnumerable<double> emergencyStandbyPowersW)
        => Values(emergencyStandbyPowersW,nameof(emergencyStandbyPowersW)).Sum();
    // Eq. 3
    public static double ControlStandbyPowerW(IEnumerable<double> controlStandbyPowersW)
        => Values(controlStandbyPowersW,nameof(controlStandbyPowersW)).Sum();
    // Eq. 11
    public static double StandbyEnergyKwh(IEnumerable<double> controlStandbyPowersW,IEnumerable<double> timeStepHours,
        IEnumerable<double> emergencyStandbyPowersW,IEnumerable<double> emergencyChargingHours)
    {
        var pc=Values(controlStandbyPowersW,nameof(controlStandbyPowersW));var ts=Values(timeStepHours,nameof(timeStepHours));
        var pe=Values(emergencyStandbyPowersW,nameof(emergencyStandbyPowersW));var te=Values(emergencyChargingHours,nameof(emergencyChargingHours));
        SameLength(pc,ts,pe,te);double total=0;
        for(int i=0;i<pc.Length;i++)total+=pc[i]*ts[i]+pe[i]*te[i];
        return total/1000.0;
    }
    // Eq. H.1
    public static double AnnexHEmergencyStandbyPowerW(IEnumerable<double> emergencyLuminaireChargingPowersW)
        => Values(emergencyLuminaireChargingPowersW,nameof(emergencyLuminaireChargingPowersW)).Sum();
    // Eq. H.2
    public static double AnnexHControlStandbyPowerW(IEnumerable<double> luminaireControlStandbyPowersW)
        => Values(luminaireControlStandbyPowersW,nameof(luminaireControlStandbyPowersW)).Sum();
    // Eq. H.3
    public static double AnnexHEmergencyChargingHours(double timeStepHoursH,double emergencyTestHoursH)
    {
        var ts=Nonnegative(timeStepHoursH,nameof(timeStepHoursH));var t=Nonnegative(emergencyTestHoursH,nameof(emergencyTestHoursH));
        if(t>ts)throw new ArgumentOutOfRangeException(nameof(emergencyTestHoursH));return ts-t;
    }
    // Eq. H.4
    public static double AnnexHStandbyEnergyKwh(double controlStandbyPowerW,double timeStepHoursH,
        double emergencyStandbyPowerW,double emergencyChargingHoursH)
    {
        var pc=Nonnegative(controlStandbyPowerW,nameof(controlStandbyPowerW));var ts=Nonnegative(timeStepHoursH,nameof(timeStepHoursH));
        var pe=Nonnegative(emergencyStandbyPowerW,nameof(emergencyStandbyPowerW));var te=Nonnegative(emergencyChargingHoursH,nameof(emergencyChargingHoursH));
        if(te>ts)throw new ArgumentOutOfRangeException(nameof(emergencyChargingHoursH));
        return (pc*ts+pe*te)/1000.0;
    }
    public static double AnnexHAnnualStandbyEnergyKwh(double controlStandbyPowerW,double annualHoursH,
        double emergencyStandbyPowerW,double annualEmergencyChargingHoursH)
    {
        var pc=Nonnegative(controlStandbyPowerW,nameof(controlStandbyPowerW));var ty=Nonnegative(annualHoursH,nameof(annualHoursH));
        var pe=Nonnegative(emergencyStandbyPowerW,nameof(emergencyStandbyPowerW));var te=Nonnegative(annualEmergencyChargingHoursH,nameof(annualEmergencyChargingHoursH));
        if(Math.Abs(ty-8760)>1e-9)throw new ArgumentOutOfRangeException(nameof(annualHoursH),"Source defines t_y=8760");
        if(te>ty)throw new ArgumentOutOfRangeException(nameof(annualEmergencyChargingHoursH));return (pc*ty+pe*te)/1000.0;
    }
}
