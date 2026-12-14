# WP-23 R7G R3 Windows / Rhino 8 acceptance

Run in a *new extracted directory* (or apply the R7G R2 HF3 → R7G R3 patch over the precise HF3 source):

```bat
build_fast.bat
build.bat
install.bat
```

Do not install after any unsuccessful build. Restart Rhino 8 after the successful GHA installation. Verify the build identifier reads `BUILD-PERF R7G R3`.

## Grasshopper test matrix

Use the same one-zone building, same EPW + SIA profile and `ISO 52016 HOURLY`. Connect `Zone Manager Assignment Plan → EPB Model`, then its resolved model to Calculate, then `Calculate.Result → Energy Charts.Result`. Recompute all components between tests.

| Heating | Cooling | Rated H / C | Expected ISO 52016 limits |
|---|---|---|---|
| Not installed | Not installed | Unspecified / unspecified | PH=0; PC=0 W |
| Not installed | Installed | Unspecified / unspecified | PH=0; PC=1,000,000 W |
| Installed | Not installed | Unspecified / unspecified | PH=1,000,000; PC=0 W |
| Installed | Installed | Unspecified / unspecified | PH=1,000,000; PC=1,000,000 W |
| Installed | Not installed | 0.1 W / unspecified | PH=0.1; PC=0 W |
| Installed | Installed | 1000 W / 500 W | PH=1000; PC=500 W |

Required evidence: `EAW-R7G-UNIFIED-EXECUTION`, `R7G_UNIFIED_HVAC`, `HOURLY_INSTALLED_CAPACITY_LIMIT:ZN_...:PH=... W;PC=... W.` and an Energy Charts policy receipt from the latest Calculate output. If no heat and no cooling are installed, check all hourly delivered load values are zero, not only their annual total.

Check that Basic Heating/Cooling shows one `Rated power` field and no hourly policy selector or Add Emitter duplicate. The Advanced authoring inventory is retained for research and is not admitted automatically. Check switching off a service overrides any earlier accepted-system owner; re-enabling without a declared capacity uses 1 MW, not an error. Test W/m² conversion on two different zone areas and System Sets with different assignments.

SIA canonical MONTHLY + AT_NORMATIVE and monthly adiabatic-boundary regression must continue to run unchanged. Finally, save/reopen the GH file and compare fingerprints and results.

`build_fast` does not execute the numerical tests. The full `build.bat` and any additional targeted suites must pass before production admission.
