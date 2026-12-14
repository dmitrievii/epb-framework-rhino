# Phase 7.23.5 — Zone Manager Physical System Editor

7.23.5 exposes the provider-neutral canonical technical-system graph in the Zone Manager as four physical layers: **Emissions / Circuits / Plants / Generators**. The editor-facing model preserves canonical node IDs and explicit graph connections and carries H505x payload fingerprints from the lossless 7.23.4 snapshot for traceability.

Zone ownership is attached only to Emissions. Circuits, Plants and Generators are shared upstream objects and are connected by canonical port connections plus explicit Plant membership. The phase does not infer physical topology from labels.

Rhino preview adds Heating/Cooling Emission, Circuit, Plant and Generator views. The contextual legend continues to show only values present in the visible zone subset.

H505x remains numerically authoritative. 7.23.5 is an authoring/UI exposure phase; Canonical → H505x numerical adaptation is deferred to 7.23.6.
