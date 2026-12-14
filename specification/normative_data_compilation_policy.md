# Normative data compilation policy

1. Licensed PDF/XLS sources are treated as build inputs, never runtime dependencies.
2. Every source is identified by file name and SHA-256.
3. Extraction produces canonical UTF-8 JSON with stable ordering.
4. Dataset dimensions, joins, ranges and control points are checked before packaging.
5. Every packaged JSON file is hashed and registered in `manifest.json`.
6. Runtime code reads only embedded versioned resources exposed through a read-only repository API.
7. No interpolated or inferred value is stored unless the governing normative rule is explicit.
8. Rebuild tooling is separate from production calculators.
