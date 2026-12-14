"""Monthly internal effective heat-capacity helpers for ISO 52016-1 Clause 6.6.9.

The functions in this module calculate or look up the monthly-method internal
thermal-capacity term needed by the Clause 6.6.10 utilization-factor block.
They implement Equation (126) and Table 21, and expose Annex A/B method-choice
metadata for Tables A.32, A.33, B.32, and B.33.
"""

from __future__ import annotations

from collections.abc import Mapping, Sequence
from typing import Any


def _as_float(value: float, name: str) -> float:
    try:
        return float(value)
    except (TypeError, ValueError) as exc:
        raise ValueError(f"{name} must be numeric") from exc


def _as_non_negative_float(value: float, name: str) -> float:
    number = _as_float(value, name)
    if number < 0.0:
        raise ValueError(f"{name} must be greater than or equal to zero")
    return number


def _normalise_class_name(construction_class: str) -> str:
    key = str(construction_class).strip().lower().replace(" ", "_").replace("-", "_")
    aliases = {
        "very_light": "very_light",
        "light": "light",
        "medium": "medium",
        "heavy": "heavy",
        "very_heavy": "very_heavy",
    }
    if key not in aliases:
        allowed = ", ".join(sorted(aliases))
        raise ValueError(f"construction_class must be one of: {allowed}")
    return aliases[key]


