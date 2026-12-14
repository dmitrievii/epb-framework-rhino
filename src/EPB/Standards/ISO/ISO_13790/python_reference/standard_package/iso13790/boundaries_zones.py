"""ISO 13790:2008 Clause 6 boundaries, zones and area handling.

Implemented source references
-----------------------------
- Clause 6.1: the calculation boundary is defined before zoning and applies to
  all calculation methods.
- Clause 6.2: the building boundary consists of elements separating conditioned
  spaces from external environment, adjacent buildings or unconditioned spaces;
  unconditioned spaces included inside the boundary are treated as conditioned.
- Clause 6.3.2: single-zone / uncoupled multi-zone / coupled multi-zone decision
  logic and zoning criteria.
- Clause 6.3.3.1.1, Eq. (1)--(2): area-weighted heating and cooling set-points.
- Clause 6.3.3.1.2: area-weighted aggregation of other use-related inputs.
- Clause 6.3.3.2: uncoupled zones are independent single-zone calculations.
- Clause 6.3.3.3: coupled zones are routed to Annex B.
- Clause 6.4: conditioned floor area and consistency checks.

The module intentionally implements decision logic and data consistency checks in
addition to equations (1) and (2), because Clause 6 is mostly procedural.
"""
from __future__ import annotations

from dataclasses import dataclass
from math import isfinite
from typing import Iterable, Literal, Mapping, Sequence

ZoneCalculationType = Literal["single_zone", "multi_zone_uncoupled", "multi_zone_coupled"]
DimensionSystem = Literal["internal", "overall_internal", "external"]


class ISO13790ZoningValueError(ValueError):
    """Raised when a Clause 6 zoning input is outside its valid domain."""


def _finite(name: str, value: float) -> float:
    value = float(value)
    if not isfinite(value):
        raise ISO13790ZoningValueError(f"{name} must be finite, got {value!r}")
    return value


def _non_negative(name: str, value: float) -> float:
    value = _finite(name, value)
    if value < 0.0:
        raise ISO13790ZoningValueError(f"{name} must be >= 0, got {value!r}")
    return value


def _positive(name: str, value: float) -> float:
    value = _finite(name, value)
    if value <= 0.0:
        raise ISO13790ZoningValueError(f"{name} must be > 0, got {value!r}")
    return value


@dataclass(frozen=True)
class Space:
    """Minimal space-level data needed for ISO 13790 Clause 6 zoning checks.

    heating_system_id, cooling_system_id and ventilation_system_id are intentionally
    strings, because Clause 6 only checks equality of service/system assignment.
    The actual system calculation is outside Clause 6.
    """

    name: str
    area_f_m2: float
    theta_h_set_deg_c: float
    theta_c_set_deg_c: float | None = None
    mechanically_cooled: bool = False
    heating_system_id: str | None = None
    cooling_system_id: str | None = None
    ventilation_system_id: str | None = None
    ventilation_flow_m3_s: float | None = None
    doors_frequently_open: bool = False
    conditioned: bool = True
    include_unconditioned_inside_boundary_as_conditioned: bool = False

    def effective_conditioned(self) -> bool:
        return self.conditioned or self.include_unconditioned_inside_boundary_as_conditioned

    def area(self) -> float:
        return _non_negative(f"area_f_m2[{self.name}]", self.area_f_m2)


@dataclass(frozen=True)
class SingleZoneCriteria:
    """Pass/fail decomposition of ISO 13790:2008 Clause 6.3.2.1."""

    heating_setpoint_difference_le_4k: bool
    cooling_status_and_setpoint_difference_le_4k: bool
    same_heating_and_cooling_systems: bool
    ventilation_same_system_80_percent_area: bool
    ventilation_rate_factor_4_within_80_percent_area_or_doors_open: bool

    @property
    def all_pass(self) -> bool:
        return all(
            (
                self.heating_setpoint_difference_le_4k,
                self.cooling_status_and_setpoint_difference_le_4k,
                self.same_heating_and_cooling_systems,
                self.ventilation_same_system_80_percent_area,
                self.ventilation_rate_factor_4_within_80_percent_area_or_doors_open,
            )
        )


