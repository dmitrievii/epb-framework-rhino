"""Hourly node-property helpers for ISO 52016-1 Clause 6.5.7.

This module implements the selected conversion formulae that map construction
properties to node conductances and areal heat capacities for the Clause 6.5
hourly matrix method. It intentionally stops at node-property preparation and
does not assemble or solve the full hourly matrix.
"""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any


MASS_DISTRIBUTION_CLASSES = {"I", "E", "IE", "D", "M"}
HEAT_CAPACITY_CLASS_VALUES_J_M2K = {
    "very_light": 50_000.0,
    "light": 75_000.0,
    "medium": 110_000.0,
    "heavy": 175_000.0,
    "very_heavy": 250_000.0,
}
SOLAR_ABSORPTION_CATEGORIES = {
    "category_1_light_colour": 0.3,
    "category_2_intermediate_colour": 0.6,
    "category_3_dark_colour": 0.9,
}


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause657_hourly_node_properties.json"


def _as_float(value: float, name: str) -> float:
    try:
        return float(value)
    except (TypeError, ValueError) as exc:
        raise ValueError(f"{name} must be numeric") from exc


def _as_positive_float(value: float, name: str) -> float:
    number = _as_float(value, name)
    if number <= 0.0:
        raise ValueError(f"{name} must be greater than zero")
    return number


def _as_non_negative_float(value: float, name: str) -> float:
    number = _as_float(value, name)
    if number < 0.0:
        raise ValueError(f"{name} must be greater than or equal to zero")
    return number


def _normalise_mass_class(mass_distribution_class: str) -> str:
    value = str(mass_distribution_class).strip().upper()
    if value not in MASS_DISTRIBUTION_CLASSES:
        raise ValueError(f"mass_distribution_class must be one of {sorted(MASS_DISTRIBUTION_CLASSES)}")
    return value


def load_hourly_node_properties_metadata() -> dict[str, Any]:
    """
    Summary:
        Load traceability metadata for the Clause 6.5.7 hourly node-property helper implementation.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.7
        Annex: A and B
        Equation/Table: Equations (43) to (52); Tables A.13 to A.15 and B.13 to B.15
        Audit ID: ISO52016_CLAUSE_657_METADATA
        Normative status: normative equations with normative/informative table metadata

    Mathematical form:
        Read-only metadata lookup; no thermal calculation is performed.

    Parameters:
        None:
            Type: None
            Unit: dimensionless
            Meaning: This function takes no parameters.
            Valid range: not applicable
            Source: package data file

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless metadata
        Meaning: Metadata describing implemented Clause 6.5.7 node-property equations and choice tables.

    Assumptions:
        - The package data file is distributed with the generated package.
        - Metadata are short traceability descriptions and do not reproduce copyrighted standard text.

    Sign convention:
        - Not applicable; this function only loads metadata.

    Unit convention:
        - Units are stored as strings in the metadata file.

    Applicability:
        - Applies to audit/reporting uses of the v0.29 Clause 6.5.7 helper layer.

    Limitations:
        - Does not validate completeness against the full standard.

    Raises:
        FileNotFoundError: If the metadata file is missing.
        json.JSONDecodeError: If the metadata file is not valid JSON.

    Examples:
        >>> load_hourly_node_properties_metadata()["clause"]
        '6.5.7'

    Tests:
        Unit tests:
            - tests/test_hourly_node_properties.py::test_metadata_loads
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return json.loads(_data_path().read_text(encoding="utf-8"))


def opaque_node_conductances_43(thermal_resistance_m2k_w: float) -> dict[str, float]:
    """
    Summary:
        Calculate the four inter-node conductances for an opaque building element in the hourly model.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.7.2
        Annex: None
        Equation/Table: Equation (43)
        Audit ID: ISO52016_EQ_43
        Normative status: normative

    Mathematical form:
        h_pl4 = h_pl1 = 6 / R_c and h_pl2 = h_pl3 = 3 / R_c.

    Parameters:
        thermal_resistance_m2k_w:
            Type: float
            Unit: m²·K/W
            Meaning: Thermal resistance of the opaque building element.
            Valid range: > 0 m²·K/W
            Source: Clause 6.5.8 / explicit input

    Returns:
        Type: dict[str, float]
        Unit: W/(m²·K)
        Meaning: Conductances h_pl1, h_pl2, h_pl3, and h_pl4 for the opaque element node chain.

    Assumptions:
        - The prescribed five-node opaque-element conversion is selected.
        - Surface heat-transfer coefficients are handled separately.

    Sign convention:
        - Conductances are non-negative coefficients; heat-flow signs are handled in the node-balance equations.

    Unit convention:
        - Input resistance is m²·K/W; returned conductances are W/(m²·K).

    Applicability:
        - Applies to opaque hourly building elements such as walls and roofs using the prescribed conversion.

    Limitations:
        - Does not calculate the resistance from material layers.

    Raises:
        ValueError: If thermal_resistance_m2k_w is not greater than zero.

    Examples:
        >>> opaque_node_conductances_43(2.0)["h_pl1_w_m2k"]
        3.0

    Tests:
        Unit tests:
            - tests/test_hourly_node_properties.py::test_opaque_node_conductances_43
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    resistance = _as_positive_float(thermal_resistance_m2k_w, "thermal_resistance_m2k_w")
    return {
        "h_pl1_w_m2k": 6.0 / resistance,
        "h_pl2_w_m2k": 3.0 / resistance,
        "h_pl3_w_m2k": 3.0 / resistance,
        "h_pl4_w_m2k": 6.0 / resistance,
    }


