# WP-23 R5 test assembly identity policy

The production Grasshopper `.csproj` supports two separate packaging configurations. Under `MonolithicGhaBuild=true`, the GH assembly source-compiles Core, Orchestration, Normative, BuildingCreator, and EPB DTO types. Tests that *also* reference those modules through a regular ProjectReference can bind the same full type name from multiple assemblies and trigger `CS0433`.

For headless integration tests with transitive project references, **set both test project and Grasshopper ProjectReference to `MonolithicGhaBuild=false`**, and set `UseGrasshopperStubs=true`. Do not attempt to resolve `CS0433` by selectively suppressing references inside physical production code, deleting normative DTOs, changing namespaces, or using implicit type conversions between two nominally distinct objects.

Five inherited fixtures were repaired without changes to their test programs. `WP23R5.AssemblyIsolation.Tests` verifies exact assembly ownership for Core, Normative, BuildingCreator, EPB and Grasshopper types. The source guard requires no modifications to historical `src/` or original executable tests.

**This policy applies only to these modular headless test projects.** Monolithic distribution packaging and native Rhino loading have separate build and qualification contracts. The R5 work does not change the production GHA configuration.