@dataclass(frozen=True)
class ZoningDecision:
    calculation_type: ZoneCalculationType
    criteria: SingleZoneCriteria | None
    reason: str
    route: str


@dataclass(frozen=True)
class ConditionedFloorAreaReport:
    total_area_f_m2: float
    zone_areas_m2: Mapping[str, float]
    dimension_system: DimensionSystem
    consistent: bool
    difference_m2: float


def area_weighted_mean(values: Sequence[float], areas_m2: Sequence[float]) -> float:
    """Area-weighted average used by Eq. (1), Eq. (2) and 6.3.3.1.2."""
    if len(values) != len(areas_m2) or len(values) == 0:
        raise ISO13790ZoningValueError("values and areas_m2 must have the same non-zero length")
    numerator = 0.0
    denominator = 0.0
    for i, (value, area) in enumerate(zip(values, areas_m2)):
        v = _finite(f"values[{i}]", value)
        a = _non_negative(f"areas_m2[{i}]", area)
        numerator += v * a
        denominator += a
    if denominator <= 0.0:
        raise ISO13790ZoningValueError("sum of areas_m2 must be > 0")
    return numerator / denominator


def eq_1_heating_setpoint_deg_c(theta_int_s_h_set_deg_c: Sequence[float], area_f_s_m2: Sequence[float]) -> float:
    """ISO 13790:2008 Eq. (1): area-weighted heating set-point."""
    return area_weighted_mean(theta_int_s_h_set_deg_c, area_f_s_m2)


def eq_2_cooling_setpoint_deg_c(theta_int_s_c_set_deg_c: Sequence[float], area_f_s_m2: Sequence[float]) -> float:
    """ISO 13790:2008 Eq. (2): area-weighted cooling set-point."""
    return area_weighted_mean(theta_int_s_c_set_deg_c, area_f_s_m2)


def conditioned_floor_area(spaces: Sequence[Space]) -> float:
    """Clause 6.4: sum the floor areas inside the conditioned calculation boundary."""
    return sum(space.area() for space in spaces if space.effective_conditioned())


def validate_conditioned_floor_area_partition(
    building_area_f_m2: float,
    zone_areas_m2: Mapping[str, float],
    *,
    dimension_system: DimensionSystem,
    tolerance_m2: float = 1e-6,
) -> ConditionedFloorAreaReport:
    """Check that the sum of zone floor areas equals the building conditioned area.

    Clause 6.4 states that the sum of conditioned floor areas of all zones shall
    be equal to the conditioned floor area of the building. The chosen dimension
    system is a national choice and is therefore explicit in the report.
    """
    total = _non_negative("building_area_f_m2", building_area_f_m2)
    areas = {name: _non_negative(f"zone_areas_m2[{name}]", value) for name, value in zone_areas_m2.items()}
    diff = sum(areas.values()) - total
    return ConditionedFloorAreaReport(
        total_area_f_m2=total,
        zone_areas_m2=areas,
        dimension_system=dimension_system,
        consistent=abs(diff) <= _non_negative("tolerance_m2", tolerance_m2),
        difference_m2=diff,
    )


def _conditioned_spaces(spaces: Sequence[Space]) -> list[Space]:
    effective = [s for s in spaces if s.effective_conditioned()]
    if not effective:
        raise ISO13790ZoningValueError("at least one conditioned/effective-conditioned space is required")
    for s in effective:
        s.area()
    return effective


def _max_min_difference(values: Sequence[float]) -> float:
    checked = [_finite("setpoint", v) for v in values]
    return max(checked) - min(checked)


def _same_service_ids(spaces: Sequence[Space], attr: str) -> bool:
    ids = {getattr(s, attr) for s in spaces}
    return len(ids) <= 1


def _majority_area_same_ventilation_system(spaces: Sequence[Space], threshold_fraction: float = 0.8) -> bool:
    total = sum(s.area() for s in spaces)
    if total <= 0.0:
        return False
    systems: dict[str | None, float] = {}
    for s in spaces:
        systems[getattr(s, "ventilation_system_id")] = systems.get(getattr(s, "ventilation_system_id"), 0.0) + s.area()
    # If all have no ventilation system, the criterion is non-restrictive.
    if set(systems) == {None}:
        return True
    return max(systems.values()) / total >= threshold_fraction


