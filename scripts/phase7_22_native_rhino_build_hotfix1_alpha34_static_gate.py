from pathlib import Path
import json,re,sys
R=Path(__file__).resolve().parents[1]
checks=[]
def t(p): return (R/p).read_text(encoding="utf-8")
def ck(name,cond):
    checks.append((name,bool(cond))); print(("PASS " if cond else "FAIL ")+name)
cs=t("src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj")
stg=t("src/IVANCALC.Eaw.Grasshopper/Components/Envelope/EnvelopeAssignmentComponents.cs")
snap=json.loads(t("specification/phase7_22/native_rhino_build_hotfix1_alpha34_monolithic_component_snapshot.json"))
ck("alpha34 version", "<Version>0.7.22-alpha.34</Version>" in cs and "<FileVersion>0.7.22.34</FileVersion>" in cs)
ck("alpha34 identity", "0.7.22-alpha.34-phase7.22-native-rhino-build-hotfix1+AT2025+SIA2024" in cs)
ck("alpha34 distribution name", "IVANCALC.Eaw-0.7.22-alpha.34-phase7.22-native-rhino-build-hotfix1-rhino8-net8.gha" in cs)
ck("alpha34 census release", snap.get("release")=="0.7.22-alpha.34-phase7.22-native-rhino-build-hotfix1+AT2025+SIA2024")
ck("census shape retained", snap.get("assemblyTypeCount")==2655 and snap.get("concreteComponentCount")==129)
start=stg.find("private static bool TryWindowFrame")
end=stg.find("#endif",start)
frame=stg[start:end] if start>=0 and end>start else ""
ck("TryWindowFrame found", bool(frame))
ck("frame copies out parameters", "var frameOrigin=origin;var frameX=xAxis;var frameY=yAxis;" in frame)
ck("projection uses local frame", "p-frameOrigin,frameX" in frame and "p-frameOrigin,frameY" in frame)
ck("original CS1628 x projection removed", "p-origin,xAxis" not in frame)
ck("original CS1628 y projection removed", "p-origin,yAxis" not in frame)
ck("native code remains outside stubs", "#if !GRASSHOPPER_STUBS" in stg[:start])
ck("alpha34 status file", (R/"PHASE7_22_NATIVE_RHINO_BUILD_HOTFIX1_ALPHA34_STATUS.md").exists())
print(f"PHASE 7.22 NATIVE RHINO BUILD HOTFIX1 ALPHA34 STATIC GATE: {sum(x for _,x in checks)}/{len(checks)} PASS")
sys.exit(0 if all(x for _,x in checks) else 1)
