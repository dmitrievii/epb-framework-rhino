# E5A verification report

## Admission
- Infrastructure implementation PASS, actual native build/host/PowerShell execution pending (Linux environment only).
- E4E3D9 source SHA256 fingerprint `61b82ad084ad9f77e375b8638fadc4581af2c4e792e58352cbbcd12d5df24b1c`; 715/715 production C# unchanged.
- Original D9 offline clean monolith, cold load, shape, direct 578/578 assertions: PASS. Candidate monolithic compile, direct 578/578 and cold-load: PASS. Initial candidate direct launch used incorrect local output path because Linux environment injected PLATFORM=linux/amd64; corrected invocation passed. Windows script explicitly sets Platform=AnyCPU. Subsequent native-only project reference pin did not alter headless configuration.
- Revised BuildPerfGate compile: 0 warnings, 0 errors. Synthetic fixtures: exact roster incl generic inheritance, missing/extra component rejection, stub rejection, missing Rhino package rejection, missing reference rejection, checksum and publication pass. Fake SDK fixtures are not native SDK evidence.
- Online native parent restore: NU1301 service index unavailable. Candidate offline restore: NU1100 Grasshopper, RhinoCommon, WindowsDesktop reference pack not in cache. No native GHA produced. PowerShell/installer not executable here, and Rhino script syntax checked only. Actual native dependency compatibility and registry behavior remain unverified. No repeated annual simulation; D9 annual evidence inherited by exact production source identity.

## Changes and decisions
- Use immutable D9 source lock, require exact lock document digest, retain D9 cold-load census. Native SDK package versions pinned exactly, including explicit RhinoCommon reference. Distribution naming alpha.41; assembly identity unchanged. Publication removed from raw csproj build; all GHA launchers converge on gated pipeline.
- Build evidence records native PE metadata exact component roster, resolved reference identities and SHA256, NuGet package hashes, and source/binary hashes. Native lane is rebuilt; Standard and Qualification use current focused D9 direct/cold-load gates; historical broad UI/geometry tests are not re-run in this increment. Fast metadata-only candidates cannot be installed through official installer. Build candidate status does not assert live Rhino runtime or normative production admission.
- Installer verifies build receipt, binary checksum and dependency evidence, preserves previous plugin files, attempts rollback, rejects running Rhino. No platform-specific installer or host smoke test claimed as passed here. No signed installer or signed receipt is claimed. A hard interruption or external file lock may require restoring the backup manually.
- Source freeze does not establish material/equipment model calibration or statutory Austrian reporting closure. E5B/E5C/E5D remain open.

See README for Windows instructions and minimal runtime evidence request.
