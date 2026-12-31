# External software evidence

## Solar thermal reference conflict

Configuration 34, Actual RK, has three `REFERENCE_SOURCE_CONFLICT` records
at the monthly HEB boundary. The published ÖNORM H 5056-2:2025-10, Table 50,
printed page 55, Fall 1, and the ArchiPHYSIK 26.0.043 validation XML both give
monthly energy to 0.01 kWh. The XML locators below are within
`EAWAT_Validierung.xml#ON_H_5056_2_2025_EFH_STh/Fall 1/monthly/`.

| Month | XML locator suffix | Published Table 50 (kWh) | XML (kWh) | Ordinary Calculate (kWh) |
| --- | --- | ---: | ---: | ---: |
| January | `1` | 1568.37 | 1568.40 | 1568.367200206 |
| June | `6` | 20.21 | 20.22 | 20.214936788 |
| December | `12` | 1479.35 | 1479.39 | 1479.353116454 |

Ordinary Calculate matches the published row to its displayed precision.
The XML lacks intermediate operands for tracing the difference. The external
comparison continues to report these three mismatches at XML precision.
This finding applies to the reported HEB values for this worked example.

`evidence-database.json` contains derived evidence extracted from local GEQ
project containers and native ArchiPHYSIK database inventories. The original
vendor databases, installation files and archives remain local-only under the
repository `evidence` directory and are excluded by `.gitignore`.

The ArchiPHYSIK validation XML export contributes 240 contexts and 838
traceable numerical records: 528 monthly values, 44 annual values and 266
scalar values exported in the annual result block. Scalar quantities retain
their exact XML quantity name, source-declared unit and XML locator. Annual
area-specific values are marked `annual-area-specific`; this is not treated as
a sum of monthly values. Records without an explicit unit are marked
`SOURCE_DEFINED` and remain external evidence until the native report
documents the unit.

The source collection identifiers are parsed to full edition identities such
as `OENORM H 5056-2:2025`, `OENORM H 5050-2:2025` and
`OENORM B 8110-6-2:2025`. The quantity dictionary records the source semantics
of HWB/HWBRef, HEB, EEB, PEB, CO2eq, PEN and the RK/SK/zulRK result variants;
it does not infer units from magnitude.

The qualification report records physical archetype mappings where the
collection name supports them, but no ArchiPHYSIK collection is admitted as an
EPB configuration equivalence without shared topology, inputs, climate and
state evidence.

GEQ `.geqx` containers are ZIP files. The extractor records each payload hash,
readable labels and numeric tokens without executing GEQ binaries. Units,
periods and normative editions remain unresolved when the native payload does
not identify them.

ArchiPHYSIK `.4DD` and `.4DZ` files require an ArchiPHYSIK or licensed 4D export
path. They are recorded with hashes and an explicit inaccessible status until a
native export is available.
