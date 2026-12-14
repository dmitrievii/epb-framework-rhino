# Climate service contract — v0.2.0-beta.1

## Normative scope

The service implements the B 8110-5:2025 reference and site climate consumed by the later
B 8110-6-1 monthly building-demand solver.

- Site monthly temperatures: B 8110-5 equation (1), Annex B.
- Site horizontal irradiation: equation (2), Annex D.
- Site oriented irradiation: equation (3), Annex E.
- NAT: equations (4)–(6) and the official OIB NAT workbook.
- NAT-T13: equations (7)–(8) and the official OIB NAT-T13 workbook.
- Reference climate: Annex A; reference NAT = −13 °C.
- Intermediate azimuth/inclination: linear interpolation allowed by B 8110-6-1 clause 10.1.

## Orientation convention

Public input uses a geographic convention suitable for Rhino/Grasshopper adapters:

- azimuth clockwise from north: N=0°, E=90°, S=180°, W=270°;
- tilt from horizontal: horizontal=0°, vertical=90°.

Annex A/E use absolute angular displacement from south. Conversion is explicit and auditable.
East and west therefore map to the same 90° table column.

## Interpolation policy

1. Normalize public azimuth to [0°, 360°).
2. Convert to absolute displacement from south in [0°, 180°].
3. Select the discrete Annex-E elevation range; do not interpolate between altitude tables.
4. Linearly interpolate in azimuth between 22.5° nodes.
5. Linearly interpolate those results in tilt between 15° nodes.
6. For tilt 0°, return the horizontal monthly value and ignore azimuth.

Exact table nodes are returned without interpolation drift. The result contains the two brackets,
weights and selected nominal elevation.

## Reference-climate limitations

B 8110-5 defines reference monthly temperatures, irradiation and NAT. It does not define a
reference NAT-T13 or an Annex-C climate region. Those values are null rather than fabricated.

## Runtime boundary

The service reads only embedded canonical JSON. No PDF, XLS, RhinoCommon or Grasshopper code is
part of the calculation path.
