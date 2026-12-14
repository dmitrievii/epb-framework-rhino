using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using static Ivancalc.Epb.En15193.InputGuard;
using static Ivancalc.Epb.En15193.SourceTables;

namespace Ivancalc.Epb.En15193;

/// <summary>Source-frozen Annex B (informative), C, E and F table routes. Missing cells always fail closed.</summary>
public static class LightingTables
{
    private static JsonElement B(string id)=>Key(Root("annex_b_defaults.json"),id);
    private static JsonElement F(string id)=>Key(Root("annex_f_daylight.json"),id);
    private static JsonElement E(string id)=>Key(Root("annex_e_occupancy.json"),id);
    private static string ExactNumericObjectKey(JsonElement obj,double v,string label)
    {
        Finite(v,label);
        foreach(var p in obj.EnumerateObject())
        {
            if(double.TryParse(p.Name,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var x)
                && Math.Abs(x-v)<=1e-12)return p.Name;
        }
        throw new ArgumentOutOfRangeException(label,"No exact source tabulation");
    }
    private static double Classification(JsonElement classes,double value,string minField="minimum_percent",string maxField="maximum_percent",string retField="factor")
    {
        var x=Nonnegative(value,nameof(value));
        foreach(var row in classes.EnumerateArray())
        {
            var lo=Key(row,minField).GetDouble();var hi=Key(row,maxField);
            if(x>=lo&&(hi.ValueKind==JsonValueKind.Null||x<hi.GetDouble()))return Value(row,retField);
        }
        throw new ArgumentOutOfRangeException(nameof(value),"Classification not covered");
    }
    private static string ClassLabel(JsonElement classes,double value)
    {
        var x=Nonnegative(value,nameof(value));
        foreach(var row in classes.EnumerateArray())
        {
            var lo=Key(row,"minimum_percent").GetDouble();var hi=Key(row,"maximum_percent");
            if(x>=lo&&(hi.ValueKind==JsonValueKind.Null||x<hi.GetDouble()))return Key(row,"class").GetString()!;
        }
        throw new ArgumentOutOfRangeException(nameof(value));
    }
    // Main normative Table 12 permits interpolation only along k, not UFF.
    public static double ReferenceUtilizationFactor(double roomIndex,int upwardFluxFractionPercent)
        => InterpolateRoomIndex(Root("table_12_reference_utilization.json"),roomIndex,upwardFluxFractionPercent,false);
    // Annex C.1: k<0.6 prohibited, k>5 capped, UFF exact only.
    public static double AnnexCPowerDensityPerLuxWLm(double roomIndex,int upwardFluxFractionPercent)
        => InterpolateRoomIndex(Key(Root("annex_c_power_density.json"),"C.1"),roomIndex,upwardFluxFractionPercent,true);
    // Annex C.2: exact specified illuminance or printed endpoint rules.
    public static double AnnexCSurroundingIlluminanceLx(double taskIlluminanceLx)
    {
        var e=Nonnegative(taskIlluminanceLx,nameof(taskIlluminanceLx));if(e>=750)return 500;
        if(e<50)return e;
        if(Math.Abs(e-500)<1e-12)return 300;
        if(Math.Abs(e-300)<1e-12)return 200;
        if(Math.Abs(e-200)<1e-12)return 150;
        if(Math.Abs(e-150)<1e-12)return 150;
        if(Math.Abs(e-100)<1e-12)return 100;
        throw new ArgumentOutOfRangeException(nameof(taskIlluminanceLx),"Not a Table C.2 row");
    }
    // Annex E tables normative.
    public static double AnnexEControlFactor(string controlSystem)
        => Value(Key(E("E.1"),"control_factors"),controlSystem);
    public static double AnnexEAbsenceFactor(string buildingType,string? roomType=null)
    {
        var table=E("E.2");
        return roomType is null ? Value(Key(table,"whole_building"),buildingType)
            : Value(Key(Key(table,"room_by_building_type"),buildingType),roomType);
    }
    // Informative Annex B can be accessed only from explicitly invoked methods. Never use as silent defaults.
    public static double AnnexBStandbyEnergyDensityKwhM2Year(string purpose)=>Value(Key(B("B.1"),"values"),purpose);
    public static IReadOnlyDictionary<string,double> AnnexBAnnualOperatingHoursH(string buildingType)
        => NumericObject(Key(Key(B("B.2"),"values"),buildingType));
    public static double AnnexBVerticalFacadeDaylightSupplyFactor(double daylightQuotientPercent)
    {
        var row=B("B.3");var idx=ExactGridIndex(Key(row,"daylight_quotient_percent_grid"),daylightQuotientPercent);
        return NumericTable(Key(row,"daylight_supply_factor_no_shading")[idx]);
    }
    public static double AnnexBRooflightRoomUtilizationFactor(double roomIndex)
    {
        var row=B("B.4");var idx=ExactGridIndex(Key(row,"room_index_grid"),roomIndex);
        return NumericTable(Key(row,"rooflight_room_utilization_factor")[idx]);
    }
    public static double AnnexBRooflightDaylightSupplyFactor(double daylightQuotientNoShadingPercent)
        => Classification(Key(B("B.5"),"classes"),daylightQuotientNoShadingPercent,"lower_percent","upper_percent");
    public static double AnnexBAbsenceFactor(string buildingType,string? roomType=null)
    {
        var row=B("B.6");return roomType is null ? Value(Key(row,"whole_building"),buildingType)
            :Value(Key(Key(row,"room_by_building_type"),buildingType),roomType);
    }
    public static double AnnexBOccupancyPartialOperationFactor(string controlSystem,double absenceFactor)
    {
        var row=B("B.7");var idx=ExactGridIndex(Key(row,"absence_factor_grid"),absenceFactor);
        return NumericTable(Key(Key(row,"control_rows"),controlSystem)[idx]);
    }
    public static (double? MaintenanceFactor,double ConstantIlluminanceFactor) AnnexBConstantIlluminanceFactor(string caseId)
    {
        var row=Key(Key(B("B.8"),"cases"),caseId);var mf=Key(row,"maintenance_factor");
        return (mf.ValueKind==JsonValueKind.Null?null:mf.GetDouble(),Value(row,"constant_illuminance_factor"));
    }
    public static double AnnexBLightSourceEfficiencyFactor(string lampType)=>Value(Key(B("B.9"),"values"),lampType);
    public static double AnnexBResidentialConnectedLoadW(string roomType,string lightingComponent,string sizeClass)
        => Value(Key(Key(Key(B("B.10"),"values"),roomType),lightingComponent),sizeClass);
    public static (double MinM2,double MaxM2) AnnexBResidentialAreaM2(string roomType,string lightingComponent,string sizeClass)
    {
        var a=Key(Key(Key(Key(B("B.11"),"values"),roomType),lightingComponent),sizeClass);
        return (NumericTable(a[0]),NumericTable(a[1]));
    }
    public static string FacadeDaylightClass(double daylightQuotientPercent)
        => ClassLabel(Key(F("F.1"),"classes"),daylightQuotientPercent);
    public static IReadOnlyDictionary<string,double> RepresentativeLocationData(string locationKey)
        => NumericObject(Key(Key(F("F.2"),"locations"),locationKey));
    public static double ActivatedShadingSupplyFactor(string systemSolution,string daylightClass)
        => NumericTable(Key(Key(Key(F("F.7"),"supply_factor_by_solution_and_class"),systemSolution),daylightClass));
    public static double ExteriorDaylightQuotientByInclinationPercent(double inclinationDeg)
    {
        var d=F("F.8");var idx=ExactGridIndex(Key(d,"inclination_deg"),inclinationDeg);
        return NumericTable(Key(d,"exterior_daylight_quotient_percent")[idx]);
    }
    public static string RooflightDaylightClassUnshaded(double daylightQuotientPercent)
        => ClassLabel(Key(F("F.11"),"classes"),daylightQuotientPercent);
    public static string RooflightDaylightClassShaded(double daylightQuotientPercent)
        => ClassLabel(Key(F("F.12"),"classes"),daylightQuotientPercent);
    public static double DaylightControlFactor(string controlSystem,string daylightClass,double maintainedIlluminanceLx)
    {
        if(daylightClass is not ("low" or "medium" or "good"))throw new ArgumentException("Daylight class must be low, medium or good");
        var d=F("F.16");var idx=ExactGridIndex(Key(d,"illuminance_lx"),maintainedIlluminanceLx);
        return NumericTable(Key(Key(Key(d,"values"),controlSystem),daylightClass)[idx]);
    }
    public static double[] VerticalMonthlyDistributionFactors(string facadeSystem)
        => Array(Key(Key(F("F.17"),"values"),facadeSystem));
    public static double[] RooflightMonthlyDistributionFactors()=>Array(Key(F("F.18"),"values"));
    public static IReadOnlyDictionary<string,double> TypicalOfficeDayNightHours(double latitudeDeg)
    {
        var rows=Key(F("F.19"),"rows");return NumericObject(Key(rows,ExactNumericObjectKey(rows,latitudeDeg,nameof(latitudeDeg))));
    }
    private static IReadOnlyDictionary<string,double> NumericObject(JsonElement obj)
        => obj.EnumerateObject().ToDictionary(x=>x.Name,x=>NumericTable(x.Value));
    public static double FacadeUnshadedTimeFraction(string facadeOrientation,double latitudeDeg,double hdirHglob,
        double? obstructionIndex=null,string obstructedFacadePolicy="table_as_unobstructed")
    {
        if(obstructedFacadePolicy is not ("table_as_unobstructed" or "use_north_table_if_below_0_5" or "simplified_one_if_below_0_5"))
            throw new ArgumentException("Invalid obstruction policy",nameof(obstructedFacadePolicy));
        var d=F("F.3");var vals=Key(d,"values");Key(vals,facadeOrientation);var orientation=facadeOrientation;
        if(obstructionIndex is double ish)
        {
            Fraction(ish,nameof(obstructionIndex));
            if(ish<0.5)
            {
                if(obstructedFacadePolicy=="use_north_table_if_below_0_5")orientation="north";
                if(obstructedFacadePolicy=="simplified_one_if_below_0_5")return 1.0;
            }
        }
        else if(obstructedFacadePolicy!="table_as_unobstructed")throw new ArgumentException("Obstruction index required");
        var idx=ExactGridIndex(Key(d,"latitude_deg"),latitudeDeg);var hRows=Key(vals,orientation);
        return NumericTable(Key(hRows,ExactNumericObjectKey(hRows,hdirHglob,nameof(hdirHglob)))[idx]);
    }
    public static double FacadeUnshadedSupplyFactor(string facadeOrientation,string latitudeBand,double hdirHglob,
        double daylightQuotientPercent,double maintainedIlluminanceLx)
    {
        var id=facadeOrientation switch{"south"=>"F.4","east_west"=>"F.5","north"=>"F.6",_=>throw new ArgumentException("Unknown facade orientation")};
        var data=F(id);var lat=Key(Key(data,"latitude_bands"),latitudeBand);
        ExactGridIndex(Key(lat,"hdir_hglob"),hdirHglob);
        var e=Nonnegative(maintainedIlluminanceLx,nameof(maintainedIlluminanceLx));e=Math.Clamp(e,100,1000);
        ExactGridIndex(Key(data,"illuminance_lx"),e);
        var ev=Key(Key(Key(data,"values"),latitudeBand),e.ToString("0",System.Globalization.CultureInfo.InvariantCulture));
        var row=Array(Key(ev,ExactNumericObjectKey(ev,hdirHglob,nameof(hdirHglob))));
        var grid=Array(Key(data,"daylight_quotient_percent"));var q=Finite(daylightQuotientPercent,nameof(daylightQuotientPercent));
        if(q<grid[0]||q>grid[^1])throw new ArgumentOutOfRangeException(nameof(daylightQuotientPercent));
        for(int i=0;i<grid.Length;i++)if(Math.Abs(q-grid[i])<=1e-12)return row[i];
        for(int i=0;i<grid.Length-1;i++)if(grid[i]<q&&q<grid[i+1])return row[i]+(q-grid[i])/(grid[i+1]-grid[i])*(row[i+1]-row[i]);
        throw new ArgumentException("No source interpolation bracket");
    }
    public static double RooflightRoomUtilizationFactor(double roomIndex,double curbAspectRatio,double heightRatio,double wallAngleDeg)
    {
        var d=F("F.9");var values=Key(d,"values");var rk=ExactNumericObjectKey(values,roomIndex,nameof(roomIndex));
        var a=Positive(curbAspectRatio,nameof(curbAspectRatio));a=Math.Min(a,5.0);
        var h=Finite(heightRatio,nameof(heightRatio));var w=Finite(wallAngleDeg,nameof(wallAngleDeg));
        int i=0;foreach(var col in Key(d,"columns").EnumerateArray())
        {
            if(Math.Abs(Value(col,"height_ratio")-h)<=1e-12&&Math.Abs(Value(col,"curb_aspect_ratio")-a)<=1e-12
                &&Math.Abs(Value(col,"wall_angle_deg")-w)<=1e-12)return NumericTable(Key(values,rk)[i]);i++;
        }
        throw new ArgumentException("Unlisted F.9 geometry combination");
    }
    public static double ShedRoomUtilizationFactor(double roomIndex,double heightRatio,double glazingSlopeDeg,double wallAngleDeg)
    {
        var d=F("F.10");var values=Key(d,"values");var rk=ExactNumericObjectKey(values,roomIndex,nameof(roomIndex));
        var h=Finite(heightRatio,nameof(heightRatio));var g=Finite(glazingSlopeDeg,nameof(glazingSlopeDeg));
        var w=Finite(wallAngleDeg,nameof(wallAngleDeg));int i=0;
        foreach(var col in Key(d,"columns").EnumerateArray())
        {
            if(Math.Abs(Value(col,"height_ratio")-h)<=1e-12&&Math.Abs(Value(col,"glazing_slope_deg")-g)<=1e-12
                &&Math.Abs(Value(col,"wall_angle_deg")-w)<=1e-12)return NumericTable(Key(values,rk)[i]);i++;
        }
        throw new ArgumentException("Unlisted F.10 geometry combination");
    }
    private static string OrientationSlopeKey(JsonElement data,string orientation,double inclinationDeg)
    {
        var ang=Finite(inclinationDeg,nameof(inclinationDeg));
        foreach(var row in Key(data,"orientation_slope_rows").EnumerateArray())
        {
            if(Key(row,"orientation").GetString()==orientation&&Math.Abs(Value(row,"inclination_deg")-ang)<=1e-12)
                return orientation+":"+Math.Round(ang,MidpointRounding.ToEven).ToString("0",System.Globalization.CultureInfo.InvariantCulture);
        }
        throw new ArgumentException("Unlisted orientation and slope");
    }
    public static (double Unshaded,double Shaded) RooflightShadingTimeFractions(string locationKey,string orientation,double inclinationDeg)
    {
        var d=F("F.13");
        if(!Key(d,"locations").EnumerateArray().Any(x=>x.GetString()==locationKey))throw new ArgumentException("Unknown location");
        var row=Key(Key(Key(d,"values"),OrientationSlopeKey(d,orientation,inclinationDeg)),locationKey);
        return (Value(row,"unshaded"),Value(row,"shaded"));
    }
    private static double RooflightSupplyFactorFrankfurt(string tableId,string orientation,double inclinationDeg,
        string daylightClass,double maintainedIlluminanceLx)
    {
        var d=F(tableId);
        if(!Key(d,"classes").EnumerateArray().Any(x=>x.GetString()==daylightClass))throw new ArgumentException("Unknown daylight class");
        var e=Math.Clamp(Nonnegative(maintainedIlluminanceLx,nameof(maintainedIlluminanceLx)),100,1000);
        ExactGridIndex(Key(d,"illuminance_lx"),e);
        var row=Key(Key(Key(d,"values"),OrientationSlopeKey(d,orientation,inclinationDeg)),daylightClass);
        return Value(row,e.ToString("0",System.Globalization.CultureInfo.InvariantCulture));
    }
    public static double RooflightUnshadedSupplyFactorFrankfurt(string orientation,double inclinationDeg,string daylightClass,double maintainedIlluminanceLx)
        => RooflightSupplyFactorFrankfurt("F.14",orientation,inclinationDeg,daylightClass,maintainedIlluminanceLx);
    public static double RooflightShadedSupplyFactorFrankfurt(string orientation,double inclinationDeg,string daylightClass,double maintainedIlluminanceLx)
        => RooflightSupplyFactorFrankfurt("F.15",orientation,inclinationDeg,daylightClass,maintainedIlluminanceLx);
}
