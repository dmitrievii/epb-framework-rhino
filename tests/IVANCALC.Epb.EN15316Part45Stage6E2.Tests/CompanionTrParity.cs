using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text.Json;
using IVANCALC.Epb.Core.TechnicalSystems;
using E = IVANCALC.Epb.Core.TechnicalSystems.En15316Part45NumericalDistrictEnergy;

/// <summary>Independent C# replay of all 64 Python v1.0 companion-TR Annex B validation fixture entries.
/// Expected results are numeric outputs produced by the independently authored Python v1.0 package;
/// the separate source-displayed reference values and precision accompany every fixture.</summary>
internal static class CompanionTrParity
{
    private static readonly En15316Part45FactorsSource Source = En15316Part45FactorsSource.SupplierVerifiedSystemSpecific;
    private static En15316Part45NumericalCarrierInput[] In(double[] energies, double[] weights) =>
        energies.Select((e,i)=>new En15316Part45NumericalCarrierInput(
            new En15316Part45Factor("TR-INPUT-"+i, weights[i],0,weights[i],0,Source,"TR:ANNEX-B"),
            e,"TR:MEASURED-INPUT-"+i)).ToArray();
    private static double Single(double[] energies,double[] weights,double delivered)
        => E.SingleOutputWeightedFactor(In(energies,weights),delivered,x=>x.NonRenewablePrimary);
    private static double Multi(double[] energies,double[] weights,double delivered,double export,double exportFactor)
        => E.MultiOutputWeightedFactor(In(energies,weights),delivered,
            new[]{new En15316Part45NumericalExport("TR-EXPORT",export,"TR:EXPORT",exportFactor,0,exportFactor,0)},
            x=>x.NonRenewablePrimary,x=>x.NonRenewablePrimaryExportFactor);
    private static void Put(Dictionary<string,double> values,string key,double value)
    {
        if(!values.TryAdd("CEN-TR-15316-6-8-"+key,value))throw new Exception("Duplicate parity entry: "+key);
    }
    public static void Run(Action<bool,string> check)
    {
        var d=new Dictionary<string,double>(StringComparer.Ordinal);
        // B.1-B.3: explicit standard-carrier factors, no national defaults.
        Put(d,"B1-FPNREN",Single(new[]{414.0,3.6},new[]{1.1,2.3},345));
        Put(d,"B1-FPTOT",Single(new[]{414.0,3.6},new[]{1.1,2.5},345));
        Put(d,"B1-FCO2",Single(new[]{414.0,3.6},new[]{.08,.117},345));
        var oil=8000*.86*11.9/1_000_000.0;
        var gas=4_605_000*10.0/1_000_000.0;
        Put(d,"B2-FPNREN",Multi(new[]{oil,gas},new[]{1.1,1.1},30,9,2.5));
        Put(d,"B2-FCO2",Multi(new[]{oil,gas},new[]{290.0,220.0},30,9,480));
        Put(d,"B3A-FPNREN",Single(new[]{3.75,.104},new[]{.2,2.3},1));
        Put(d,"B3A-FPTOT",Single(new[]{3.75,.104},new[]{1.2,2.5},1));
        Put(d,"B3A-FCO2",Single(new[]{3.75,.104},new[]{.011,.117},1));
        Put(d,"B3B-FPNREN",Single(new[]{2.6},new[]{.4},1));
        Put(d,"B3B-FPTOT",Single(new[]{2.6},new[]{1.4},1));
        // B.4: explicit sigma and mixed mode.
        var b4=new En15316Part45ChpNumericalInput(49.4,5.4,5.4,20.2,
            NonCogenerationElectricEfficiency:.42,FullCogenerationElectricityToHeatRatio:.63,
            ReferenceTotalEfficiency:.8);
        var b4r=E.CalculateChp(b4,En15316Part45ChpAllocation.NotApplicable);
        Put(d,"B4-ETA-CHP-TOT",b4r.ChpTotalEfficiency);
        Put(d,"B4-EEL-CM",b4r.CogenerationElectricityKWh!.Value);
        Put(d,"B4-EEL-NCM",b4r.NonCogenerationElectricityKWh!.Value);
        Put(d,"B4-EIN-CM",b4r.CogenerationFuelKWh!.Value);
        // B.5 full cogeneration; reference example reports downstream values using its DISPLAYED
        // allocation factor (e.g. 0.25 rather than its unrounded 0.251060820368).
        var b5=new En15316Part45ChpNumericalInput(2,1,1,.6,
            NonCogenerationElectricEfficiency:.375,ReferenceHeatEfficiency:.9,
            ReferenceElectricEfficiency:.4,AmbientKelvin:282,HeatSupplyKelvin:353,
            MeasuredFullCogenerationMode:true);
        var bonus=E.CalculateChp(b5,En15316Part45ChpAllocation.PowerBonusHeatOnly);
        Put(d,"B5-POWER-BONUS-FPNREN-T",Multi(new[]{bonus.CogenerationFuelKWh!.Value},new[]{.4},1,bonus.CogenerationElectricityKWh!.Value,2.5));
        Put(d,"B5-POWER-BONUS-FPTOT-T",Multi(new[]{bonus.CogenerationFuelKWh!.Value},new[]{1.4},1,bonus.CogenerationElectricityKWh!.Value,2.5));
        var pls=E.CalculateChp(b5,En15316Part45ChpAllocation.PowerLossSimpleHeatOnly);
        var loss=pls.ElectricityPowerLossKWh!.Value;
        Put(d,"B5-PLS-DELTA-EEL",loss);
        Put(d,"B5-PLS-FPNREN-T",Single(new[]{loss},new[]{2.5},1));
        Put(d,"B5-PLS-FPTOT-T",Single(new[]{loss},new[]{2.5},1));
        void Rows(string name,En15316Part45ChpAllocation method,double displayedAlpha)
        {
            var r=E.CalculateChp(b5,method);
            Put(d,"B5-"+name+"-ALPHA-T",r.HeatAllocationFraction!.Value);
            var ht=2*displayedAlpha;
            var el=2*(1-displayedAlpha);
            Put(d,"B5-"+name+"-EIN-T",ht);
            Put(d,"B5-"+name+"-FPNREN-T",Single(new[]{ht},new[]{.4},1));
            Put(d,"B5-"+name+"-FPTOT-T",Single(new[]{ht},new[]{1.4},1));
            Put(d,"B5-"+name+"-EIN-EL",el);
            Put(d,"B5-"+name+"-FPNREN-EL",Single(new[]{el},new[]{.4},.6));
            Put(d,"B5-"+name+"-FPTOT-EL",Single(new[]{el},new[]{1.4},.6));
        }
        Rows("POWER-LOSS",En15316Part45ChpAllocation.PowerLossHeatAndElectricity,.2);
        Rows("CARNOT",En15316Part45ChpAllocation.CarnotHeatAndElectricity,.25);
        Rows("ALT-PROD",En15316Part45ChpAllocation.AlternativeProductionHeatAndElectricity,.43);
        Rows("RESIDUAL",En15316Part45ChpAllocation.ResidualHeatHeatAndElectricity,.25);
        Rows("POWER-LOSS-REF",En15316Part45ChpAllocation.PowerLossReferenceHeatAndElectricity,.19);
        // B.6: WHR formula (20) uses Eout,gen,mig as distinct numerator argument.
        var rerMig=E.MultiInputRenewableRatio(.4,.3,0,1.1,.9);
        var rer=E.DistrictRenewableRatio(.5,1.2,.6,1,1.5,.32,rerMig);
        var whrMig=E.MultiInputWasteHeatRatio(.4,.3,1);
        var whr=E.DistrictWasteHeatRatio(.5,1.2,.6,.6,.8,whrMig);
        Put(d,"B6-RER-MIG",rerMig);Put(d,"B6-RER-DH",rer);
        Put(d,"B6-WHR-MIG",whrMig);Put(d,"B6-WHR-DH",whr);
        // B.7 district cooling: 2 different SOS weighting factors MUST remain disaggregated.
        Put(d,"B7-FPNREN",Single(new[]{21.6,10.8,5.94},new[]{.5,0,2.3},34.2));
        Put(d,"B7-FPTOT",Single(new[]{21.6,10.8,5.94},new[]{.5,1,2.5},34.2));
        Put(d,"B7-FCO2",Single(new[]{21.6,10.8,5.94},new[]{.05,0,.117},34.2));
        Put(d,"B7-RER",E.DistrictRenewableRatio(
            new[]{new En15316Part45SingleOutputSource(10.8,1,1),new En15316Part45SingleOutputSource(10.8,.2,2.5)},
            new[]{new En15316Part45MultiOutputSource(14.4,0,0)},0,0));
        Put(d,"B7-CHR",E.CogeneratedHeatRatio(14.4*.85,10.8+14.4+10.8));
        Put(d,"B7-WHR",E.DistrictWasteHeatRatio(21.6,14.4,0,0,0));
        // Build from the independent Python-package validation report. No C# expected value is
        // derived from the C# functions under test. Numeric parity is UNROUNDED, stricter than
        // the informative Technical Report printed-precision comparison.
        string file=Path.Combine(AppContext.BaseDirectory,"companion_tr_64_reference.json");
        using var json=JsonDocument.Parse(File.ReadAllText(file));
        var examples=json.RootElement.GetProperty("cases").EnumerateArray().ToArray();
        check(examples.Length==64 && d.Count==64,$"Python reference fixture coverage: {d.Count}/64 C# implementations");
        foreach(var caseJson in examples)
        {
            var id=caseJson.GetProperty("validation_case_id").GetString()!;
            var expected=caseJson.GetProperty("calculated_value").GetDouble();
            var printed=caseJson.GetProperty("reference_value").GetDouble();
            var dp=caseJson.GetProperty("tolerance").GetProperty("reference_decimal_places").GetInt32();
            if (!d.TryGetValue(id,out var actual)) throw new Exception("Missing independent C# parity implementation "+id);
            check(Math.Abs(actual-expected)<=1e-11*Math.Max(1,Math.Abs(expected)),
                "C#=Python original unrounded "+id+" ("+actual.ToString("G15")+")");
            check(Math.Round(actual,dp,MidpointRounding.AwayFromZero)==printed,"TR printed precision "+id);
        }
    }
}
