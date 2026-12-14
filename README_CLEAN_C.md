# EPB CLEAN C — functional source tree consolidation candidate

Based on CLEAN B2. Source files are organized by engineering responsibilities within the existing projects, preserving CLR namespaces and assembly identity. Grasshopper Runtime and Components, Orchestration and BuildingIntegration are consolidated. No physics or normative equation changes. The path migration map and file SHA comparison are in audit/clean_c. Some UI wording has been changed; persistent diagnostics and historical identifiers in compatibility layers are not mechanically replaced. Prior historical tools and reports are retained pending CLEAN D/E/F.

Commands: START.bat, VALIDATE.bat [--quick], AUDIT.bat, VERIFY_HISTORY.bat. Linux: bash VALIDATE.sh; bash AUDIT.sh. .NET 8 and Python 3 required. Windows native build and Rhino roundtrip remain separate gates.

Qualification status: PARTIAL_CANDIDATE. See audit/clean_c/qualification-status.json. Only checks completed in this run are credited; CLEAN B2 results remain historical. Do not treat this candidate as native-qualified.
