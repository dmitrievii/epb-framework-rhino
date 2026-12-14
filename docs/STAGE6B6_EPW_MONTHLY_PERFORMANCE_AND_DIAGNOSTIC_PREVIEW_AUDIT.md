# Stage 6B.6 — EPW MONTHLY preprocessing and diagnostic Panel guard

## User observation

The same 60-zone building reported 13.5 s with HOURLY_EPW + MONTHLY versus 94 ms with the AT_NORMATIVE reference climate + MONTHLY. Connecting the Calculate Diagnostics output to a Grasshopper Panel reportedly crashed Rhino. These are user measurements, not benchmarks reproduced here.

## Source-level mechanism

For Austrian use profiles, HOURLY_EPW + MONTHLY uses `StageHHourlyAtMonthlyBridgeRuntime.MaterializeMonthlyClimate()` synchronously in the Calculate component, before the asynchronous solver is scheduled. This route aggregates the hourly EPW (normally 8760 samples) to monthly quantities, executes ISO 52010 hourly incident-plane solar transposition per element orientation, builds an AT monthly model, then executes the same downstream B8110/H505x monthly calculation. The AT normative climate route does not need that preparatory solar calculation. A separate non-AT MONTHLY route executes full ISO 52016 hourly and aggregates monthly; these are not interchangeable.

### Concrete waste detected

1. Repeated O(N) searches for openings and physical sub-surfaces inside per-element loops (potentially quadratic preprocessing with N envelope elements).
2. Repeated annual ISO 52010 calculations for surfaces with byte-identical azimuth and tilt.
3. The Calculate Grasshopper async task component previously materialized the EPW bridge before both task submission (pre-solve) and result retrieval (post-solve), potentially repeating the entire solar bridge when only the result was needed.
4. The `EawDiagnosticsGoo.ToString()` method previously concatenated every entry, potentially thousands of diagnostic lines, to be rendered in a Grasshopper Panel.

## Changes

- Build immutable opening/boundary/sub-surface lookup maps once per EPW monthly bridge invocation. Preserve original orientation, element IDs and external-raytracing identity mapping.
- Reuse monthly ISO 52010 irradiance arrays for **bit-exact** azimuth/tilt pairs within that invocation. Keep the same month sum expression and ISO 52010 choice set. No cross-run cache or angle rounding; changed climate or geometry never reuses stale arrays.
- Report the distinct number of ISO 52010 orientation evaluations in diagnostic code `EAW-STAGEH-CLIMATE-101`.
- On the Grasshopper completed-task pass, consume the existing async result **before** re-materializing the EPW monthly bridge. Preserve the synchronous fallback when no task result exists.
- Bound the default Grasshopper `EawDiagnosticsGoo.ToString()` Panel view to at most 12 errors, 12 warnings and 8 informational messages; cap per-message text to 240 characters. Show an omission count. `Value.Entries`, diagnostics fingerprint, model results and typed consumers remain complete.
- Add two tests with 4,000 diagnostics verifying no loss in typed representation and bounded, prioritized Panel preview.

## Verification performed (Linux .NET SDK 8.0.423; Grasshopper API stubs)

- Stage-H EPW / monthly bridge regression: 114/114 PASS.
- Stage 6B.6 shared generator regression: 30/30 PASS.
- Monolithic net8.0 strict-stub build: 0 errors / 0 warnings.
- The original full EPW 60-zone Rhino case was not available for controlled before/after benchmarking; its new runtime remains unverified.
- Native Windows Rhino/Grasshopper rendering is pending.

## Boundaries and limitations

- This is not a new monthly physical or normative calculation method; B8110/H505x, ISO 52010 equations and all thermal energy algorithms are unchanged.
- Cache applies only to exactly identical azimuth and tilt. If every opening has a different normal (e.g. curved facade), benefits of reuse will be limited.
- Further substantial speedup may require a separately audited shared hour-by-hour solar geometry/sun-position engine, aggregation by canonical orientation groups, or a fully keyed persistent climate cache. Do not implement approximate angle binning without quantifying the irradiance error.
- The diagnostic Panel issue is a plausible mechanism for the reported crash, not an independently confirmed crash root cause. Typed diagnostic outputs still contain all entries; avoid connecting very large unfiltered trees to expensive Panel visualizations.
- The model-independent monthly result cache remains unchanged.

## Scope and preserved source

Only three production source files and one Stage-H test file were modified. All other source and test files are byte-identical to the supplied Stage 6B.6 EPW/DPI baseline.
