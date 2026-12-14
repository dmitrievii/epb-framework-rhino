# WP-23 R7H3 — topology authoring source candidate

Parent: R7H2 HF1 native compiled source candidate. No Windows GHA included.

Implemented: multi-select heating/cooling circuit links, legacy scalar fallback (explicit arrays take precedence), duplicate/empty and unsupported-service link validation, circuit deletion reference checks, draft admission projection, cross-plant supplier conflict diagnostics and primary/backup completeness diagnostics for shared bivalent circuits. Existing canonical draft reconciliation consumes the explicit resolved links. Existing R7C plant policy stays in the authored plant payload; canonical numerical dispatch policy is not integrated. Draft remains excluded from accepted Calculate. No circuit-specific capacity allocation or hourly temperature coupling is implemented.

Verification: .NET 8.0.423 Grasshopper stub compilation 0 errors/0 warnings; generation 86/86 PASS (6 new); focused topology 7/7 PASS. Existing HF1 regression blockers are not resolved or waived; Windows Rhino build, UI and save/reopen remain untested. The topology tests are a separate runnable headless project, not added to the solution. No full regression qualification is claimed.

Windows: extract into a clean folder, run build_fast.bat then build.bat; inspect failures before installation. Focused test commands: dotnet run --project tests/IVANCALC.Eaw.R7C.Generation.Tests/R7C.Tests.csproj; dotnet run --project tests/IVANCALC.Eaw.R7H3.Topology.Tests/R7H3.Tests.csproj -p:UseGrasshopperStubs=true.
