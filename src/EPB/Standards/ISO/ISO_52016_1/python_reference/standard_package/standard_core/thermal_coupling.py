"""Thermal-coupling choice helpers for ISO 52016-1 Clause 6.4.7.

The module exposes auditable helper procedures for the choice between thermally
coupled and uncoupled zones and for prechecking the coupling-property inputs
listed in Annex A.8/B.8. It does not implement the Annex D coupled-zone solver.
"""

from __future__ import annotations

from dataclasses import dataclass
from typing import Iterable, Mapping, Sequence


ALLOWED_THERMAL_COUPLING_SELECTIONS = {
    "thermally_uncoupled",
    "thermally_coupled",
    "both_methods_allowed",
}


@dataclass(frozen=True)
class ThermalCouplingProperties:
    """
    Summary:
        Input data structure for heat-transfer properties between two thermally coupled zones.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.4.7
        Table/Equation: Table A.8 and Table B.8
        Audit ID: ISO52016_TBL_A_8 / ISO52016_TBL_B_8

    Fields:
        zone_from_id:
            Type: str
            Unit: dimensionless identifier
            Meaning: Identifier of the first thermal zone in the coupling pair.
            Required: yes
            Default: none
            Valid range: non-empty thermal-zone identifier known to the case.
        zone_to_id:
            Type: str
            Unit: dimensionless identifier
            Meaning: Identifier of the second thermal zone in the coupling pair.
            Required: yes
            Default: none
            Valid range: non-empty thermal-zone identifier known to the case and different from zone_from_id.
        transmission_heat_transfer_w_k:
            Type: float
            Unit: W/K
            Meaning: Transmission heat transfer coefficient between zones z and y.
            Required: yes
            Default: 0.0 in this package constructor only; actual coupled calculation input must be explicit.
            Valid range: >= 0 W/K.
        ventilation_heat_transfer_from_to_w_k:
            Type: float
            Unit: W/K
            Meaning: Ventilation heat transfer coefficient from zone_from_id to zone_to_id.
            Required: yes
            Default: 0.0 in this package constructor only; actual coupled calculation input must be explicit.
            Valid range: >= 0 W/K.
        ventilation_heat_transfer_to_from_w_k:
            Type: float
            Unit: W/K
            Meaning: Ventilation heat transfer coefficient from zone_to_id to zone_from_id.
            Required: yes
            Default: 0.0 in this package constructor only; actual coupled calculation input must be explicit.
            Valid range: >= 0 W/K.

    Validation:
        - Zone identifiers are validated by validate_thermal_coupling_properties.
        - Heat-transfer coefficients are required to be non-negative.
        - Same-zone coupling is rejected.

    Used by:
        - standard_core.thermal_coupling.validate_thermal_coupling_properties
        - standard_core.thermal_coupling.summarize_thermal_coupling_input
    """

    zone_from_id: str
    zone_to_id: str
    transmission_heat_transfer_w_k: float = 0.0
    ventilation_heat_transfer_from_to_w_k: float = 0.0
    ventilation_heat_transfer_to_from_w_k: float = 0.0



def _validate_zone_id(value: str, name: str) -> str:
    if not isinstance(value, str) or not value.strip():
        raise ValueError(f"{name} must be a non-empty string")
    return value.strip()



def _non_negative_float(value: float, name: str) -> float:
    number = float(value)
    if number < 0.0:
        raise ValueError(f"{name} must be greater than or equal to zero")
    return number



