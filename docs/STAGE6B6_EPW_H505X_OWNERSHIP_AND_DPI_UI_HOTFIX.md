# EPB Rhino Stage 6B.6 — EPW H505x ownership / DPI canvas audit

Baseline: `IVANCALC_Eaw_EPB_STAGE6B6_CLEAN_DEV_BUILD_METADATA_FAILFAST_HOTFIX_FULL_SOURCE.zip`

## Incident reproduction

User screenshots: 3200 × 2000 high-DPI Grasshopper canvas with over-scaled text in Zone Manager and Construction Rose. Roof parameter reports both `Open Brep` and `Trimmed Surface`. EPW Calculate throws `Calculate blocked: EPB Model numerical definitions diverged from the owner-validated effective H505x payload.` Attached Stage-C diagnostics indicate `HOURLY_EPW`, with `MONTHLY-ready / hourly operating profile pending`, and 3,682 informational entries.

## Root cause A — EPW ownership parity

`StageCEpbModelComponent` intentionally constructs the HOURLY_EPW `EawModel` without H505x monthly arrays; the immutable canonical adapter and frozen static snapshot are carried for the later calculation bridge. `StageGCanonicalH505xCalculateRuntime.AssertCalculatePayload` incorrectly compared these unmaterialized, empty monthly arrays with the adapter's final arrays before entering ISO 52016. In the Stage-H monthly bridge, `BuildAtSystemsModel` incorrectly selected pre-final canonical arrays rather than the finalized provider arrays (and initially used the system-derived lighting definitions).

Corrections:
- Allow only the explicit `HOURLY_EPW` + `ResolvedEpbModel` + no `CoreProject` authoring state to defer H505x equality to the bridge. Preserve readiness and static numerical fingerprint guards; reject *any* prematurely added monthly H505x or lighting arrays.
- For Stage-H, select `FinalHeatingDhwDefinitions`, `FinalRltDefinitions`, `FinalCoolingDefinitions`, and finalized lighting definitions (when provider-bound), falling back to canonical arrays only when no final array exists.
- Keep strict final H505x equality on all monthly/H505x calculation models. No calculated input is silently fabricated or replaced from the earlier snapshot.

## Root cause B — GDI+ font DPI units

Grasshopper's custom canvases lay out rows/labels in canvas coordinates but created GDI+ text with `GraphicsUnit.Point`. Windows text size varies with per-monitor DPI while fixed 18–22 canvas-unit row heights do not. All 18 custom Font constructors in three rendering sources now explicitly use `GraphicsUnit.Pixel`, with 96-DPI point-equivalent initial sizes and consistent derived pixel units.

Affected: Energy Charts (including Construction Rose), Zone Manager, Window Manager and Opaque Manager. Data and layout coordinates are unchanged. This is a targeted cross-DPI correction, *not* a complete responsive panel-layout redesign; monitor switching in an already running Rhino process still requires native testing.

## Finding C — Roof geometry

`ZoneGeneratorComponent.SelectRoofSurfaces()` exposes only outdoor opaque-roof elements, via `IEnumerable<Rhino.Geometry.Brep>`. Grasshopper may label a single-face Brep `Trimmed Surface` and a multi-face/other open Brep `Open Brep`. The labels are geometry descriptions, not inconsistent CLR output types. No conversion or artificial simplification was applied, to preserve trimming and exact roof geometry.

## Verification

- Stage-H / EPW-to-monthly and ownership regression: **112/112 PASS**; including synthetic early-vs-final H505x mismatch, premature release rejection, all four final H505x provider families, strict monthly parity and tampering rejection.
- Stage 6B.6 SharedTopology: **30/30 PASS**.
- .NET SDK 8.0.423 monolithic Grasshopper stub build: **0 errors, 0 warnings**.
- Static DPI/roof/ownership assertions: **PASS** (18 font constructors, original Brep roof contract retained).
- Native Windows Rhino 8 / Grasshopper 3200 × 2000 and alternate monitor DPI: **PENDING**.

**Not solved by this hotfix**: AT HOTEL's default use profile lacks a validated hourly 24-h operating schedule. The attached diagnostics explicitly say `MONTHLY-ready / hourly operating profile pending`. MONTHLY + EPW is the legitimate available route; ISO 52016 hourly requires a source-backed/explicit hourly operating profile, and must remain blocked when unavailable. Native Roof output is unchanged by design. Stage 6B.6 joint DHW/shared-generator limitations remain as previously documented.
