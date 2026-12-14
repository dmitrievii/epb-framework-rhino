# EPB CLEAN D — legacy removal and residual contract consolidation

Scope: remove three private unused native Zone Manager presentation methods and inline one redundant private forwarding wrapper (three call sites); consolidate the 51 remaining direct diagnostic wire codes from CLEAN C2 and 57 Zone Manager/EquipmentUiPresentation action keys in semantic registries. Wire values, physical IDs, diagnostics messages, serialized model formats and normative operators remain unchanged. No public Grasshopper component or normative route removed. Four duplicate historical log/text files without observed direct basename references were removed from active reports; the canonical copies and path crosswalk are retained. The other referenced copies are retained pending broader validation consolidation. Dynamic historical runners and external reflection cannot be ruled out by static analysis alone. Broad source adapter elimination and namespace migration remain open.

Commands: START.bat, VALIDATE.bat [--quick], AUDIT.bat, VERIFY_HISTORY.bat. Linux: bash VALIDATE.sh, bash AUDIT.sh. .NET 8 and Python 3 required. New diagnostic registry checks cover 309 frozen code values and 57 action keys. Audit results and actual qualification status are in audit/clean_d. Native Rhino and old .gh reopening are not qualified by managed tests. No new normative MONTHLY Multi-AHU admission.

## Final executed qualification

Managed compilation and full defined compact regression passed: 44 MONTHLY configurations, 88 exact full receipts, 528 exact states, 15 ordinary MONTHLY projects, 155 targeted checks, 24 guards, 90 AHU/rebind checks, 35 monthly-request checks, 396 wire/fingerprint checks, 2,227 diagnostic/UI registry checks, three annual HOURLY runs, 280 checks, 432 monthly vectors and 15 byte-identical exports. Additional existing UI suites passed 40/40 property and 28/28 interface checks. Native and managed syntax scans: 977 files, zero syntax errors; 184 GUIDs, 876 ports and 90 numerical reference files retained. All 20,516 original historical files verified. First validation attempt stopped on an incorrect expected test count (2226 instead of 2227); the test itself passed. Corrected the validator count and reran the full suite. No calculation code changed after the successful run.

Additional UI checks (from package root, .NET 8):

```
dotnet build tests/IVANCALC.Eaw.Grasshopper.REF7F.Tests -c Release -p:Platform=amd64 -p:UseGrasshopperStubs=true -p:UseSharedCompilation=false -m:2
dotnet tests/IVANCALC.Eaw.Grasshopper.REF7F.Tests/bin/amd64/Release/net8.0/IVANCALC.Eaw.Grasshopper.REF7F.Tests.dll --ref14d-properties
dotnet tests/IVANCALC.Eaw.Grasshopper.REF7F.Tests/bin/amd64/Release/net8.0/IVANCALC.Eaw.Grasshopper.REF7F.Tests.dll --ref14e-interface
```

This is PASS_MANAGED_DEFINED_D_SCOPE, not full legacy removal. The remaining 102 referenced duplicate-report candidates, broader obsolete adapters and alternate calculation routes, remaining historical diagnostic strings outside direct factory arguments, and actual UI wire value migration remain open. No unqualified normative or public component deletion is claimed. Native Rhino compilation/roundtrip and exhaustive historical HOURLY remain open.
