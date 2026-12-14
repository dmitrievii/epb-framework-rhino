# Assumptions — ISO 52016-3 v1.0

- The calculation time interval is hourly unless the caller explicitly aggregates prepared hourly data.
- No hidden national choices are applied.
- Defaults are used only where explicitly represented in the standard-derived metadata or input schema.
- Unit conversion is not silent; inputs use unit-explicit field names.
- Annex C correction fractions are preserved as printed and are not clamped unless a function explicitly documents a different operation.
- DAY/RAD/GLARE/DAYL/HC/OCC/TINT modes are derived only where the selected helper has sufficient explicit input data.
- ISO 52016-1 zone outputs, ISO 15099 / ISO 52022-3 detailed property outputs, and ISO/TR 52016-4 worked examples are external to this package.
