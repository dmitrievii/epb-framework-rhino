# Phase 4.5 Windows / Rhino 8 / Grasshopper runtime certification

Phase 4.5 separates the **platform-independent implementation gate** from the **real Rhino runtime certification gate**.

The Linux/stub-backed gate can prove component contracts, typed persistence logic, orchestration, audit calculations and evidence hashing, but it cannot prove that Rhino 8 loads the compiled `.gha` or that a real `.gh` document survives a Rhino process restart.

## Required real-runtime checks

1. Build `IVANCALC.Eaw.Grasshopper` without `UseGrasshopperStubs` and confirm the expected alpha.76 `.gha` exists.
2. Load the `.gha` in Rhino 8 / Grasshopper with no loader or dependency errors.
3. Confirm exactly 52 canonical EAW components are discoverable and no obsolete/legacy EAW surface is present.
4. Instantiate all 52 components.
5. Execute one representative complete model through all six H 5050 scenarios.
6. Execute all five audit components.
7. Verify `EAW Identity Check` passes for the representative source-closed result.
8. Verify every SHA-256 entry from `EAW Evidence Export`.
9. Save the `.gh` definition, close Rhino, reopen Rhino and reopen the definition; verify typed Goo payload persistence.
10. Re-run the unchanged model and verify deterministic calculation fingerprint/result payload.
11. Verify a deliberately source-open/incomplete model stays fail-visible/fail-closed.

`RUN_PHASE4_5_WINDOWS_RHINO_CERTIFICATION.ps1` performs the real GHA build and automated prechecks, then deliberately exits non-zero until a separately produced certification marker confirms all real-Rhino checks. It never promotes the Linux/stub result to a Rhino certification automatically.

## Marker schema

The JSON marker supplied to `-CertificationMarker` must contain all of these boolean fields set to `true`:

```json
{
  "ghaLoad": true,
  "canonicalComponents52": true,
  "instantiateAll52": true,
  "sixScenarioExecution": true,
  "auditComponents5": true,
  "identityPass": true,
  "evidenceHashesPass": true,
  "saveReopenPass": true,
  "deterministicFingerprint": true,
  "failClosedPass": true
}
```

The formal Rhino certification artifact is created only after this marker passes validation.