def _ventilation_rate_factor_four_area_check(spaces: Sequence[Space], threshold_fraction: float = 0.8) -> bool:
    if any(s.doors_frequently_open for s in spaces):
        return True
    total_area = sum(s.area() for s in spaces)
    if total_area <= 0.0:
        return False
    rates: list[tuple[float, float]] = []
    for s in spaces:
        q = 0.0 if s.ventilation_flow_m3_s is None else _non_negative(f"ventilation_flow_m3_s[{s.name}]", s.ventilation_flow_m3_s)
        area = s.area()
        rate = q / area if area > 0.0 else 0.0
        rates.append((rate, area))
    rates.sort(key=lambda x: x[0])
    best_area = 0.0
    for i, (r_min, _) in enumerate(rates):
        covered = 0.0
        for r, area in rates[i:]:
            if r_min == 0.0:
                # Zero and positive rates cannot satisfy a finite factor-of-four test.
                ok = (r == 0.0)
            else:
                ok = (r / r_min <= 4.0)
            if ok:
                covered += area
            else:
                break
        best_area = max(best_area, covered)
    return best_area / total_area >= threshold_fraction


def evaluate_single_zone_criteria(spaces: Sequence[Space]) -> SingleZoneCriteria:
    """Evaluate the five single-zone criteria in ISO 13790 Clause 6.3.2.1."""
    effective = _conditioned_spaces(spaces)
    heating_ok = _max_min_difference([s.theta_h_set_deg_c for s in effective]) <= 4.0
    cooled_flags = {s.mechanically_cooled for s in effective}
    if len(cooled_flags) == 1 and (False in cooled_flags):
        cooling_ok = True
    elif len(cooled_flags) == 1:
        cooling_values = [s.theta_c_set_deg_c for s in effective]
        cooling_ok = all(v is not None for v in cooling_values) and _max_min_difference([float(v) for v in cooling_values if v is not None]) <= 4.0
    else:
        cooling_ok = False
    systems_ok = (
        _same_service_ids(effective, "heating_system_id")
        and _same_service_ids(effective, "cooling_system_id")
    )
    ventilation_system_ok = _majority_area_same_ventilation_system(effective, threshold_fraction=0.8)
    ventilation_rate_ok = _ventilation_rate_factor_four_area_check(effective, threshold_fraction=0.8)
    return SingleZoneCriteria(
        heating_setpoint_difference_le_4k=heating_ok,
        cooling_status_and_setpoint_difference_le_4k=cooling_ok,
        same_heating_and_cooling_systems=systems_ok,
        ventilation_same_system_80_percent_area=ventilation_system_ok,
        ventilation_rate_factor_4_within_80_percent_area_or_doors_open=ventilation_rate_ok,
    )


def decide_zone_calculation(
    spaces: Sequence[Space],
    *,
    allow_uncoupled_multizone: bool,
) -> ZoningDecision:
    """Route the calculation according to Clause 6.3.2 and 6.3.3.

    If all single-zone criteria are satisfied, the building may be modelled as a
    single zone. If not, and national rules allow uncoupled zones, route to
    independent single-zone calculations. Otherwise route to Annex B.
    """
    criteria = evaluate_single_zone_criteria(spaces)
    if criteria.all_pass:
        return ZoningDecision("single_zone", criteria, "all Clause 6.3.2.1 criteria pass", "6.3.3.1")
    if allow_uncoupled_multizone:
        return ZoningDecision("multi_zone_uncoupled", criteria, "one or more single-zone criteria fail; uncoupled multi-zone allowed", "6.3.3.2")
    return ZoningDecision("multi_zone_coupled", criteria, "one or more single-zone criteria fail; coupled calculation required", "6.3.3.3 / Annex B")


def aggregate_single_zone_setpoints(spaces: Sequence[Space]) -> dict[str, float]:
    """Return Eq. (1)/(2) set-points for a single-zone aggregation."""
    effective = _conditioned_spaces(spaces)
    areas = [s.area() for s in effective]
    heating = eq_1_heating_setpoint_deg_c([s.theta_h_set_deg_c for s in effective], areas)
    cooled = [s for s in effective if s.theta_c_set_deg_c is not None]
    cooling = eq_2_cooling_setpoint_deg_c([float(s.theta_c_set_deg_c) for s in cooled], [s.area() for s in cooled]) if cooled else float("nan")
    return {"theta_h_set_deg_c": heating, "theta_c_set_deg_c": cooling, "area_f_m2": sum(areas)}


