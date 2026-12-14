# Compiled baseline gate

The release name contains `compiled_baseline`, but adoption as a compiled baseline is conditional on
executing the following gate in a .NET SDK environment:

```bat
scripts\COMPILED_BASELINE_GATE.cmd
```

The gate must produce successful exit codes for:

1. `dotnet --info`;
2. clean Release restore/build with warnings treated as errors;
3. all executable contract, climate, project-model and geometry tests;
4. strict validation of the example project;
5. B 8110 geometry CLI execution and deterministic result hash;
6. static package and source-reference audits.

The packaging container used to prepare this archive has no .NET SDK. Consequently, the included
`artifacts/compiled-validation-status.txt` is deliberately `PENDING_EXTERNAL_GATE`, not `PASS`.
A successful local gate should replace it with the generated evidence before the version is frozen.