def opaque_node_heat_capacities_44_to_47_j_m2k(
    areal_heat_capacity_j_m2k: float,
    mass_distribution_class: str,
) -> dict[str, float]:
    """
    Summary:
        Distribute opaque-element areal heat capacity over the five hourly model nodes.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.7.2
        Annex: A and B
        Equation/Table: Equations (44), (45), (46), (47a), and (47b); Tables A.13/B.13 and A.14/B.14
        Audit ID: ISO52016_EQ_44_TO_47B
        Normative status: normative equations with normative/informative class metadata

    Mathematical form:
        Capacity fractions are assigned according to mass-distribution classes I, E, IE, D, and M.

    Parameters:
        areal_heat_capacity_j_m2k:
            Type: float
            Unit: J/(m²·K)
            Meaning: Opaque-element areal heat capacity kappa_m.
            Valid range: >= 0 J/(m²·K)
            Source: Table A.14/B.14 or explicit input
        mass_distribution_class:
            Type: str
            Unit: dimensionless class identifier
            Meaning: Distribution class I, E, IE, D, or M.
            Valid range: I, E, IE, D, M
            Source: Table A.13/B.13 or explicit input

    Returns:
        Type: dict[str, float]
        Unit: J/(m²·K)
        Meaning: Areal heat capacities kappa_pl1 through kappa_pl5.

    Assumptions:
        - The prescribed five-node opaque-element heat-capacity distribution is selected.
        - The class has already been chosen explicitly by the caller.

    Sign convention:
        - Heat capacities are non-negative storage coefficients.

    Unit convention:
        - Returned node heat capacities preserve the input J/(m²·K) basis.

    Applicability:
        - Applies to opaque hourly elements using the prescribed Clause 6.5.7.2 node conversion.

    Limitations:
        - Does not infer construction class from layer materials.

    Raises:
        ValueError: If the heat capacity is negative or the class is unknown.

    Examples:
        >>> opaque_node_heat_capacities_44_to_47_j_m2k(80000, "IE")["kappa_pl1_j_m2k"]
        40000.0

    Tests:
        Unit tests:
            - tests/test_hourly_node_properties.py::test_opaque_heat_capacity_classes_sum_to_total
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    kappa = _as_non_negative_float(areal_heat_capacity_j_m2k, "areal_heat_capacity_j_m2k")
    cls = _normalise_mass_class(mass_distribution_class)
    if cls == "I":
        values = [0.0, 0.0, 0.0, 0.0, kappa]
    elif cls == "E":
        values = [kappa, 0.0, 0.0, 0.0, 0.0]
    elif cls == "IE":
        values = [kappa / 2.0, 0.0, 0.0, 0.0, kappa / 2.0]
    elif cls == "D":
        values = [kappa / 8.0, kappa / 4.0, kappa / 4.0, kappa / 4.0, kappa / 8.0]
    else:  # M
        values = [0.0, 0.0, kappa, 0.0, 0.0]
    return {f"kappa_pl{i + 1}_j_m2k": value for i, value in enumerate(values)}


def ground_node_conductances_48(
    effective_thermal_resistance_m2k_w: float,
    ground_layer_thermal_resistance_m2k_w: float,
) -> dict[str, float]:
    """
    Summary:
        Calculate inter-node conductances for a five-node ground-coupled building element model.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.7.3
        Annex: None
        Equation/Table: Equation (48)
        Audit ID: ISO52016_EQ_48
        Normative status: normative

    Mathematical form:
        h_pl4 = 4/R_c, h_pl3 = 2/R_c, h_pl2 = 1/(R_c/4 + R_gr/2), and h_pl1 = 2/R_gr.

    Parameters:
        effective_thermal_resistance_m2k_w:
            Type: float
            Unit: m²·K/W
            Meaning: Effective thermal resistance of the ground floor element including ground effect.
            Valid range: > 0 m²·K/W
            Source: Clause 6.5.8.2 / explicit input
        ground_layer_thermal_resistance_m2k_w:
            Type: float
            Unit: m²·K/W
            Meaning: Thermal resistance of the fixed ground layer.
            Valid range: > 0 m²·K/W
            Source: Clause 6.5.8.2 / explicit input

    Returns:
        Type: dict[str, float]
        Unit: W/(m²·K)
        Meaning: Conductances h_pl1, h_pl2, h_pl3, and h_pl4 for the ground-coupled node chain.

    Assumptions:
        - The prescribed five-node ground-coupled conversion is selected.
        - Ground thermal properties are supplied from an upstream ISO 13789/ISO 13370 route or explicit input.

    Sign convention:
        - Conductances are non-negative coefficients; heat-flow signs are handled in balance equations.

    Unit convention:
        - Input resistances are m²·K/W; returned conductances are W/(m²·K).

    Applicability:
        - Applies to hourly elements in thermal contact with the ground.

    Limitations:
        - Does not calculate ground resistances or virtual ground temperature.

    Raises:
        ValueError: If either resistance is not greater than zero.

    Examples:
        >>> round(ground_node_conductances_48(2.0, 1.0)["h_pl2_w_m2k"], 6)
        1.0

    Tests:
        Unit tests:
            - tests/test_hourly_node_properties.py::test_ground_node_conductances_48
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    rc = _as_positive_float(effective_thermal_resistance_m2k_w, "effective_thermal_resistance_m2k_w")
    rgr = _as_positive_float(ground_layer_thermal_resistance_m2k_w, "ground_layer_thermal_resistance_m2k_w")
    return {
        "h_pl1_w_m2k": 2.0 / rgr,
        "h_pl2_w_m2k": 1.0 / (rc / 4.0 + rgr / 2.0),
        "h_pl3_w_m2k": 2.0 / rc,
        "h_pl4_w_m2k": 4.0 / rc,
    }