def validate_thermal_coupling_selection(selection: str) -> str:
    """
    Summary:
        Validate and normalize a Clause 6.4.7 thermal-coupling method selection.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.4.7
        Annex: Annex A and Annex B
        Equation/Table: Table A.7 and Table B.7
        Audit ID: ISO52016_TBL_A_7 / ISO52016_TBL_B_7
        Normative status: normative template and informative default choice

    Mathematical form:
        Selection is a discrete data-sheet choice: thermally_uncoupled, thermally_coupled, or both_methods_allowed.

    Parameters:
        selection:
            Type: str
            Unit: dimensionless identifier
            Meaning: Thermal-coupling choice for a multi-zone calculation.
            Valid range: thermally_uncoupled, thermally_coupled, or both_methods_allowed.
            Source: national/regional data sheet, explicit input, or explicit Annex B default selection

    Returns:
        Type: str
        Unit: dimensionless identifier
        Meaning: Normalized thermal-coupling selection.

    Assumptions:
        - The selection has already been made by the caller or data sheet.
        - The function does not choose a national or regional value.

    Sign convention:
        - Not applicable; this function validates a discrete method choice.

    Unit convention:
        - The selection is dimensionless text metadata.

    Applicability:
        - Valid for Clause 6.4.7 prechecks before hourly or monthly calculation setup.

    Limitations:
        - This function does not implement Annex D coupled-zone calculation rules.
        - It does not decide whether a coupled calculation is technically justified.

    Raises:
        ValueError: If the selection is not one of the implemented identifiers.

    Examples:
        >>> validate_thermal_coupling_selection("thermally_uncoupled")
        'thermally_uncoupled'

    Tests:
        Unit tests:
            - tests/test_thermal_coupling.py::test_validate_thermal_coupling_selection_normal_and_invalid
        Validation cases:
            - none_in_v0_6

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    normalized = _validate_zone_id(selection, "selection").lower()
    if normalized not in ALLOWED_THERMAL_COUPLING_SELECTIONS:
        allowed = ", ".join(sorted(ALLOWED_THERMAL_COUPLING_SELECTIONS))
        raise ValueError(f"Unsupported thermal-coupling selection {selection!r}. Allowed: {allowed}")
    return normalized



def is_thermally_uncoupled_selection(selection: str) -> bool:
    """
    Summary:
        Check whether a Clause 6.4.7 selection represents a thermally uncoupled calculation.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.4.7
        Annex: Annex A and Annex B
        Equation/Table: Table A.7 and Table B.7
        Audit ID: ISO52016_TBL_A_7 / ISO52016_TBL_B_7
        Normative status: normative template and informative default choice

    Mathematical form:
        is_uncoupled = validate(selection) == thermally_uncoupled.

    Parameters:
        selection:
            Type: str
            Unit: dimensionless identifier
            Meaning: Thermal-coupling choice to test.
            Valid range: thermally_uncoupled, thermally_coupled, or both_methods_allowed.
            Source: national/regional data sheet, explicit input, or explicit Annex B default selection

    Returns:
        Type: bool
        Unit: dimensionless
        Meaning: True when the selection is thermally_uncoupled.

    Assumptions:
        - The selection is a Clause 6.4.7 method-choice identifier.

    Sign convention:
        - Not applicable; this function returns a Boolean.

    Unit convention:
        - No physical units are used.

    Applicability:
        - Valid for routing package runners away from unimplemented coupled-zone solvers.

    Limitations:
        - A False value does not mean a coupled-zone calculation is implemented.

    Raises:
        ValueError: If the selection is not one of the implemented identifiers.

    Examples:
        >>> is_thermally_uncoupled_selection("thermally_uncoupled")
        True

    Tests:
        Unit tests:
            - tests/test_thermal_coupling.py::test_is_thermally_uncoupled_selection
        Validation cases:
            - none_in_v0_6

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return validate_thermal_coupling_selection(selection) == "thermally_uncoupled"



