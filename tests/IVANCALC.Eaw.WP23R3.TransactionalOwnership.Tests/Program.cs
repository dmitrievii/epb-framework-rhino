using IVANCALC.Eaw.Grasshopper.Runtime;
using Tx=IVANCALC.Eaw.Grasshopper.Runtime.AcceptedDeviceEnergyTransaction;

int passed=0;
void Pass(bool valid,string name)
{
    if(!valid)throw new InvalidOperationException("WP23R3 TEST FAILURE:"+name);
    passed++;Console.WriteLine("PASS "+name);
}
void Hold(Action action,string name)
{
    try{action();throw new Exception("Expected fail-closed:"+name);}
    catch(InvalidOperationException e) when(e.Message.StartsWith("WP23-R3-PHYSICAL-OWNER-HOLD:",StringComparison.Ordinal))
    {passed++;Console.WriteLine("PASS "+name);}
}
var roster=new[]{new Tx.Device("HP-1","ZA","SpaceHeatingGenerator","Electricity","MODEL:GEN"),
    new Tx.Device("PUMP-1","ZA","HeatingCirculationPump","Electricity","MODEL:PUMP")};
Tx.Purchase[] Good(double power=2)=>[new("HP-1","ZA","SpaceHeatingGenerator","Electricity",power),
    new("PUMP-1","ZA","HeatingCirculationPump","Electricity",.01)];
var tx=new Tx(roster,24);
Hold(()=>tx.RequireComplete(),"incomplete-calendar-block");
Hold(()=>tx.Prepare(1,Good()),"future-hour-block");
Hold(()=>tx.Prepare(0,Good().Take(1)),"missing-device-hour-block");
Hold(()=>tx.Prepare(0,[Good()[0],Good()[0]]),"duplicate-device-hour-block");
Hold(()=>tx.Prepare(0,[Good()[0],new("X","ZA","HeatingCirculationPump","Electricity",1)]),"unknown-device-block");
Hold(()=>tx.Prepare(0,[Good()[0] with {Carrier="NaturalGas"},Good()[1]]),"carrier-change-block");
Hold(()=>tx.Prepare(0,[Good()[0] with {Owner="ZB"},Good()[1]]),"owner-change-block");
Hold(()=>tx.Prepare(0,[Good()[0] with {Service="CoolingGenerator"},Good()[1]]),"service-change-block");
Hold(()=>tx.Prepare(0,Good(-1)),"negative-energy-block");
Hold(()=>tx.Prepare(0,Good(double.NaN)),"nan-energy-block");
Hold(()=>tx.Prepare(0,Good(double.PositiveInfinity)),"infinite-energy-block");
Hold(()=>new Tx([roster[0],roster[0]],24),"duplicate-frozen-id-block");
Hold(()=>new Tx([roster[0] with{DeviceId=" "}],24),"empty-device-id-block");
Hold(()=>new Tx([roster[0] with{Source="not-proven"}],24),"unproven-frozen-source-block");
Hold(()=>new Tx(Array.Empty<Tx.Device>(),24),"empty-frozen-roster-block");
Hold(()=>new Tx(roster,0),"invalid-calendar-block");
var rogue=new Tx(roster,24).Prepare(0,Good());
Hold(()=>tx.Commit(rogue),"foreign-prepare-block");
Pass(tx.AcceptedHours==0,"failures-cannot-commit");
var first=tx.Prepare(0,Good());
Pass(first.Purchases.Count==2,"prepared-immutable-roster");
tx.Commit(first);
Hold(()=>tx.Commit(first),"repeated-commit-block");
Hold(()=>tx.Prepare(0,Good()),"duplicate-hour-block");
Pass(tx.AcceptedHours==1&&tx.AcceptedDeviceHourReceipts==2,"exact-first-hour-posting");
for(int h=1;h<24;h++)tx.Commit(tx.Prepare(h,Good(h%3==0?0:2)));
tx.RequireComplete();
Pass(tx.AcceptedHours==24&&tx.AcceptedDeviceHourReceipts==48,"complete-calendared-device-receipts");
Hold(()=>tx.Prepare(24,Good()),"no-extra-hour-block");
var replay=new Tx(roster,24);
for(int h=0;h<24;h++)replay.Commit(replay.Prepare(h,Good(h==0?2:h%3==0?0:2)));
Pass(tx.LastCommitStamp==replay.LastCommitStamp,"same-inputs-same-proof-chain");
var tampered=new Tx(roster,24);
for(int h=0;h<24;h++)tampered.Commit(tampered.Prepare(h,Good(h==7?3:h%3==0?0:2)));
Pass(tx.LastCommitStamp!=tampered.LastCommitStamp,"purchase-mutation-detectable");
// A plant with one physical generator serving two thermal loads purchases energy
// only once: service allocations are transfers and not separate Purchase objects.
var shared=new Tx([new Tx.Device("SHARED","Plant","SpaceHeatingGenerator","NaturalGas","MODEL:SHARED")],1);
shared.Commit(shared.Prepare(0,[new("SHARED","Plant","SpaceHeatingGenerator","NaturalGas",5)]));
shared.RequireComplete();
Pass(shared.AcceptedDeviceHourReceipts==1,"one-shared-generator-one-purchase");
// R3.1: only one live prepare token; nested failure cannot be silently
// retried on the same physical state, even when the public hour did not advance.
var pendingGuard=new Tx(roster,2);
var pendingToken=pendingGuard.Prepare(0,Good());
Hold(()=>pendingGuard.Prepare(0,Good()),"r31-parallel-prepare-rejected");
Pass(pendingGuard.AcceptedHours==0,"r31-preparation-not-a-commit");
pendingGuard.FailNestedCommit(pendingToken);
Pass(pendingGuard.IsTerminalFaulted && pendingGuard.AcceptedHours==0 &&
    pendingGuard.AcceptedDeviceHourReceipts==0,"r31-failed-nested-commit-no-purchase");
