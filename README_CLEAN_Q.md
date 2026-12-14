# CLEAN Q — EPB Rhino 0.7.23-alpha.44

Status: PASS_MANAGED; native Windows/Rhino acceptance remains pending. This is a qualification package of alpha.44, not a new binary version. All 1,825 source files and the native source lock are identical to CLEAN F. Four validation/native evidence files changed: exact package roster gate, current-release native checklist, checklist creation during roundtrip and collector message. No normative operators changed.

The full defined managed suite was executed in a fresh extracted directory. See `validation/compact/qualification/clean-q/QUALIFICATION.json`, `SUMMARY.json`, `EVIDENCE.zip`, and the audited input manifest. The final package differs from the qualified input manifest only by added Q documentation and evidence. Full solution build was previously passed in F; Q freshly rebuilt the 25-assembly managed Grasshopper dependency closure. Native MSBuild property evaluation is not native compilation.

## Windows acceptance
1. Extract to a new directory. Close Rhino. Run `START.bat`. A failure is not acceptance; retain the build logs.
2. Restart Rhino 8 in .NET 8 mode. Open a copy of a known working populated GH project. Verify ordinary MONTHLY and HOURLY Calculate and the loaded canonical GHA.
3. For the existing multi-AHU persistence workflow, follow `validation/native/native-checklist.csv`. Run `validation/native/NATIVE_AHU_ROUNDTRIP.py` in Rhino ScriptEditor. Complete the checklist in the generated evidence directory before collecting. Open the saved roundtrip GH and run supported Calculate manually.
4. Run `COLLECT_NATIVE_EVIDENCE.bat` and inspect the resulting ZIP before sharing. The collector does not certify manual actions. Also retain native build/installation logs and report any failure.

The 44 historical MONTHLY comparisons are managed fixture parity, not native manual authoring or new statutory admission. The three annual HOURLY runs are the defined current suite, not the complete historical hourly campaigns. Further broad cleanup is not justified by this audit: history is intentional, residual duplicate bytes are small and path dependencies remain.
