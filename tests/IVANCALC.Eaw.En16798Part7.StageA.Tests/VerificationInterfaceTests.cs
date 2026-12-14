using I = IVANCALC.Eaw.BuildingIntegration.En16798Part7VerificationInterfaces;
internal static class VerificationInterfaceTests
{
    private sealed class Provider : I.IMethod2Provider
    {
        public IReadOnlyDictionary<string,double> Evaluate(IReadOnlyDictionary<string,double> input) =>
            new Dictionary<string,double> {
                ["total_incoming_airflow_m3_h"] = input["outdoor_wind_m_s"]*10,
                ["total_outgoing_airflow_m3_h"] = -input["outdoor_wind_m_s"]*10 };
    }
    public static int Execute()
    {
        int n=0;
        var ev=new I.Method2Evidence("model-id","public-report-123","nonindustrial", "public statistical model",
            "method1","reference results","comparison","accuracy grade","cases","Method1 source",
            new Dictionary<string,(double Min,double Max)>{{"outdoor_wind_m_s",(0d,20d)}},
            new Dictionary<string,string>(),new[]{"outdoor_wind_m_s"},
            new[]{"total_incoming_airflow_m3_h","total_outgoing_airflow_m3_h"},"source","v1");
        var r=I.RunMethod2(ev,new Provider(),new Dictionary<string,double>{{"outdoor_wind_m_s",3}});
        n++;if(r.TotalIncomingM3H!=30||r.TotalOutgoingM3H!=-30)
            throw new InvalidOperationException("Method2 external fixture mismatch");
        bool rejected=false;
        try {I.RunMethod2(ev,new Provider(),new Dictionary<string,double>{{"outdoor_wind_m_s",30}});}
        catch(InvalidOperationException) {rejected=true;}
        n++;if(!rejected)throw new InvalidOperationException("Out-of-range Method2 model accepted");
        return n;
    }
}