def virtual_ground_combined_surface_conductance_49_w_m2k(
    virtual_ground_layer_thermal_resistance_m2k_w: float,
) -> float:
    """
    Summary:
        Calculate the combined external-side conductance used for the virtual ground layer.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.7.3
        Annex: None
        Equation/Table: Equation (49)
        Audit ID: ISO52016_EQ_49
        Normative status: normative

    Mathematical form:
        h_ce + h_re = 1 / R_gr,vi.

    Parameters:
        virtual_ground_layer_thermal_resistance_m2k_w:
            Type: float
            Unit: m²·K/W
            Meaning: Thermal resistance of the virtual ground layer.
            Valid range: > 0 m²·K/W
            Source: Clause 6.5.8.2 / explicit input

    Returns:
        Type: float
        Unit: W/(m²·K)
        Meaning: Combined external-side conductance representing the virtual ground layer.

    Assumptions:
        - The prescribed virtual-ground representation is selected.
        - Separate h_ce and h_re are not split by this helper.

    Sign convention:
        - The value is a positive conductance coefficient.

    Unit convention:
        - Input resistance is m²·K/W; output conductance is W/(m²·K).

    Applicability:
        - Applies to hourly ground-coupled building elements using the prescribed conversion.

    Limitations:
        - Does not calculate the virtual ground resistance.

    Raises:
        ValueError: If the virtual ground resistance is not greater than zero.

    Examples:
        >>> virtual_ground_combined_surface_conductance_49_w_m2k(2.0)
        0.5

    Tests:
        Unit tests:
            - tests/test_hourly_node_properties.py::test_virtual_ground_combined_surface_conductance_49
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    resistance = _as_positive_float(
        virtual_ground_layer_thermal_resistance_m2k_w,
        "virtual_ground_layer_thermal_resistance_m2k_w",
    )
    return 1.0 / resistance


def ground_node_heat_capacities_50_j_m2k(
    areal_heat_capacity_j_m2k: float,
    ground_areal_heat_capacity_j_m2k: float,
    mass_distribution_class: str,
) -> dict[str, float]:
    """
    Summary:
        Distribute ground-coupled element and fixed-ground areal heat capacity over the five hourly nodes.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.7.3
        Annex: A and B
        Equation/Table: Equations (50a) to (50f); Tables A.13/B.13 and A.14/B.14
        Audit ID: ISO52016_EQ_50A_TO_50F
        Normative status: normative equations with normative/informative class metadata

    Mathematical form:
        Ground floor element capacity is distributed over nodes pl3-pl5 by class, with pl2 assigned to fixed ground and pl1 assigned zero virtual-ground capacity.

    Parameters:
        areal_heat_capacity_j_m2k:
            Type: float
            Unit: J/(m²·K)
            Meaning: Areal heat capacity kappa_m of the ground floor element.
            Valid range: >= 0 J/(m²·K)
            Source: Table A.14/B.14 or explicit input
        ground_areal_heat_capacity_j_m2k:
            Type: float
            Unit: J/(m²·K)
            Meaning: Areal heat capacity of the fixed ground layer.
            Valid range: >= 0 J/(m²·K)
            Source: Clause 6.5.8.2 / explicit input
        mass_distribution_class:
            Type: str
            Unit: dimensionless class identifier
            Meaning: Distribution class I, E, IE, D, or M.
            Valid range: I, E, IE, D, M
            Source: Table A.13/B.13 or explicit input

    Returns:
        Type: dict[str, float]
        Unit: J/(m²·K)
        Meaning: Areal heat capacities kappa_pl1 through kappa_pl5 for the ground-coupled model.

    Assumptions:
        - The virtual ground node has zero areal heat capacity.
        - The fixed ground layer capacity is assigned to node pl2.

    Sign convention:
        - Heat capacities are non-negative storage coefficients.

    Unit convention:
        - Returned node heat capacities preserve the input J/(m²·K) basis.

    Applicability:
        - Applies to hourly elements in thermal contact with the ground.

    Limitations:
        - Does not infer construction class from layer materials.

    Raises:
        ValueError: If a capacity is negative or the class is unknown.

    Examples:
        >>> ground_node_heat_capacities_50_j_m2k(80000, 120000, "M")["kappa_pl4_j_m2k"]
        80000.0

    Tests:
        Unit tests:
            - tests/test_hourly_node_properties.py::test_ground_heat_capacity_classes_include_ground_node
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    kappa = _as_non_negative_float(areal_heat_capacity_j_m2k, "areal_heat_capacity_j_m2k")
    ground_kappa = _as_non_negative_float(ground_areal_heat_capacity_j_m2k, "ground_areal_heat_capacity_j_m2k")
    cls = _normalise_mass_class(mass_distribution_class)
    if cls == "I":
        pl3, pl4, pl5 = 0.0, 0.0, kappa
    elif cls == "E":
        pl3, pl4, pl5 = kappa, 0.0, 0.0
    elif cls == "IE":
        pl3, pl4, pl5 = kappa / 2.0, 0.0, kappa / 2.0
    elif cls == "D":
        pl3, pl4, pl5 = kappa / 4.0, kappa / 2.0, kappa / 4.0
    else:  # M
        pl3, pl4, pl5 = 0.0, kappa, 0.0
    return {
        "kappa_pl1_j_m2k": 0.0,
        "kappa_pl2_j_m2k": ground_kappa,
        "kappa_pl3_j_m2k": pl3,
        "kappa_pl4_j_m2k": pl4,
        "kappa_pl5_j_m2k": pl5,
    }


