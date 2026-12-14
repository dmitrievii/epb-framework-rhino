# EPB CLEAN C2 — semantic diagnostic registry candidate

The complete managed qualification of the parent CLEAN C source tree is recorded in audit/clean_c2/clean-c-completed-qualification.json and its evidence ZIP. The released CLEAN C archive and the qualified work tree were compared: all 1,821 source files and test inputs matched; only README_CLEAN_C.md differed in the work tree. C2 is not credited with these parent results.

C2 centralizes the frozen CLEAN C registry of 258 legacy diagnostic code values: 276 direct factory calls plus one exact source comparison now use semantically named constants. The existing dynamic national prefix and ventilation-family prefix check are retained. The registry exposes SemanticName for optional future display/report migration; the emitted Code, message, severity, report hashes and existing consumers deliberately retain the old wire values. This is not a global migration of all diagnostic strings or UI action keys. EawFingerprint and EawDiagnosticsFactory are extracted into functional files without changing their public CLR names; the internal FingerprintWireSchema moves to Runtime.Identity. No numerical operators changed. All other public namespaces and diagnostic report schema remain as in CLEAN C.

Commands: START.bat, VALIDATE.bat [--quick], AUDIT.bat, VERIFY_HISTORY.bat. Linux: bash VALIDATE.sh, bash AUDIT.sh. .NET 8 and Python 3 required. Windows native build and Rhino roundtrip remain separate gates. See audit/clean_c2/qualification-status.json for actual C2 qualification status, not the historical parent results.

## Qualification result

PASS_MANAGED_DEFINED_C2_SCOPE. Parent CLEAN C evidence is separate. The first test against a stale assembly detected a missing new helper; the final managed run uses the frozen source tree. Remaining 51 direct literal codes, 30 Zone Manager action-key candidates, and broader namespace migration are recorded separately. Native Rhino/old .gh and exhaustive historical HOURLY are not qualified here. The statutory native MONTHLY multi-AHU route is not newly admitted.
