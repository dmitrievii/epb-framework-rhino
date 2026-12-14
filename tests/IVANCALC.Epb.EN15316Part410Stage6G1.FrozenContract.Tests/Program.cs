using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Epb.Core.TechnicalSystems;
using V = IVANCALC.Epb.Core.TechnicalSystems.En15316Part410FrozenWindValidator;

static class Test
{
    static int ok, bad;
    static En15316Part410SourcedValue S(double x, string source = "PRODUCT:catalogue") => new(x, source);
    static En15316Part410WindAuthoring Base() => new(
        "set-a", "wind-1", "bus-1", "wind-owner", "station-1",
        En15316Part410TurbineCategory.XS, En15316Part410PowerRoute.Clauses5_5To5_8Simplified,
        En15316Part410EvidenceKind.ProductDeclaration, "ZONE_MANAGER:WIND/1",
        "STANDARD:EN15316-4-10:2017/ANNEX_A/SELECTED-PROJECT",
        S(20), S(5), S(15), S(4), S(16), S(2), S(.14), S(.2), S(5000),
        Array.Empty<En15316Part410ProductPowerClass>(), Array.Empty<En15316Part410AuxiliaryDevice>());
    static En15316Part410MonthlyWindReceipt Weather() => new("wind-1", "station-1", "site-2026", "2026-02", En15316Part410WindDataOrigin.SiteMeasurement,
        5.5, 10, 1.225, 28, "MEASUREMENT:on-site/2026-02");
    static void Pass(string name, Action a) {try {a();ok++;}catch(Exception e){bad++;Console.WriteLine("FAIL " + name + ": " +e);}}
    static void Reject(string name, Action a) {try {a();bad++;Console.WriteLine("FAIL accepted invalid " + name);}catch(InvalidOperationException e) {if (!e.Message.StartsWith("EN410-6G1-")) {bad++; Console.WriteLine("FAIL wrong diagnostic " +name+": "+e.Message);} else ok++;}}
    static void Main()
    {
        Pass("valid fallback freeze",()=>V.Validate(V.Freeze(Base())));
        Pass("valid month",()=>V.ValidateMonthlyWind(V.Freeze(Base()),Weather()));
        Pass("valid bus",()=>V.ValidateElectricalBinding(V.Freeze(Base()),new("wind-1","bus-1","wind-owner",new[]{"pv-1","chp-1"},"LEDGER:asserted")));
        Pass("leap-year",()=>V.ValidateMonthlyWind(V.Freeze(Base()),Weather() with {YearMonth="2024-02",CalendarDays=29}));
        Pass("do not restrict indicative Table 6 categories",()=>V.Freeze(Base() with { Category=En15316Part410TurbineCategory.Micro, RotorAreaSquareMetres=S(5)}));
        Pass("declared product curve",()=>V.Freeze(Curve()));
        Pass("independent auxiliary owner",()=>V.Freeze(Base() with {AuxiliaryDevices=new []{new En15316Part410AuxiliaryDevice("inverter-a",En15316Part410AuxiliaryOwner.TurbineGeneration,"LEDGER:1"),new("shared-grid",En15316Part410AuxiliaryOwner.SharedElectricalInfrastructure,"LEDGER:2")}}));
        Pass("explicit annex B defaults",()=>V.Freeze(AnnexB()));
        Pass("snapshot remains immutable",()=>{var mutable=new List<En15316Part410AuxiliaryDevice>{new("aux-1",En15316Part410AuxiliaryOwner.TurbineGeneration,"SOURCE:1")};var frozen=V.Freeze(Base() with {AuxiliaryDevices=mutable});mutable.Clear();if(frozen.Authoring.AuxiliaryDevices.Count!=1)throw new Exception("mutable snapshot");});
        Reject("forged boundary",()=>V.Validate(V.Freeze(Base()) with {Boundary="H5050:POSTED"}));
        Reject("forged list",()=>V.Validate(V.Freeze(Base()) with {Authoring=Base()}));
        Reject("foreign author",()=>V.Freeze(Base() with {ZoneManagerSourceReference="CALCULATE:source"}));
        Reject("missing station",()=>V.Freeze(Base() with {WindDataStationId=" "}));
        Reject("duplicate IDs",()=>V.Freeze(Base() with {ElectricalBusId="wind-1"}));
        Reject("unknown enum",()=>V.Freeze(Base() with {Route=(En15316Part410PowerRoute)444}));
        Reject("missing annex selection",()=>V.Freeze(Base() with {ApplicableNationalOrAnnexADataSheet=""}));
        Reject("negative area",()=>V.Freeze(Base() with {RotorAreaSquareMetres=S(-1)}));
        Reject("zero rotor diameter",()=>V.Freeze(Base() with {RotorDiameterMetres=S(0)}));
        Reject("large rotor area",()=>V.Freeze(Base() with {RotorAreaSquareMetres=S(210)}));
        Reject("hub out of domain",()=>V.Freeze(Base() with {HubHeightMetres=S(60)}));
        Reject("NaN hub",()=>V.Freeze(Base() with {HubHeightMetres=S(double.NaN)}));
        Reject("reversed cutin cutoff",()=>V.Freeze(Base() with {CutInWindSpeedMetresPerSecond=S(17)}));
        Reject("fallback nonnormative cutoff",()=>V.Freeze(Base() with {CutInWindSpeedMetresPerSecond=S(3)}));
        Reject("zero shape",()=>V.Freeze(Base() with {WeibullFormFactor=S(0)}));
        Reject("negative height exponent",()=>V.Freeze(Base() with {HeightExponent=S(-.3)}));
        Reject("missing coefficient fallback",()=>V.Freeze(Base() with {SimplifiedMeanPowerCoefficient=null}));
        Reject("rating > 75 kW",()=>V.Freeze(Base() with {DeclaredRatedElectricalPowerWatts=S(80000)}));
        Reject("coefficient > one",()=>V.Freeze(Base() with {SimplifiedMeanPowerCoefficient=S(2)}));
        Reject("fallback mixed product",()=>V.Freeze(Base() with {ProductPowerClasses=Curve().ProductPowerClasses}));
        Reject("product curve without classes",()=>V.Freeze(Curve() with {ProductPowerClasses=Array.Empty<En15316Part410ProductPowerClass>()}));
        Reject("product curve with fallback coefficient",()=>V.Freeze(Curve() with {SimplifiedMeanPowerCoefficient=S(.2)}));
        Reject("product curve gap",()=>V.Freeze(Curve() with {ProductPowerClasses=new[]{new En15316Part410ProductPowerClass(3,5,100,"PRODUCT:1"),new(6,8,200,"PRODUCT:1")}}));
        Reject("product curve start gap",()=>V.Freeze(Curve() with {CutInWindSpeedMetresPerSecond=S(1)}));
        Reject("product curve end gap",()=>V.Freeze(Curve() with {CutOutWindSpeedMetresPerSecond=S(10)}));
        Reject("product class missing evidence",()=>V.Freeze(Curve() with {ProductPowerClasses=new[]{new En15316Part410ProductPowerClass(3,8,100,"UNVERIFIED")}}));
        Reject("product class over rated",()=>V.Freeze(Curve() with {DeclaredRatedElectricalPowerWatts=S(100)}));
        Reject("duplicate auxiliary",()=>V.Freeze(Base() with {AuxiliaryDevices=new[]{new En15316Part410AuxiliaryDevice("aux",En15316Part410AuxiliaryOwner.TurbineGeneration,"OWNER"),new("aux",En15316Part410AuxiliaryOwner.TurbineGeneration,"OWNER")}}));
        Reject("aux equals turbine",()=>V.Freeze(Base() with {AuxiliaryDevices=new[]{new En15316Part410AuxiliaryDevice("wind-1",En15316Part410AuxiliaryOwner.TurbineGeneration,"OWNER")}}));
        Reject("annex B silently selected",()=>V.Freeze(Base() with {ParameterEvidence=En15316Part410EvidenceKind.ExplicitInformativeAnnexB}));
        Reject("annex B wrong numeric",()=>V.Freeze(AnnexB() with {HeightExponent=S(.17)}));
        Reject("annex B coefficient wrong",()=>V.Freeze(AnnexB() with {SimplifiedMeanPowerCoefficient=S(.3)}));
        Reject("annex B illegal evidence",()=>V.Freeze(AnnexB() with {ParameterEvidence=En15316Part410EvidenceKind.ProductDeclaration}));
        Reject("weather wrong turbine",()=>V.ValidateMonthlyWind(V.Freeze(Base()),Weather() with {TurbineId="foreign"}));
        Reject("weather wrong station",()=>V.ValidateMonthlyWind(V.Freeze(Base()),Weather() with {WindDataStationId="other"}));
        Reject("weather wrong days",()=>V.ValidateMonthlyWind(V.Freeze(Base()),Weather() with {CalendarDays=29}));
        Reject("weather missing month",()=>V.ValidateMonthlyWind(V.Freeze(Base()),Weather() with {YearMonth="Feb26"}));
        Reject("weather missing scenario",()=>V.ValidateMonthlyWind(V.Freeze(Base()),Weather() with {ClimateScenarioId=""}));
        Reject("weather invalid density",()=>V.ValidateMonthlyWind(V.Freeze(Base()),Weather() with {MeanAirDensityKilogramsPerCubicMetre=0}));
        Reject("weather zero reference height",()=>V.ValidateMonthlyWind(V.Freeze(Base()),Weather() with {ReferenceMeasurementHeightMetres=0}));
        Reject("weather negative wind",()=>V.ValidateMonthlyWind(V.Freeze(Base()),Weather() with {MonthlyMeanReferenceWindSpeedMetresPerSecond=-1}));
        Reject("weather static source",()=>V.ValidateMonthlyWind(V.Freeze(Base()),Weather() with {WindWeatherEvidenceReference="ZONE_MANAGER:DEFAULT"}));
        Reject("bus wrong owner",()=>V.ValidateElectricalBinding(V.Freeze(Base()),new("wind-1","bus-1","pv-owner",Array.Empty<string>(),"LEDGER:test")));
        Reject("bus self producer",()=>V.ValidateElectricalBinding(V.Freeze(Base()),new("wind-1","bus-1","wind-owner",new[]{"wind-1"},"LEDGER:test")));
        Reject("bus repeat producer",()=>V.ValidateElectricalBinding(V.Freeze(Base()),new("wind-1","bus-1","wind-owner",new[]{"pv-a","pv-a"},"LEDGER:test")));
        Console.WriteLine($"EN 15316-4-10 Stage 6G.1: {ok} PASS, {bad} FAIL");
        if(bad>0)Environment.ExitCode=1;
    }
    static En15316Part410WindAuthoring Curve() => Base() with {
        Route=En15316Part410PowerRoute.ProductDeclaredDiscretePowerCurve, SimplifiedMeanPowerCoefficient=null,
        CutInWindSpeedMetresPerSecond=S(3),CutOutWindSpeedMetresPerSecond=S(8),
        ProductPowerClasses=new[]{new En15316Part410ProductPowerClass(3,5,100,"PRODUCT:curve"),new(5,8,300,"PRODUCT:curve")}
    };
    static En15316Part410WindAuthoring AnnexB()=>Base() with {
        ParameterEvidence=En15316Part410EvidenceKind.ExplicitInformativeAnnexB,
        ExplicitlyUseInformativeAnnexB=true,
        AnnexBSelectionReference="STANDARD:EN15316-4-10:2017/ANNEX_B/TABLE_B.1",
        HeightExponent=S(.14,"STANDARD:ANNEX_B"),WeibullFormFactor=S(2,"STANDARD:ANNEX_B"),
        SimplifiedMeanPowerCoefficient=S(.2,"STANDARD:ANNEX_B")
    };
}