def transparent_node_conductance_51_w_m2k(thermal_resistance_m2k_w: float) -> float:
    """
    Summary:
        Calculate the inter-node conductance for a window, door, or curtain walling element.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.7.4
        Annex: None
        Equation/Table: Equation (51)
        Audit ID: ISO52016_EQ_51
        Normative status: normative

    Mathematical form:
        h_pl1 = 1 / R_c.

    Parameters:
        thermal_resistance_m2k_w:
            Type: float
            Unit: m²·K/W
            Meaning: Thermal resistance of the transparent, door, or curtain walling element.
            Valid range: > 0 m²·K/W
            Source: Clause 6.5.8 / explicit input

    Returns:
        Type: float
        Unit: W/(m²·K)
        Meaning: Conductance between nodes pl1 and pl2.

    Assumptions:
        - The prescribed two-node transparent-element conversion is selected.
        - Surface heat-transfer coefficients are handled separately.

    Sign convention:
        - Conductance is a non-negative coefficient.

    Unit convention:
        - Input resistance is m²·K/W; output conductance is W/(m²·K).

    Applicability:
        - Applies to windows, doors, and curtain walling elements in the hourly method.

    Limitations:
        - Does not calculate the resistance from U-value and surface resistances.

    Raises:
        ValueError: If thermal_resistance_m2k_w is not greater than zero.

    Examples:
        >>> transparent_node_conductance_51_w_m2k(0.5)
        2.0

    Tests:
        Unit tests:
            - tests/test_hourly_node_properties.py::test_transparent_node_conductance_and_capacity
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    resistance = _as_positive_float(thermal_resistance_m2k_w, "thermal_resistance_m2k_w")
    return 1.0 / resistance


def transparent_node_heat_capacities_52_j_m2k() -> dict[str, float]:
    """
    Summary:
        Return zero node heat capacities for a transparent element in the prescribed two-node model.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.7.4
        Annex: None
        Equation/Table: Equation (52)
        Audit ID: ISO52016_EQ_52
        Normative status: normative

    Mathematical form:
        kappa_pl1 = kappa_pl2 = 0.

    Parameters:
        None:
            Type: None
            Unit: dimensionless
            Meaning: This function takes no parameters.
            Valid range: not applicable
            Source: prescribed transparent-element conversion

    Returns:
        Type: dict[str, float]
        Unit: J/(m²·K)
        Meaning: Zero areal heat capacities for nodes pl1 and pl2.

    Assumptions:
        - The prescribed transparent-element heat-capacity treatment is selected.

    Sign convention:
        - Heat capacities are zero storage coefficients.

    Unit convention:
        - Returned values are in J/(m²·K).

    Applicability:
        - Applies to windows, doors, and curtain walling elements in the hourly method.

    Limitations:
        - Does not model dynamic glazing storage effects beyond the prescribed simplification.

    Raises:
        None: This function has no runtime error path.

    Examples:
        >>> transparent_node_heat_capacities_52_j_m2k()["kappa_pl2_j_m2k"]
        0.0

    Tests:
        Unit tests:
            - tests/test_hourly_node_properties.py::test_transparent_node_conductance_and_capacity
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return {"kappa_pl1_j_m2k": 0.0, "kappa_pl2_j_m2k": 0.0}


