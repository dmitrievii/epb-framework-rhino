# Stage 6F.3 quickstart and reproduction

Frozen source: existing Stage 6F.2 Source ZIP. Prerequisites: .NET SDK 8, Python v1.1 present under the normative reference files inherited from Stage6F2. C# Stage6F3 does not require Python at runtime.

Build core:
`dotnet build src/EPB/Core/IVANCALC.Epb.Core/IVANCALC.Epb.Core.csproj -c Release`

Run new tests:
`dotnet run --project tests/IVANCALC.Eaw.EN15316Part48Stage6F3.NativeCoupling.Tests -c Release`

For standalone Linux test (not a native Rhino test):
`dotnet build src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -m:1 -nr:false`
`dotnet run --project tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests -c Release -- --cold-load`

Run with model supplied frozen heater objects, explicit per-hour operating schedules and a real hourly ISO52016 solve; without such authoring Stage6F3 is inert. For national H5050 verification, independently supply a complete source-proven SITE+REFERENCE pair; absence of such a pair produces no new energy posting.

See `STAGE6F3_NATIVE_HOURLY_OWNERSHIP_AUDIT.md` for all limitations. Do not call this source package a complete H5056 rebasing or native Rhino verified release.