Hold(()=>pendingGuard.Commit(pendingToken),"r31-post-failure-commit-blocked");
Hold(()=>pendingGuard.Prepare(0,Good()),"r31-post-failure-replay-blocked");
Hold(()=>pendingGuard.RequireComplete(),"r31-terminal-calendar-not-certified");
var callbackGuard=new Tx(roster,1);
var physicalCallCount=0;
var callbackToken=callbackGuard.Prepare(0,Good());
try
{
    PhysicalHourCommitCoordinator.CommitPrepared(callbackGuard,callbackToken,()=>
    {
        physicalCallCount++;
        throw new InvalidOperationException("SIMULATED_NESTED_FAILURE");
    });
    throw new Exception("nested failure injection not detected");
}
catch(InvalidOperationException e) when(e.Message.StartsWith("WP23-R3.1-ATOMICITY-HOLD:",StringComparison.Ordinal))
{ Pass(physicalCallCount==1,"r31-nested-callback-called-once"); }
Pass(callbackGuard.IsTerminalFaulted&&callbackGuard.AcceptedHours==0&&
    callbackGuard.AcceptedDeviceHourReceipts==0,"r31-nested-failure-no-purchase");
Hold(()=>callbackGuard.Prepare(0,Good()),"r31-nested-failure-not-retryable");
var successGuard=new Tx(roster,1);
var successCalls=0;
PhysicalHourCommitCoordinator.CommitPrepared(successGuard,successGuard.Prepare(0,Good()),
    ()=>successCalls++);
successGuard.RequireComplete();
Pass(successCalls==1&&successGuard.AcceptedDeviceHourReceipts==2,
    "r31-physical-commit-before-exactly-once-audit-acceptance");
Console.WriteLine($"WP23 R3.1 TRANSACTION GATE PASS: {passed}/{passed}");
