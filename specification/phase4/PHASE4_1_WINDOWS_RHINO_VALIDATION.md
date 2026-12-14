# Phase 4.1 Windows / Rhino 8 validation gate

This gate must be executed on Windows with Rhino 8 and Grasshopper available.

## Automated build

Run:

```powershell
.\RUN_PHASE4_1_WINDOWS_RHINO_GATE.ps1
```

The script builds the real `net8.0-windows` Grasshopper assembly without API stubs and copies the `.gha` to `dist`.

## Runtime checklist

1. Start Rhino 8 and open Grasshopper.
2. Confirm that the GHA loads without assembly-resolution errors.
3. Confirm that exactly 52 canonical EAW components are registered.
4. Confirm that no obsolete pre-Phase-4 EAW components appear.
5. Confirm that H 5058 components appear under `04 Systems` / `04 Systems Advanced`.
6. Instantiate every component once and verify no constructor exception.
7. Save a definition containing representative typed Goo values, close Rhino, reopen it and reload the file.
8. Confirm that persistent Goo values retain their schema and payload.
9. Confirm that nonpersistent result Goo does not serialize as a reusable calculation result.
10. Record Rhino version, Grasshopper version, GHA SHA-256 and screenshots/logs in a runtime evidence file.

Until this checklist is executed, the release status remains `WINDOWS_RHINO_RUNTIME_GATE_NOT_RUN`.
