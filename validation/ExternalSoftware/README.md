# External software evidence

`evidence-database.json` contains derived evidence extracted from local GEQ
project containers and native ArchiPHYSIK database inventories. The original
vendor databases, installation files and archives remain local-only under the
repository `evidence` directory and are excluded by `.gitignore`.

GEQ `.geqx` containers are ZIP files. The extractor records each payload hash,
readable labels and numeric tokens without executing GEQ binaries. Units,
periods and normative editions remain unresolved when the native payload does
not identify them.

ArchiPHYSIK `.4DD` and `.4DZ` files require an ArchiPHYSIK or licensed 4D export
path. They are recorded with hashes and an explicit inaccessible status until a
native export is available.
