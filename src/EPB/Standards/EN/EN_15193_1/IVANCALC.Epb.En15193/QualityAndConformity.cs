using System;
using System.Collections.Generic;
using System.Linq;
using static Ivancalc.Epb.En15193.InputGuard;
namespace Ivancalc.Epb.En15193;

public sealed record SoftwareEvidenceGate(string Method,IReadOnlyDictionary<string,bool> Requirements,
    IReadOnlyList<string> MissingEvidence,IReadOnlyList<string> Observations,bool Pass,string Status,bool CertificationClaim);

/// <summary>Clause 9/10 SOFTWARE evidence checks only; never claims official certification.</summary>
public static class LightingEvidence
{
    private static void Method(string m)
    {
        if(m is not ("method1" or "method2" or "method3"))throw new ArgumentException("Unknown EN 15193-1 method");
    }
    private static bool Required(bool? value,string key)
        => value??throw new ArgumentException("Required supplied evidence: "+key);
    public static SoftwareEvidenceGate AssessQualityControl(string method,double annualEnergyKwh,
        bool calculationOrMeasurementMethodDocumented,bool? partialFactorTolerancesDocumented=null,
        bool? derivationAssumptionsDocumented=null,bool? meterClassCConfirmed=null,bool? meterCircuitCorrectnessConfirmed=null)
    {
        Method(method);Nonnegative(annualEnergyKwh,nameof(annualEnergyKwh));
        var req=new Dictionary<string,bool>{["calculation_or_measurement_method_documented"]=calculationOrMeasurementMethodDocumented,["annual_energy_reported"]=true};
        var observations=new List<string>();
        if(method=="method1")
        {
            req["partial_factor_tolerances_documented"]=Required(partialFactorTolerancesDocumented,nameof(partialFactorTolerancesDocumented));
            req["derivation_assumptions_documented"]=Required(derivationAssumptionsDocumented,nameof(derivationAssumptionsDocumented));
        }
        else if(method=="method3")
        {
            req["meter_class_c_confirmed"]=Required(meterClassCConfirmed,nameof(meterClassCConfirmed));
            if(meterCircuitCorrectnessConfirmed!=true)
                observations.Add("Clause 9.3 notes that result quality depends on correct lighting-meter circuit coverage; confirmation was not supplied.");
        }
        var missing=req.Where(x=>!x.Value).Select(x=>x.Key).ToArray();
        return new(method,req,missing,observations,missing.Length==0,
            missing.Length==0?"PASS_SOFTWARE_QUALITY_EVIDENCE":"INCOMPLETE_QUALITY_EVIDENCE",false);
    }
    public static SoftwareEvidenceGate AssessConformity(string method,
        bool? correctProductsInstalled=null,bool? wiringAndConnectionsCorrect=null,bool? systemOperatesAsDesign=null,
        bool? energyMeasurementCheckCompleted=null,bool? maintenanceInspectionCyclePlanDocumented=null,
        bool maintenanceCycleDue=false,bool? maintenanceInspectionCompleted=null,
        bool? method1ComprehensiveCalculationCompleted=null,bool? clause8MeasurementVerificationCompleted=null)
    {
        Method(method);var req=new Dictionary<string,bool>();
        if(method=="method1")
        {
            req["correct_products_installed"]=Required(correctProductsInstalled,nameof(correctProductsInstalled));
            req["wiring_and_connections_correct"]=Required(wiringAndConnectionsCorrect,nameof(wiringAndConnectionsCorrect));
            req["system_operates_as_design"]=Required(systemOperatesAsDesign,nameof(systemOperatesAsDesign));
            req["energy_measurement_check_completed"]=Required(energyMeasurementCheckCompleted,nameof(energyMeasurementCheckCompleted));
            req["maintenance_inspection_cycle_plan_documented"]=Required(maintenanceInspectionCyclePlanDocumented,nameof(maintenanceInspectionCyclePlanDocumented));
            if(maintenanceCycleDue)req["maintenance_inspection_completed"]=Required(maintenanceInspectionCompleted,nameof(maintenanceInspectionCompleted));
        }
        else if(method=="method2")
            req["method1_comprehensive_calculation_completed"]=Required(method1ComprehensiveCalculationCompleted,nameof(method1ComprehensiveCalculationCompleted));
        else req["clause8_measurement_verification_completed"]=Required(clause8MeasurementVerificationCompleted,nameof(clause8MeasurementVerificationCompleted));
        var missing=req.Where(x=>!x.Value).Select(x=>x.Key).ToArray();
        return new(method,req,missing,Array.Empty<string>(),missing.Length==0,
            missing.Length==0?"PASS_SOFTWARE_CONFORMITY_EVIDENCE":"INCOMPLETE_CONFORMITY_EVIDENCE",false);
    }
}
