using M = IVANCALC.Eaw.BuildingIntegration.En16798Part7Method1Expanded;

// The existing Stage A tests run from top-level Program; this class is called by Program.
internal static class ExpandedMethod1Tests
{
    public static int Execute()
    {
        var n=0;
        void Check(bool ok,string desc) { n++; if (!ok) throw new Exception("EN16798-7 EXPANDED: " + desc); }
        void Close(double actual,double expected,double tol,string desc) => Check(Math.Abs(actual-expected)<=tol,desc);
        Close(M.AirDensity(300,293.15,1.2),293.15/300*1.2,1e-12,"air density");
        Close(M.CorrectWind(1.1,1.2,1.0,1.0,5),6.6,1e-12,"wind");
        Close(M.ExternalPressure(1.2,293.15,293.15,0.5,4,2),1.2*(4-2*9.81),1e-10,"external pressure");
        Close(M.InternalPressure(3,1.2,2,293.15,293.15),3-1.2*2*9.81,1e-10,"internal pressure");
        Close(M.WindowSegmentHeight(2,1.2,2,1),1.6,1e-12,"window segment 1");
        Close(M.WindowSegmentHeight(2,1.2,2,3),2.4,1e-12,"window segment 3");
        Close(M.WindowFlowCoefficient(0.65,1,1.2,0.5),3600*0.65*Math.Sqrt(2/1.2),1e-9,"window flow coefficient");
        Close(M.OpeningFlowCoefficient(0.6,200,1.2,4,0.5),3600d/10000*0.6*200*Math.Sqrt(2/1.2),1e-10,"vent opening coefficient");
        M.Input Make(int hour,int yearHours,bool window) => new("ZONE", "SITE", hour,1.2,293.15,293.15,293.15,
            1.2,1.18,0, new[]{new M.PressurePath("leak",M.PathCategory.Leakage,0,0,100,0.65,"test")},
            window?new[]{new M.WindowPath("window",2,1,2,0,60,0.5,"window source")}:Array.Empty<M.WindowPath>(),
            new[]{new M.MechanicalPath("fan-in",M.PathCategory.MechanicalSupply,100,"M5-6")},
            -40,40,1e-7,1e-12,128);
        var a=M.Solve(Make(0,8760,false));
        Close(a.ReferencePressurePa,0.7751973811537027,2e-8,"Python baseline pressure");
        Check(a.UncontrolledOutdoorOutflowM3H>0 && a.MechanicalSupplyM3H>0,"separate inflows/outflows");
        var b=M.Solve(Make(0,8760,true));
        Check(b.Receipts.Count==5,"window segments distinct physical paths");
        Check(Math.Abs(b.ResidualKgH)<=1e-7,"Eq67 mass balance");
        var parity=M.Solve(Make(0,8760,true) with { ZoneDensityKgM3=1.2 });
        Close(parity.ReferencePressurePa,0.331497072475031,2e-8,"Python Method1 window+leakage parity");
        var boundary=M.SeparateSensibleBoundary(a,0,20,15,1005);
        Close(boundary.UncontrolledSensibleWatts,0,1e-10,"no uncontrolled incoming");
        Check(boundary.MechanicalSensibleWatts<0,"mechanical thermal sign");
        for(int i=0;i<8760;i++) Check(Math.Abs(M.Solve(Make(i,8760,true)).ResidualKgH)<1e-7,"8760 pressures");
        for(int i=0;i<8784;i++) Check(Math.Abs(M.Solve(Make(i,8784,true)).ResidualKgH)<1e-7,"8784 pressures");
        var bad=Make(0,8760,false) with { Windows=new[]{new M.WindowPath("leak",2,1,2,0,60,0.5,"bad")}};
        try {M.Solve(bad);throw new Exception("duplicate accepted");} catch(InvalidOperationException) {n++;}
        return n;
    }
}