def aggregate_area_weighted_parameter(parameter_values: Sequence[float], spaces: Sequence[Space]) -> float:
    """Clause 6.3.3.1.2 helper for other use-related inputs."""
    effective = _conditioned_spaces(spaces)
    if len(parameter_values) != len(effective):
        raise ISO13790ZoningValueError("parameter_values must match the number of effective conditioned spaces")
    return area_weighted_mean(parameter_values, [s.area() for s in effective])


def sum_uncoupled_zone_needs(zone_needs: Mapping[str, float]) -> float:
    """Clause 6.3.3.2 helper: uncoupled zones are summed after independent calculations."""
    return sum(_non_negative(f"zone_needs[{name}]", value) for name, value in zone_needs.items())


IMPLEMENTED_CLAUSE_6_EQUATION_IDS = {"EQ_1", "EQ_2"}
IMPLEMENTED_CLAUSE_6_TABLE_IDS: set[str] = set()


def run_clause_6_self_checks() -> dict:
    spaces = (
        Space("office", 80.0, 20.0, 26.0, True, "H1", "C1", "V1", 0.08),
        Space("meeting", 20.0, 21.0, 25.0, True, "H1", "C1", "V1", 0.03),
    )
    setpoints = aggregate_single_zone_setpoints(spaces)
    criteria = evaluate_single_zone_criteria(spaces)
    decision = decide_zone_calculation(spaces, allow_uncoupled_multizone=True)
    area_report = validate_conditioned_floor_area_partition(100.0, {"Z1": 80.0, "Z2": 20.0}, dimension_system="internal")
    failing_spaces = (
        Space("office", 80.0, 20.0, 26.0, True, "H1", "C1", "V1", 0.08),
        Space("server", 20.0, 28.0, 22.0, True, "H2", "C2", "V2", 0.20),
    )
    coupled_decision = decide_zone_calculation(failing_spaces, allow_uncoupled_multizone=False)
    checks = [
        {"check": "eq_1_area_weighted_heating_setpoint", "pass": abs(setpoints["theta_h_set_deg_c"] - 20.2) < 1e-12},
        {"check": "eq_2_area_weighted_cooling_setpoint", "pass": abs(setpoints["theta_c_set_deg_c"] - 25.8) < 1e-12},
        {"check": "single_zone_criteria_pass", "pass": criteria.all_pass},
        {"check": "decision_single_zone", "pass": decision.calculation_type == "single_zone"},
        {"check": "area_partition_consistent", "pass": area_report.consistent},
        {"check": "decision_coupled_route_to_annex_b", "pass": coupled_decision.calculation_type == "multi_zone_coupled"},
        {"check": "uncoupled_zone_sum", "pass": sum_uncoupled_zone_needs({"Z1": 10.0, "Z2": 5.0}) == 15.0},
    ]
    return {
        "implemented_clause_6_equation_ids": sorted(IMPLEMENTED_CLAUSE_6_EQUATION_IDS),
        "implemented_clause_6_equation_count": len(IMPLEMENTED_CLAUSE_6_EQUATION_IDS),
        "implemented_clause_6_table_ids": sorted(IMPLEMENTED_CLAUSE_6_TABLE_IDS),
        "implemented_clause_6_table_count": len(IMPLEMENTED_CLAUSE_6_TABLE_IDS),
        "checks": checks,
        "all_checks_pass": all(c["pass"] for c in checks),
        "sample_values": {
            "single_zone_setpoints": setpoints,
            "criteria": criteria.__dict__,
            "decision": {**decision.__dict__, "criteria": decision.criteria.__dict__ if decision.criteria else None},
            "area_report": area_report.__dict__,
            "coupled_decision": {**coupled_decision.__dict__, "criteria": coupled_decision.criteria.__dict__ if coupled_decision.criteria else None},
        },
    }
