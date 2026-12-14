# Performance P2 — hierarchical Calculate profiler

## What is implemented

- **Calculate / Performance Mode**: optional last input (after Validation Trace Settings), values `OFF`, `STANDARD` (default), `DEEP`.
- **Calculate / Performance Report**: appended text output (after Validation Trace), bounded to 20 timed operations and 30 counters/gauges plus the directory containing full reports. Existing input/output slots, IDs and component GUID remain intact.
- **JSON**, **hotspots CSV**, **scaling CSV** and **text** under `%TEMP%\IVANCALC_EAW_Performance\<run-id>\` on Windows.
- Hierarchical inclusive and exclusive/self elapsed time, calls, mean, maximum and bounded sampled P95 (explicitly indicated as sampled).
- Counters for static factorization, factorization reuse, dynamic factorization, number of linear solutions, solar ISO 52010 cache hits/misses, shading cache hits/misses, zone-hours executed, monthly result cache hits/misses.
- Gauge inputs include number of zones, hours, windows/elements, last matrix dimension.
- `DEEP` adds per-zone timing (60 distinct names for the current benchmark), per-zone-hour matrix timing, 24-hour-of-day and calendar-month workloads and the **20 slowest individual zone/hour solves**; the latter are retained only as bounded top-K records.
- Detailed instrumentation inside ISO 52016 static/dynamic matrix assembly and solve. Thermodynamic equations and numerical tolerances are unchanged.
- AT monthly `PVInputResolution`, `H5056StaticFreeze`, `AT2025Orchestrator`, `ResultMaterialization`; EPW monthly `EPW.MonthlyClimateBridge`; ISO 13790 / ISO 52016 `Hourly.Materialization`, `Hourly.ThermalExecution` and subordinate operations.

## Accuracy and limitations

- Wall time is measured by Stopwatch; times include profiler overhead. Overlapping child durations are subtracted to show self time. Cross-thread GC allocation measured by `GC.GetAllocatedBytesForCurrentThread` is thread-local only, and cannot be interpreted as total process memory or peak RSS.
- Parent and child times are exact only for synchronous nested scopes. The full wall time may include asynchronous waits and file-export overhead not attributed to operation self time; no fictitious residual is allocated to a solver.
- P95 of high-call-count operations is a bounded **sample percentile**, not an exact percentile.
- No synthetic estimates of avoidable time are emitted, and the profiler does not prescribe an optimization without measured repetition.
- `STANDARD` is intentionally lighter; `DEEP` increases overhead. Native Rhino profiling/overhead and real 60-zone model are not yet tested.
- Existing numerical trace is independent. The profiler never invents temperature, irradiation, energy or power data.
- The report currently identifies the named instrumented scopes; not every internal C# method is instrumented. A CPU sampling profiler remains appropriate for identifying hotspots *within* an uninstrumented scope.

## Verification

- `.NET 8` monolithic Grasshopper stub build: 0 errors, 0 warnings.
- New Performance P2 smoke suite: 14 checks; JSON/CSV/TXT, bounded deep hot-hour ranking, hierarchical calls, self/inclusive accounting, OFF mode, ambient cleanup and idempotent export.
- ISO 52016 tests: 60 PASS; ISO 13790 tests: 120 PASS; Stage-H tests 114 PASS; Stage 6B.6 tests 30 PASS.
- New frozen component census (133 GH components) required because profiling contracts add new C# types. Historical P1 snapshot remains unchanged.

## Usage later on the laptop

1. Build using root `build.bat`, then `install.bat`. Restart Rhino.
2. Connect a text Value List or Panel with `STANDARD`, `DEEP` or `OFF` to Calculate → `Performance Mode`.
3. Connect `Performance Report` output to a Grasshopper Panel; it carries a short preview and file path.
4. For a detailed analysis, send the four files from the resulting `%TEMP%\IVANCALC_EAW_Performance\...` directory, not the expanded Diagnostics payload.
5. Repeat equivalent cold and warm runs for the five modes and compare identical model/input fingerprints; never claim a speedup without matched numerical output and timers.
