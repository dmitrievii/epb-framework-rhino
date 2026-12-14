# Stage 7.2R4 — release notes

**Classification: SOURCE RELEASE — PARTIAL NORMATIVE CLOSURE**

This source ZIP contains all R3 source files plus R4 canonical per-device hourly pump receipt and non-additive native H5050 auxiliary ownership audit. In a shared heating+DHW circuit, electricity is owned exactly once by PumpId; no artificial demand allocation. Device identities are checked across SITE and REFERENCE scenarios.

New public API: `Stage72SharedThermalServiceLedger.Plan.PhysicalPumpHours`, `Stage72SharedThermalServiceLedger.Result.PhysicalPumpMonths`, `Stage72R4PumpOwnershipClosure`, `EawCalculationRequest.NativePumpH5050Bindings`, `EawOrchestrationResult.PhysicalPumpOwnershipAudit`. Existing callers with no physical pump receipts preserve their previous mathematical behavior; missing physical evidence remains an explicit blocker.

Full production automatic Zone Manager receipt emission, disjoint native H5056/H5058 auxiliary device inventory, full native H5050 postings, real Rhino 8 and complete yearly thermal feedback acceptance are **not** certified. See the full audit document.

To validate on a .NET 8 host, invoke `scripts/VERIFY_STAGE72R4_TESTS.sh` (Linux with Rhino API stubs) or `build.bat` on configured Windows Rhino 8. The clean ZIP itself passed offline NuGet restoration, monolithic compilation (0 errors / 0 warnings) and strict stub cold-load. The root contains only the existing `build.bat` and `install.bat` BAT scripts.