def validate_thermal_coupling_properties(
    zone_from_id: str,
    zone_to_id: str,
    transmission_heat_transfer_w_k: float,
    ventilation_heat_transfer_from_to_w_k: float,
    ventilation_heat_transfer_to_from_w_k: float,
    known_zone_ids: Iterable[str] | None = None,
) -> ThermalCouplingProperties:
    """
    Summary:
        Validate Table A.8/B.8 thermal-coupling property inputs for one pair of thermal zones.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.4.7
        Annex: Annex A and Annex B
        Equation/Table: Table A.8 and Table B.8
        Audit ID: ISO52016_TBL_A_8 / ISO52016_TBL_B_8
        Normative status: normative template and informative default values

    Mathematical form:
        Input validation only: Htr_zy >= 0, Hve_z_to_y >= 0, Hve_y_to_z >= 0, and z != y.

    Parameters:
        zone_from_id:
            Type: str
            Unit: dimensionless identifier
            Meaning: First zone identifier in the pair.
            Valid range: non-empty string and, if known_zone_ids is supplied, a member of it.
            Source: input/schema/zoning procedure
        zone_to_id:
            Type: str
            Unit: dimensionless identifier
            Meaning: Second zone identifier in the pair.
            Valid range: non-empty string different from zone_from_id and, if known_zone_ids is supplied, a member of it.
            Source: input/schema/zoning procedure
        transmission_heat_transfer_w_k:
            Type: float
            Unit: W/K
            Meaning: Transmission heat transfer coefficient between the two zones.
            Valid range: >= 0 W/K.
            Source: explicit input or external heat-transfer calculation
        ventilation_heat_transfer_from_to_w_k:
            Type: float
            Unit: W/K
            Meaning: Ventilation heat transfer coefficient from zone_from_id to zone_to_id.
            Valid range: >= 0 W/K.
            Source: explicit input or airflow calculation
        ventilation_heat_transfer_to_from_w_k:
            Type: float
            Unit: W/K
            Meaning: Ventilation heat transfer coefficient from zone_to_id to zone_from_id.
            Valid range: >= 0 W/K.
            Source: explicit input or airflow calculation
        known_zone_ids:
            Type: Iterable[str] | None
            Unit: dimensionless identifiers
            Meaning: Optional allowed set of thermal-zone identifiers.
            Valid range: None or iterable of non-empty strings.
            Source: input/schema/zoning procedure

    Returns:
        Type: ThermalCouplingProperties
        Unit: mixed fields
        Meaning: Validated thermal-coupling property record for one zone pair.

    Assumptions:
        - Coefficients are already calculated in W/K.
        - No default values are invented when Table B.8 states not applicable.

    Sign convention:
        - Heat-transfer coefficients are non-negative.
        - Directional ventilation coefficients are stored separately because the two directions may differ.

    Unit convention:
        - All heat-transfer coefficients are W/K.
        - No unit conversion is performed.

    Applicability:
        - Valid for prechecking the input data needed if a thermally coupled multi-zone calculation is selected.

    Limitations:
        - This function does not evaluate the Annex D coupled-zone heat-balance modifications.
        - It does not calculate ventilation coefficients from air volume flow rates.

    Raises:
        ValueError: If zone identifiers are invalid, equal, unknown, or any coefficient is negative.

    Examples:
        >>> validate_thermal_coupling_properties("Z1", "Z2", 10.0, 1.0, 0.5, ["Z1", "Z2"]).transmission_heat_transfer_w_k
        10.0

    Tests:
        Unit tests:
            - tests/test_thermal_coupling.py::test_validate_thermal_coupling_properties_normal_boundary_and_sign
        Validation cases:
            - none_in_v0_6

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    zone_from = _validate_zone_id(zone_from_id, "zone_from_id")
    zone_to = _validate_zone_id(zone_to_id, "zone_to_id")
    if zone_from == zone_to:
        raise ValueError("zone_from_id and zone_to_id must be different thermal zones")
    if known_zone_ids is not None:
        known = {_validate_zone_id(zone_id, "known_zone_id") for zone_id in known_zone_ids}
        missing = {zone_from, zone_to} - known
        if missing:
            raise ValueError(f"Unknown thermal-zone identifiers in coupling pair: {sorted(missing)}")
    return ThermalCouplingProperties(
        zone_from_id=zone_from,
        zone_to_id=zone_to,
        transmission_heat_transfer_w_k=_non_negative_float(transmission_heat_transfer_w_k, "transmission_heat_transfer_w_k"),
        ventilation_heat_transfer_from_to_w_k=_non_negative_float(ventilation_heat_transfer_from_to_w_k, "ventilation_heat_transfer_from_to_w_k"),
        ventilation_heat_transfer_to_from_w_k=_non_negative_float(ventilation_heat_transfer_to_from_w_k, "ventilation_heat_transfer_to_from_w_k"),
    )



def summarize_thermal_coupling_input(
    selection: str,
    zone_ids: Sequence[str],
    coupling_properties: Sequence[Mapping[str, object]] | None = None,
) -> dict[str, object]:
    """
    Summary:
        Summarize and precheck a Clause 6.4.7 thermal-coupling choice for a case input file.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.4.7
        Annex: Annex A, Annex B, and Annex D reference
        Equation/Table: Table A.7, Table A.8, Table B.7, and Table B.8
        Audit ID: ISO52016_TBL_A_7 / ISO52016_TBL_A_8 / ISO52016_TBL_B_7 / ISO52016_TBL_B_8
        Normative status: normative template and informative default choice/value metadata

    Mathematical form:
        If selection is thermally_uncoupled, no inter-zone heat transfer is modelled; if thermally_coupled, Annex D is required.

    Parameters:
        selection:
            Type: str
            Unit: dimensionless identifier
            Meaning: Thermal-coupling method choice.
            Valid range: thermally_uncoupled, thermally_coupled, or both_methods_allowed.
            Source: national/regional data sheet, explicit input, or explicit Annex B default selection
        zone_ids:
            Type: Sequence[str]
            Unit: dimensionless identifiers
            Meaning: Thermal zones present in the case.
            Valid range: at least one unique non-empty identifier.
            Source: input/schema/zoning procedure
        coupling_properties:
            Type: Sequence[Mapping[str, object]] | None
            Unit: mixed fields
            Meaning: Optional Table A.8/B.8 coupling-property records for thermally coupled calculations.
            Valid range: None or records accepted by validate_thermal_coupling_properties.
            Source: explicit input; no Table B.8 numeric defaults are available

    Returns:
        Type: dict[str, object]
        Unit: mixed metadata
        Meaning: Precheck summary with selection, required follow-up, and normalized coupling-property records.

    Assumptions:
        - The package is only prechecking the choice and inputs in v0.7; Annex D helper terms are implemented but the complete solver is not implemented.
        - Coupled-zone numerical solution is deferred to a later Annex D implementation.

    Sign convention:
        - Heat-transfer coefficients in coupling_properties are non-negative.
        - Directional ventilation coefficients keep the specified zone direction.

    Unit convention:
        - Heat-transfer coefficients are W/K.
        - No unit conversion is performed.

    Applicability:
        - Valid for package runners that need to document whether a case is uncoupled or requires Annex D.

    Limitations:
        - This function does not calculate any heating/cooling need, load, or temperature.
        - This function does not implement Annex D thermal-balance modifications.

    Raises:
        ValueError: If the selection, zone identifiers, or coupling-property records are invalid.

    Examples:
        >>> summarize_thermal_coupling_input("thermally_uncoupled", ["Z1"])["annex_d_solver_required"]
        False

    Tests:
        Unit tests:
            - tests/test_thermal_coupling.py::test_summarize_uncoupled_input
            - tests/test_thermal_coupling.py::test_summarize_coupled_input_requires_annex_d_solver
        Validation cases:
            - none_in_v0_6

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    normalized_selection = validate_thermal_coupling_selection(selection)
    if not isinstance(zone_ids, Sequence) or isinstance(zone_ids, (str, bytes)):
        raise ValueError("zone_ids must be a sequence of thermal-zone identifiers")
    normalized_zone_ids = [_validate_zone_id(zone_id, "zone_id") for zone_id in zone_ids]
    if not normalized_zone_ids:
        raise ValueError("at least one thermal zone is required")
    if len(set(normalized_zone_ids)) != len(normalized_zone_ids):
        raise ValueError("zone_ids must be unique")

    coupling_properties = list(coupling_properties or [])

    if normalized_selection == "thermally_uncoupled":
        if coupling_properties:
            raise ValueError("coupling_properties must be empty for a thermally_uncoupled calculation")
        return {
            "selection": normalized_selection,
            "zone_count": len(normalized_zone_ids),
            "status": "thermally_uncoupled_no_interzone_heat_transfer_modelled",
            "annex_d_solver_required": False,
            "annex_d_solver_implemented": False,
            "coupling_properties": [],
            "comments": "Inter-zone thermal transmission, ventilation, and air-circulation exchange are ignored for the selected uncoupled calculation.",
        }

    if normalized_selection == "both_methods_allowed":
        if coupling_properties:
            raise ValueError("coupling_properties must be attached to a concrete thermally_coupled calculation, not to both_methods_allowed policy metadata")
        return {
            "selection": normalized_selection,
            "zone_count": len(normalized_zone_ids),
            "status": "policy_allows_both_methods_no_calculation_method_selected",
            "annex_d_solver_required": "depends_on_selected_method",
            "annex_d_solver_implemented": False,
            "coupling_properties": [],
            "comments": "A concrete case must still select either thermally_uncoupled or thermally_coupled before thermal calculation.",
        }

    if len(normalized_zone_ids) < 2:
        raise ValueError("thermally_coupled calculation requires at least two thermal zones")
    if not coupling_properties:
        raise ValueError("thermally_coupled calculation requires explicit coupling_properties; Table B.8 provides no numeric defaults")

    normalized_properties = []
    for item in coupling_properties:
        props = validate_thermal_coupling_properties(
            zone_from_id=str(item["zone_from_id"]),
            zone_to_id=str(item["zone_to_id"]),
            transmission_heat_transfer_w_k=float(item.get("transmission_heat_transfer_w_k", 0.0)),
            ventilation_heat_transfer_from_to_w_k=float(item.get("ventilation_heat_transfer_from_to_w_k", 0.0)),
            ventilation_heat_transfer_to_from_w_k=float(item.get("ventilation_heat_transfer_to_from_w_k", 0.0)),
            known_zone_ids=normalized_zone_ids,
        )
        normalized_properties.append({
            "zone_from_id": props.zone_from_id,
            "zone_to_id": props.zone_to_id,
            "transmission_heat_transfer_w_k": props.transmission_heat_transfer_w_k,
            "ventilation_heat_transfer_from_to_w_k": props.ventilation_heat_transfer_from_to_w_k,
            "ventilation_heat_transfer_to_from_w_k": props.ventilation_heat_transfer_to_from_w_k,
        })

    return {
        "selection": normalized_selection,
        "zone_count": len(normalized_zone_ids),
        "status": "thermally_coupled_inputs_prechecked_annex_d_solver_not_implemented",
        "annex_d_solver_required": True,
        "annex_d_solver_implemented": False,
        "coupling_properties": normalized_properties,
        "comments": "Thermally coupled calculation rules are referred to Annex D and are not implemented in v0.7; Annex D helper terms are implemented but the complete solver is not implemented.",
    }
