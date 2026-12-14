using IVANCALC.Eaw.Normative.At2025.H5056_1;

int passed = 0;
void Test(string name, Action f){ f(); ++passed; Console.WriteLine($"PASS | {name}"); }
void Near(double a, double b, double tol=1e-10){if (Math.Abs(a-b)>tol) throw new Exception($"Expected {b:R}, got {a:R}");}
void MustThrow(string code, Action f){try{f();}catch(Exception ex){if(ex.Message.Contains(code,StringComparison.Ordinal)) return; throw new Exception("Wrong error: "+ex);} throw new Exception("Expected fail-closed "+code);}
var topo=H5056TwoPipeFunctionalTopologyEvidence.NormativeCombination24;
const double ua=10.0; const double cp=4186.0/3600.0;
H5056TwoPipePhysicalInterval I(double heat, double dhw, bool on) => new(1.0,on,heat,dhw,60.0,45.0,50.0,20.0);
var sequential = new[]{I(1,0,true),I(0,1,true)};
var simultaneous = new[]{I(1,1,true),I(0,0,false)};
H5056TwoPipeThermalEvidence Evaluate(H5056TwoPipePhysicalInterval[] rows)=>H5056TwoPipeConservationAudit.Evaluate(rows,ua,cp,topo);
Test("source-identified functional topology, no inferred pumps or controller",()=>{
    topo.ValidateNormativeCombination24();
    if (!ReferenceEquals(H5056ConventionalGeneratorSourceSemantics.ConfirmedFunctionalTopologyForPreset(H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe), topo))throw new Exception("Canonical source evidence not linked to preset");
    if (H5056ConventionalGeneratorSourceSemantics.ConfirmedFunctionalTopologyForPreset(H5056HeatingDhwPreset.MfhDistrictHeating) is not null)throw new Exception("Incorrect topology leak to unrelated system");
    if(topo.HydronicPumpCount is not null || topo.HydronicPumpDeviceId is not null || topo.MaintainsDhwTemperatureContinuously is not null)throw new Exception("Fabricated hydronic device/control");
    if(!topo.SharedDistributionAndRisersOwnedByDhw || !topo.HeatingSharedDistributionAndRiserLengthsAreZero)throw new Exception("Double ownership");
});
Test("heating-only interval mass and enthalpy",()=>{
    var x=Evaluate(sequential).Intervals[0];
    Near(x.WaterMassHeatingKilograms,1000/(cp*15));Near(x.WaterMassDhwKilograms,0);Near(x.MixedReturnTemperatureCelsius,45);
    Near(x.CommonPipeMeanTemperatureCelsius,52.5);Near(x.CommonPipeHeatTransferKilowattHours,.325);
});
Test("DHW-only interval mass and enthalpy",()=>{var x=Evaluate(sequential).Intervals[1];Near(x.WaterMassDhwKilograms,1000/(cp*10));Near(x.MixedReturnTemperatureCelsius,50);Near(x.CommonPipeHeatTransferKilowattHours,.35);});
Test("sequential daily first-law closure",()=>{var x=Evaluate(sequential);Near(x.CommonPipeHeatTransferKilowattHours,.675);Near(x.SourceHeatKilowattHours,2.675);Near(x.EnergyBalanceResidualKilowattHours,0);});
Test("simultaneous mixed return respects mass conservation",()=>{var x=Evaluate(simultaneous);Near(x.Intervals[0].MixedReturnTemperatureCelsius,48);Near(x.Intervals[0].CommonPipeMeanTemperatureCelsius,54);Near(x.CommonPipeHeatTransferKilowattHours,.34);});
Test("same monthly loads and nominal 2.5 kW capacity permit different operating schedules",()=>{
    var a=Evaluate(sequential);var b=Evaluate(simultaneous);
    Near(a.HeatingUsefulKilowattHours,b.HeatingUsefulKilowattHours);Near(a.DhwUsefulKilowattHours,b.DhwUsefulKilowattHours);
    if(a.Intervals.Max(x=>x.SourceHeatKilowattHours/1.0)>2.5 || b.Intervals.Max(x=>x.SourceHeatKilowattHours/1.0)>2.5)throw new Exception("Exceeds nominal exchanger power");
    if(Math.Abs(a.CommonPipeHeatTransferKilowattHours-b.CommonPipeHeatTransferKilowattHours)<0.2)throw new Exception("Non-identifiability witness absent");
});
Test("source Annex C monthly energy-weighted approximation is only schedule-dependent evidence",()=>{
    // Illustration with explicitly declared 60 °C supply, separate 45/50 °C returns and 2h duration.
    // This is NOT an alternative executable normative production implementation.
    const double tAnnexC=(60.0+(45.0+50.0)/2)/2;
    Near(ua*(tAnnexC-20)*2/1000,.675);
    Near(Evaluate(sequential).CommonPipeHeatTransferKilowattHours,.675);
    if(Math.Abs(Evaluate(simultaneous).CommonPipeHeatTransferKilowattHours-.675)<1e-6)throw new Exception("Annex projection cannot determine concurrency");
});
Test("source Part-2 max-temperature/runtime fixed-point estimate is diagnostic only",()=>{
    // Qpipe=F*r; r=(Qheating+Qdhw+Qpipe)/(Pnom*monthHours), F=UA*(max(T_H,T_DHW)-Ta)*monthHours/1000.
    const double fullMax=10*(55.0-20)*2/1000; const double exchangerPower=2.5, hours=2;
    var r=2.0/(exchangerPower*hours-fullMax);
    if(r<=0||r>=1)throw new Exception("Invalid runtime fraction");
    Near(r,.46511627906976744); Near(fullMax*r,.32558139534883723);
    if(Math.Abs(Evaluate(sequential).CommonPipeHeatTransferKilowattHours-fullMax*r)<.1)throw new Exception("Part-2 estimate falsely deemed schedule invariant");
});
Test("idle interval does not generate shared-pipe loss or new circulation",()=>{var x=Evaluate(simultaneous);Near(x.Intervals[1].CommonPipeHeatTransferKilowattHours,0);Near(x.Intervals[1].WaterMassHeatingKilograms,0);Near(x.Intervals[1].WaterMassDhwKilograms,0);});
Test("missing pump/control cannot be silently assigned by topology",()=>MustThrow("TOPO-002",()=> (topo with {HydronicPumpCount=1}).ValidateNormativeCombination24()));
Test("shared pipe cannot belong to both heating and DHW",()=>MustThrow("TOPO-001",()=> (topo with {HeatingSharedDistributionAndRiserLengthsAreZero=false}).ValidateNormativeCombination24()));
Test("idle recirculation with zero useful demand is not guessed",()=>MustThrow("PHY-004",()=>Evaluate(new[]{I(0,0,true)})));
Test("off-state heating load cannot be ignored",()=>MustThrow("PHY-004",()=>Evaluate(new[]{I(1,0,false)})));
Test("no inverse temperature gradient for positive branch heat",()=>MustThrow("PHY-003",()=>Evaluate(new[]{I(1,0,true) with {HeatingReturnTemperatureCelsius=60}})));
Test("invalid UA or cp fails before energy posting",()=>MustThrow("PHY-001",()=>H5056TwoPipeConservationAudit.Evaluate(sequential,-1,cp,topo)));
Test("pipe heat transfer remains signed with hotter surroundings",()=>{
    var x=Evaluate(new[]{I(1,0,true) with { AmbientTemperatureCelsius=70}});if(x.CommonPipeHeatTransferKilowattHours>=0)throw new Exception("Lost signed heat gain"); Near(x.SourceHeatKilowattHours,x.HeatingUsefulKilowattHours+x.CommonPipeHeatTransferKilowattHours);
});
Test("pump electricity and pump thermal gains absent from this audit",()=>{
    var p=typeof(H5056TwoPipeThermalEvidence).GetProperties().Select(x=>x.Name).ToArray();
    if(p.Any(x=>x.Contains("Pump",StringComparison.OrdinalIgnoreCase)))throw new Exception("Unfounded pump ownership");
});
Test("production preset remains blocked by independent Annex-C/recovery findings",()=>{
    if(H5056ConventionalGeneratorSourceSemantics.ProductionExecutionAllowedForPreset(H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe))throw new Exception("Auto-unblocked normative gate");
    if(H5056ConventionalGeneratorSourceSemantics.SourceSemanticsClosedForPreset(H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe))throw new Exception("Promoted source closure");
});
Console.WriteLine($"STAGE5F1B PHYSICAL AUDIT PASS: {passed}/{passed}");