def get_table_b14_opaque_ground_areal_heat_capacity_classes() -> dict[str, float]:
    """
    Summary:
        Return the informative Table B.14 areal heat-capacity class values used by Clause 6.5.7.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.7.2 and 6.5.7.3
        Annex: B
        Equation/Table: Table B.14
        Audit ID: ISO52016_TBL_B_14
        Normative status: informative

    Mathematical form:
        Static lookup of specific areal heat-capacity classes.

    Parameters:
        None:
            Type: None
            Unit: dimensionless
            Meaning: This function takes no parameters.
            Valid range: not applicable
            Source: package metadata

    Returns:
        Type: dict[str, float]
        Unit: J/(m²·K)
        Meaning: Mapping from class key to areal heat capacity value.

    Assumptions:
        - Values are exposed for explicit caller selection only.
        - No default class is applied automatically.

    Sign convention:
        - Heat-capacity class values are non-negative.

    Unit convention:
        - Values are in J/(m²·K).

    Applicability:
        - Applies when the user explicitly selects the informative default class values.

    Limitations:
        - Does not classify an actual construction assembly.

    Raises:
        None: This function has no runtime error path.

    Examples:
        >>> get_table_b14_opaque_ground_areal_heat_capacity_classes()["medium"]
        110000.0

    Tests:
        Unit tests:
            - tests/test_hourly_node_properties.py::test_table_b14_heat_capacity_values
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return dict(HEAT_CAPACITY_CLASS_VALUES_J_M2K)


def get_table_b15_solar_absorption_categories() -> dict[str, float]:
    """
    Summary:
        Return the informative Table B.15 solar absorption category values for external opaque surfaces.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.7.2
        Annex: B
        Equation/Table: Table B.15
        Audit ID: ISO52016_TBL_B_15
        Normative status: informative

    Mathematical form:
        Static lookup of solar absorption coefficients by category.

    Parameters:
        None:
            Type: None
            Unit: dimensionless
            Meaning: This function takes no parameters.
            Valid range: not applicable
            Source: package metadata

    Returns:
        Type: dict[str, float]
        Unit: dimensionless
        Meaning: Mapping from absorption-category key to solar absorption coefficient.

    Assumptions:
        - Values are exposed for explicit caller selection only.
        - The Table B.15 default category is not applied automatically.

    Sign convention:
        - Coefficients are positive fractions.

    Unit convention:
        - Coefficients are dimensionless.

    Applicability:
        - Applies to external opaque surfaces when the user selects category-based absorption coefficients.

    Limitations:
        - Does not classify surface colour automatically.

    Raises:
        None: This function has no runtime error path.

    Examples:
        >>> get_table_b15_solar_absorption_categories()["category_2_intermediate_colour"]
        0.6

    Tests:
        Unit tests:
            - tests/test_hourly_node_properties.py::test_table_b15_solar_absorption_values
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return dict(SOLAR_ABSORPTION_CATEGORIES)


