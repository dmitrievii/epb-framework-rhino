using IVANCALC.Epb.Core.Performance;
static void Check(bool condition,string name){if(!condition)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);}
Check(EpbExecutionProfiler.Current is null,"disabled ambient");
using(var profiler=EpbExecutionProfiler.Begin("P2-SELFTEST",EpbProfileMode.Deep))
{
    using(var top=EpbExecutionProfiler.Measure("Calculation"))
    {
        using(var nested=EpbExecutionProfiler.Measure("Solver"))
        {
            EpbExecutionProfiler.Count("matrix.factorizations_static");
            EpbExecutionProfiler.Count("matrix.factorization_reuse",2);
            EpbExecutionProfiler.Gauge("matrix.last_dimension",42);
            for(var i=0;i<300;i++)using(EpbExecutionProfiler.Measure("Iteration",true)){}
            for(var hour=0;hour<80;hour++)EpbExecutionProfiler.ObserveZoneHour("ZN1",hour,hour*.1,23);
        }
    }
    var report=profiler.Complete();
    Check(report.Operations.Count==3,"hierarchical path roster");
    Check(report.Operations.Any(x=>x.Operation=="Calculation/Solver/Iteration"&&x.Calls==300),"aggregated high-volume calls");
    Check(report.Counters["matrix.factorization_reuse"]==2,"factorization counters");
    Check(report.Gauges["matrix.last_dimension"]==42,"matrix workload dimension");
    Check(report.Operations.All(x=>x.InclusiveMs>=x.SelfMs && x.Calls>0),"valid self/inclusive accounting");
    Check(File.Exists(Path.Combine(report.ExportDirectory,"calculate_performance.json")),"JSON export");
    Check(File.Exists(Path.Combine(report.ExportDirectory,"calculate_hotspots.csv")),"CSV operation export");
    Check(File.Exists(Path.Combine(report.ExportDirectory,"calculate_scaling.csv")),"CSV workload export");
    Check(report.Summary.Length<8192,"bounded panel summary");
    Check(report.SlowestZoneHours.Count==20 && report.SlowestZoneHours[0].HourIndex==79,"bounded slowest zone-hour ranking");
    Check(ReferenceEquals(profiler.Complete(),report),"single export idempotence");
}
Check(EpbExecutionProfiler.Current is null,"ambient restored");
using(var profiler=EpbExecutionProfiler.Begin("OFF",EpbProfileMode.Off))
{
    using(EpbExecutionProfiler.Measure("Skipped")){};
    EpbExecutionProfiler.Count("counter.skipped");
    var report=profiler.Complete();
    Check(report.Operations.Count==0 && report.Counters.Count==0,"off mode no instrumentation");
}
Console.WriteLine("Performance P2 smoke suite PASS");