def _doc(summary: str, clause: str, equation: str, audit_id: str, math_form: str, returns: str, tests: str, limitations: str, example_call: str, example_result: str, normative_status: str = "normative") -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: {clause}
        Annex: None
        Equation/Table: {equation}
        Audit ID: {audit_id}
        Normative status: {normative_status}

    Mathematical form:
        {math_form}

    Parameters:
        input_values:
            Type: float, sequence, mapping, or string depending on the function signature.
            Unit: unit-explicit parameter names are used, e.g. J/(m2*K), m2, J/K, or dimensionless class identifiers.
            Meaning: Audited inputs required by the referenced ISO 52016-1 heat-capacity equation, table, or procedure.
            Valid range: Areas and areal heat capacities are non-negative; class identifiers must match Table 21 classes.
            Source: explicit user input, Annex A/B data-sheet value, ISO 13786 upstream route, or Table 21 class selection.

    Returns:
        Type: float or dict[str, object]
        Unit: {returns}
        Meaning: Calculated Clause 6.6.9 internal effective heat capacity value or structured precheck/table result.

    Assumptions:
        - Inputs refer to one thermally conditioned zone.
        - Detailed-method areal heat capacities are already determined externally according to the chosen ISO 13786 route.
        - Simple-method class selection is provided explicitly by the caller.

    Sign convention:
        - Internal effective heat capacity is non-negative.
        - No heat-flow sign convention is applied in this module.

    Unit convention:
        - Heat capacity is returned in J/K.
        - Specific Table 21 values are represented as J/(K*m2) multiplied by useful floor area in m2.
        - No implicit conversion from kJ, Wh/K, or kWh/K is performed.

    Applicability:
        - Applies to the ISO 52016-1 monthly calculation method for one thermally conditioned zone.
        - The detailed method applies only when the supplied element areal capacities are in direct thermal contact with the internal air of the zone.

    Limitations:
        - {limitations}
        - Does not calculate ISO 13786 internal areal heat capacity values.
        - Does not apply Annex B defaults silently.

    Raises:
        ValueError: If numerical inputs are outside the accepted range, required mapping fields are missing, or class identifiers are unsupported.

    Examples:
        >>> {example_call}
        {example_result}

    Tests:
        Unit tests:
            - {tests}
        Validation cases:
            - none_in_v0_13

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """


_TABLE21_SPECIFIC_HEAT_CAPACITY_J_M2K: dict[str, float] = {
    "very_light": 80_000.0,
    "light": 110_000.0,
    "medium": 165_000.0,
    "heavy": 260_000.0,
    "very_heavy": 370_000.0,
}

_INTERNAL_HEAT_CAPACITY_CHOICE_TABLES: dict[str, object] = {
    "table21_default_values": {
        "audit_id": "ISO52016_TBL_21",
        "status": "implemented_as_data",
        "description": "Default monthly-method internal effective heat-capacity classes expressed as specific heat capacity times useful floor area.",
        "specific_heat_capacity_j_m2k": dict(_TABLE21_SPECIFIC_HEAT_CAPACITY_J_M2K),
    },
    "table_a32_method_choice_template": {
        "audit_id": "ISO52016_TBL_A_32",
        "status": "implemented_as_data",
        "description": "Normative data-sheet template for choosing detailed method, simple method, or both for internal effective heat capacity.",
        "allowed_flags": ["only_detailed_method_allowed", "only_simple_method_allowed", "both_methods_allowed"],
        "rule": "only_one_yes_per_application_column",
    },
    "table_a33_simple_class_specification_template": {
        "audit_id": "ISO52016_TBL_A_33",
        "status": "implemented_as_data",
        "description": "Normative data-sheet template for specifying the meaning of very light, light, medium, heavy, and very heavy classes.",
        "classes": ["very_light", "light", "medium", "heavy", "very_heavy"],
        "specification": "free_text_in_national_or_project_data_sheet",
    },
    "table_b32_default_method_choice": {
        "audit_id": "ISO52016_TBL_B_32",
        "status": "implemented_as_data",
        "only_detailed_method_allowed": False,
        "only_simple_method_allowed": True,
        "both_methods_allowed": False,
    },
    "table_b33_default_class_specifications": {
        "audit_id": "ISO52016_TBL_B_33",
        "status": "implemented_as_data",
        "very_light": "Construction type is dominated by very light constructions as specified in Table B.14.",
        "light": "Construction type is dominated by light constructions as specified in Table B.14.",
        "medium": "Construction type is dominated by medium constructions as specified in Table B.14.",
        "heavy": "Construction type is dominated by heavy constructions as specified in Table B.14.",
        "very_heavy": "Construction type is dominated by very heavy constructions as specified in Table B.14.",
    },
}


def get_internal_heat_capacity_choice_tables() -> dict[str, object]:
    return dict(_INTERNAL_HEAT_CAPACITY_CHOICE_TABLES)


get_internal_heat_capacity_choice_tables.__doc__ = _doc(
    "Return implemented Clause 6.6.9 and Annex A/B metadata for internal effective heat capacity.",
    "6.6.9, Annex A, and Annex B",
    "Table 21; Tables A.32, A.33, B.32, and B.33",
    "ISO52016_TBL_21 / ISO52016_TBL_A_32 / ISO52016_TBL_A_33 / ISO52016_TBL_B_32 / ISO52016_TBL_B_33",
    "Data lookup only; no thermal equation is evaluated.",
    "dict with J/(K*m2), booleans, and class-specification text",
    "tests/test_monthly_heat_capacity.py::test_internal_heat_capacity_choice_tables_are_exposed",
    "The function exposes table metadata and default values but does not select or apply them to a case unless the caller explicitly uses them.",
    "get_internal_heat_capacity_choice_tables()['table_b32_default_method_choice']['only_simple_method_allowed']",
    "True",
    "normative/informative table data",
)


def get_table21_default_internal_effective_heat_capacity_classes() -> dict[str, float]:
    return dict(_TABLE21_SPECIFIC_HEAT_CAPACITY_J_M2K)


get_table21_default_internal_effective_heat_capacity_classes.__doc__ = _doc(
    "Return Table 21 default specific internal effective heat-capacity values by construction class.",
    "6.6.9",
    "Table 21",
    "ISO52016_TBL_21",
    "Data lookup only; class-specific Cm,int,eff/Ause values are returned.",
    "dict with J/(K*m2) values",
    "tests/test_monthly_heat_capacity.py::test_table21_class_values_are_available",
    "The caller must explicitly choose a class; no default class is selected by this function.",
    "get_table21_default_internal_effective_heat_capacity_classes()['medium']",
    "165000.0",
)


def get_table_b32_default_internal_heat_capacity_method_choice() -> dict[str, bool]:
    data = _INTERNAL_HEAT_CAPACITY_CHOICE_TABLES["table_b32_default_method_choice"]
    return {
        "only_detailed_method_allowed": bool(data["only_detailed_method_allowed"]),
        "only_simple_method_allowed": bool(data["only_simple_method_allowed"]),
        "both_methods_allowed": bool(data["both_methods_allowed"]),
    }


get_table_b32_default_internal_heat_capacity_method_choice.__doc__ = _doc(
    "Return Table B.32 informative default method choice for monthly internal effective heat capacity.",
    "Annex B",
    "Table B.32",
    "ISO52016_TBL_B_32",
    "Data lookup only; the informative default allows only the simple method.",
    "dict with boolean flags",
    "tests/test_monthly_heat_capacity.py::test_table_b32_default_method_choice",
    "The returned values are informative defaults and are not applied silently by calculation functions.",
    "get_table_b32_default_internal_heat_capacity_method_choice()['only_simple_method_allowed']",
    "True",
    "informative",
)


def get_table_b33_internal_heat_capacity_class_specifications() -> dict[str, str]:
    data = _INTERNAL_HEAT_CAPACITY_CHOICE_TABLES["table_b33_default_class_specifications"]
    return {key: str(value) for key, value in data.items() if key != "audit_id" and key != "status"}


get_table_b33_internal_heat_capacity_class_specifications.__doc__ = _doc(
    "Return Table B.33 informative specifications for monthly internal effective heat-capacity classes.",
    "Annex B",
    "Table B.33",
    "ISO52016_TBL_B_33",
    "Data lookup only; each class is described by reference to Table B.14 construction classes.",
    "dict with text specifications",
    "tests/test_monthly_heat_capacity.py::test_table_b33_class_specifications_reference_b14",
    "The descriptions are classification aids; they do not compute element areal heat capacities.",
    "'Table B.14' in get_table_b33_internal_heat_capacity_class_specifications()['heavy']",
    "True",
    "informative",
)


def table21_specific_internal_effective_heat_capacity_j_m2k(construction_class: str) -> float:
    key = _normalise_class_name(construction_class)
    return float(_TABLE21_SPECIFIC_HEAT_CAPACITY_J_M2K[key])


table21_specific_internal_effective_heat_capacity_j_m2k.__doc__ = _doc(
    "Look up the Table 21 specific internal effective heat-capacity value for a construction class.",
    "6.6.9",
    "Table 21",
    "ISO52016_TBL_21",
    "C_m,int,eff,ztc = c_class * A_use,ztc, so this function returns c_class.",
    "J/(K*m2)",
    "tests/test_monthly_heat_capacity.py::test_table21_class_lookup_medium",
    "The class must be selected explicitly; the function does not inspect construction layers or apply Table B.33 classification logic automatically.",
    "table21_specific_internal_effective_heat_capacity_j_m2k('medium')",
    "165000.0",
)


def simple_internal_effective_heat_capacity_j_k(construction_class: str, useful_floor_area_m2: float) -> float:
    area = _as_non_negative_float(useful_floor_area_m2, "useful_floor_area_m2")
    return table21_specific_internal_effective_heat_capacity_j_m2k(construction_class) * area


simple_internal_effective_heat_capacity_j_k.__doc__ = _doc(
    "Calculate monthly internal effective heat capacity using the Table 21 simple method.",
    "6.6.9",
    "Table 21",
    "ISO52016_TBL_21",
    "C_m,int,eff,ztc = c_class * A_use,ztc.",
    "J/K",
    "tests/test_monthly_heat_capacity.py::test_simple_internal_effective_heat_capacity_table21_medium",
    "The simple method only implements the Table 21 class values and does not determine which class applies to a building automatically.",
    "simple_internal_effective_heat_capacity_j_k('medium', 50.0)",
    "8250000.0",
)


def detailed_internal_effective_heat_capacity_j_k(elements: Sequence[Mapping[str, Any]]) -> float:
    if not isinstance(elements, Sequence) or isinstance(elements, (str, bytes)):
        raise ValueError("elements must be a sequence of mappings")
    total_j_k = 0.0
    for index, element in enumerate(elements):
        if not isinstance(element, Mapping):
            raise ValueError(f"elements[{index}] must be a mapping")
        if "internal_areal_heat_capacity_j_m2k" not in element:
            raise ValueError(f"elements[{index}] missing internal_areal_heat_capacity_j_m2k")
        if "area_m2" not in element:
            raise ValueError(f"elements[{index}] missing area_m2")
        kappa_j_m2k = _as_non_negative_float(element["internal_areal_heat_capacity_j_m2k"], f"elements[{index}].internal_areal_heat_capacity_j_m2k")
        area_m2 = _as_non_negative_float(element["area_m2"], f"elements[{index}].area_m2")
        total_j_k += kappa_j_m2k * area_m2
    return total_j_k


detailed_internal_effective_heat_capacity_j_k.__doc__ = _doc(
    "Calculate detailed-method internal effective heat capacity by summing element areal heat capacities times areas.",
    "6.6.9",
    "Equation (126)",
    "ISO52016_EQ_126",
    "C_m,int,eff,ztc = sum_j(kappa_int,j * A_j).",
    "J/K",
    "tests/test_monthly_heat_capacity.py::test_detailed_internal_effective_heat_capacity_equation_126",
    "The function uses supplied kappa_int,j values only; ISO 13786 Clause 7 and Annex C procedures are external-reference inputs in this package version.",
    "detailed_internal_effective_heat_capacity_j_k([{'internal_areal_heat_capacity_j_m2k': 100000.0, 'area_m2': 10.0}])",
    "1000000.0",
)


def summarize_monthly_internal_effective_heat_capacity_6_6_9(data: Mapping[str, Any]) -> dict[str, object]:
    if not isinstance(data, Mapping):
        raise ValueError("data must be a mapping")
    zone_id = str(data.get("zone_id", ""))
    if not zone_id:
        raise ValueError("zone_id must be provided")
    method = str(data.get("method", "")).strip().lower()
    if method not in {"simple", "detailed"}:
        raise ValueError("method must be either 'simple' or 'detailed'")

    if method == "simple":
        if "construction_class" not in data:
            raise ValueError("construction_class must be provided for simple method")
        if "useful_floor_area_m2" not in data:
            raise ValueError("useful_floor_area_m2 must be provided for simple method")
        construction_class = _normalise_class_name(data["construction_class"])
        specific_j_m2k = table21_specific_internal_effective_heat_capacity_j_m2k(construction_class)
        capacity_j_k = simple_internal_effective_heat_capacity_j_k(construction_class, data["useful_floor_area_m2"])
        method_source = "table21_simple_method_explicit_class_selection"
        details: dict[str, object] = {
            "construction_class": construction_class,
            "specific_internal_effective_heat_capacity_j_m2k": specific_j_m2k,
            "useful_floor_area_m2": float(data["useful_floor_area_m2"]),
        }
    else:
        elements = data.get("elements", [])
        capacity_j_k = detailed_internal_effective_heat_capacity_j_k(elements)
        method_source = "equation126_detailed_method_explicit_element_inputs"
        details = {"elements_count": len(elements)}

    return {
        "status": "clause_6_6_9_monthly_internal_effective_heat_capacity_precheck_completed",
        "zone_id": zone_id,
        "method": method,
        "method_source": method_source,
        "internal_effective_heat_capacity_j_k": capacity_j_k,
        "details": details,
    }


summarize_monthly_internal_effective_heat_capacity_6_6_9.__doc__ = _doc(
    "Run a structured precheck for Clause 6.6.9 monthly internal effective heat capacity.",
    "6.6.9",
    "Equation (126) and Table 21",
    "ISO52016_EQ_126 / ISO52016_TBL_21",
    "If method is detailed, evaluate Equation (126); if method is simple, evaluate Table 21 class value times useful floor area.",
    "dict with J/K fields",
    "tests/test_monthly_heat_capacity.py::test_summarize_monthly_internal_effective_heat_capacity_simple_method",
    "This wrapper is a precheck, not a full monthly-model orchestration; construction classification and ISO 13786 are upstream/external inputs.",
    "summarize_monthly_internal_effective_heat_capacity_6_6_9({'zone_id': 'ZT1', 'method': 'simple', 'construction_class': 'medium', 'useful_floor_area_m2': 50.0})['internal_effective_heat_capacity_j_k']",
    "8250000.0",
)