def summarize_hourly_node_properties_6_5_7(input_data: dict[str, Any]) -> dict[str, Any]:
    """
    Summary:
        Run a compact Clause 6.5.7 hourly node-property precheck for supplied opaque, ground, and transparent elements.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.7
        Annex: A and B
        Equation/Table: Equations (43) to (52); Tables A.13 to A.15 and B.13 to B.15
        Audit ID: ISO52016_CLAUSE_657_PRECHECK
        Normative status: normative equations with explicit metadata lookups

    Mathematical form:
        Applies the selected node-conductance and node-capacity helper functions to each supplied element block.

    Parameters:
        input_data:
            Type: dict[str, Any]
            Unit: mixed explicit input dictionary
            Meaning: Optional opaque_element, ground_element, and transparent_element blocks for node-property precheck.
            Valid range: Dictionary with positive resistances and non-negative heat capacities where relevant.
            Source: user input/schema/example

    Returns:
        Type: dict[str, Any]
        Unit: mixed result dictionary
        Meaning: Prechecked node counts, conductances, heat capacities, and metadata for the supplied element blocks.

    Assumptions:
        - Each element block is independent.
        - Input values are already normalized to the units stated by the function argument names.

    Sign convention:
        - Conductances and heat capacities are non-negative coefficients.

    Unit convention:
        - Resistances use m²·K/W; conductances use W/(m²·K); heat capacities use J/(m²·K).

    Applicability:
        - Applies to the v0.29 precheck layer before full hourly matrix assembly.

    Limitations:
        - Does not infer construction classes, calculate material properties, or assemble the full hourly matrix.

    Raises:
        ValueError: If any provided numeric input violates the required range.
        KeyError: If a provided element block is missing a required key.

    Examples:
        >>> result = summarize_hourly_node_properties_6_5_7({"opaque_element": {"thermal_resistance_m2k_w": 2, "areal_heat_capacity_j_m2k": 80000, "mass_distribution_class": "D"}})
        >>> result["opaque_element"]["node_count"]
        5

    Tests:
        Unit tests:
            - tests/test_hourly_node_properties.py::test_summarize_hourly_node_properties
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    result: dict[str, Any] = {
        "clause": "6.5.7",
        "status": "hourly_node_properties_precheck_completed_no_full_hourly_solver",
        "metadata": load_hourly_node_properties_metadata(),
    }
    if "opaque_element" in input_data:
        opaque = input_data["opaque_element"]
        result["opaque_element"] = {
            "node_count": 5,
            "conductances_w_m2k": opaque_node_conductances_43(opaque["thermal_resistance_m2k_w"]),
            "heat_capacities_j_m2k": opaque_node_heat_capacities_44_to_47_j_m2k(
                opaque["areal_heat_capacity_j_m2k"],
                opaque["mass_distribution_class"],
            ),
        }
    if "ground_element" in input_data:
        ground = input_data["ground_element"]
        result["ground_element"] = {
            "node_count": 5,
            "conductances_w_m2k": ground_node_conductances_48(
                ground["effective_thermal_resistance_m2k_w"],
                ground["ground_layer_thermal_resistance_m2k_w"],
            ),
            "virtual_ground_combined_surface_conductance_w_m2k": virtual_ground_combined_surface_conductance_49_w_m2k(
                ground["virtual_ground_layer_thermal_resistance_m2k_w"]
            ),
            "heat_capacities_j_m2k": ground_node_heat_capacities_50_j_m2k(
                ground["areal_heat_capacity_j_m2k"],
                ground["ground_areal_heat_capacity_j_m2k"],
                ground["mass_distribution_class"],
            ),
        }
    if "transparent_element" in input_data:
        transparent = input_data["transparent_element"]
        result["transparent_element"] = {
            "node_count": 2,
            "conductance_w_m2k": transparent_node_conductance_51_w_m2k(transparent["thermal_resistance_m2k_w"]),
            "heat_capacities_j_m2k": transparent_node_heat_capacities_52_j_m2k(),
        }
    result["table_b14_areal_heat_capacity_classes_j_m2k"] = get_table_b14_opaque_ground_areal_heat_capacity_classes()
    result["table_b15_solar_absorption_categories"] = get_table_b15_solar_absorption_categories()
    return result
