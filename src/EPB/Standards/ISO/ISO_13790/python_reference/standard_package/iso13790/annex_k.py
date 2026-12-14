"""ISO 13790:2008 Annex K flow charts of calculation procedures.

Implemented source references
-----------------------------
- Annex K.1--K.4 and Figures K.1--K.6: informative flow-chart logic for
  heating/cooling energy-balance interpretation.

Audit notes
-----------
Annex K is informative and contains no numbered equations or tables. The code
represents the flow charts as structured metadata and lightweight balance
interpretation helpers. The actual numerical equations are implemented in the
main clauses and Annexes C/D/I.
"""
from __future__ import annotations

from dataclasses import dataclass
from typing import Literal


class AnnexKValueError(ValueError):
    """Raised when Annex K helper input is invalid."""


IMPLEMENTED_ANNEX_K_EQUATION_IDS: set[str] = set()
IMPLEMENTED_ANNEX_K_TABLE_IDS: set[str] = set()

Mode = Literal["heating", "cooling"]
Part = Literal["building", "system"]
Complexity = Literal["simple", "detailed", "medium"]


@dataclass(frozen=True)
class FlowChart:
    """One Annex K flow-chart figure as auditable metadata."""

    figure: str
    mode: Mode
    part: Part
    complexity: Complexity
    title: str
    key_points: tuple[str, ...]


ANNEX_K_FLOWCHARTS: tuple[FlowChart, ...] = (
    FlowChart(
        figure="K.1",
        mode="heating",
        part="building",
        complexity="simple",
        title="Energy balance, building part — heating mode; simple situation",
        key_points=(
            "Heating need is the difference between transmission/ventilation heat transfer and utilized solar/internal gains.",
            "The time-averaged balance is for a sufficiently long period, typically month or season.",
            "Non-utilized gains correspond to extra heat transfer caused by overheating above set-point.",
            "Recovered heating-system losses can enter the building balance as internal gains.",
        ),
    ),
    FlowChart(
        figure="K.2",
        mode="heating",
        part="system",
        complexity="simple",
        title="Energy balance, system part — heating mode; simple situation",
        key_points=(
            "Heating system output covers the building heating need, with possible renewable contribution.",
            "System losses are split into recovered and non-recovered parts.",
            "Delivered energy is counted per energy carrier.",
        ),
    ),
    FlowChart(
        figure="K.3",
        mode="heating",
        part="building",
        complexity="detailed",
        title="Energy balance, building part — heating mode; all possible flows",
        key_points=(
            "Adds ventilation heat-recovery interaction compared with the simple case.",
            "Can include heat recovered in the system from building losses.",
            "Illustrates building/system interaction terms that must not be double counted.",
        ),
    ),
    FlowChart(
        figure="K.4",
        mode="heating",
        part="system",
        complexity="detailed",
        title="Energy balance, system part — heating mode; all possible flows",
        key_points=(
            "Includes system/building interaction terms, renewable electricity and export of heat/electricity.",
            "Recovered losses inside the system are conceptual loops and are not shown as external losses.",
            "Heat from other systems may be used by the heating system.",
        ),
    ),
    FlowChart(
        figure="K.5",
        mode="cooling",
        part="building",
        complexity="medium",
        title="Energy balance, building part — cooling mode, medium complexity",
        key_points=(
            "Cooling need is heat extracted from the building.",
            "Heat transfer is calculated using the intended maximum internal temperature.",
            "Non-utilized heat transfer is represented by the cooling loss-utilization factor.",
            "Cold distribution losses can act as negative internal gains.",
        ),
    ),
    FlowChart(
        figure="K.6",
        mode="cooling",
        part="system",
        complexity="medium",
        title="Energy balance, system part — cooling mode, medium complexity",
        key_points=(
            "Cooling system has energy-supply and cold-side parts.",
            "Warm-side and cold-side system losses should be distinguished.",
            "Delivered energy is counted per energy carrier and auxiliary electricity can be separate.",
        ),
    ),
)


def flowcharts_by_mode(mode: Mode) -> tuple[FlowChart, ...]:
    """Return all Annex K flow-chart records for a heating or cooling mode."""
    if mode not in {"heating", "cooling"}:
        raise AnnexKValueError(f"Unsupported mode: {mode!r}")
    return tuple(chart for chart in ANNEX_K_FLOWCHARTS if chart.mode == mode)


def find_flowchart(figure: str) -> FlowChart:
    """Return one Figure K.x metadata record."""
    for chart in ANNEX_K_FLOWCHARTS:
        if chart.figure == figure:
            return chart
    raise AnnexKValueError(f"Unknown Annex K figure: {figure!r}")


def heating_flowchart_balance_terms(q_ht: float, q_gn: float, eta_h_gn: float) -> dict[str, float]:
    """Interpret the Figure K.1 heating balance using already implemented Clause 7 logic.

    This is not a new ISO equation; it exposes the same balance decomposition for
    reporting and flow-chart validation.
    """
    if q_ht < 0 or q_gn < 0:
        raise AnnexKValueError("q_ht and q_gn must be non-negative")
    if not 0 <= eta_h_gn <= 1:
        raise AnnexKValueError("eta_h_gn must be between 0 and 1")
    utilized_gains = eta_h_gn * q_gn
    non_utilized_gains = (1.0 - eta_h_gn) * q_gn
    return {
        "q_ht": q_ht,
        "q_gn": q_gn,
        "utilized_gains": utilized_gains,
        "non_utilized_gains_equal_extra_heat_transfer": non_utilized_gains,
        "q_h_nd_continuous": max(0.0, q_ht - utilized_gains),
    }


def cooling_flowchart_balance_terms(q_ht: float, q_gn: float, eta_c_ls: float) -> dict[str, float]:
    """Interpret the Figure K.5 cooling balance using already implemented Clause 7 logic.

    This is not a new ISO equation; it exposes the cooling loss-utilization
    decomposition for reporting.
    """
    if q_gn < 0:
        raise AnnexKValueError("q_gn must be non-negative")
    if not 0 <= eta_c_ls <= 1:
        raise AnnexKValueError("eta_c_ls must be between 0 and 1")
    utilized_heat_transfer = eta_c_ls * q_ht
    non_utilized_heat_transfer = q_ht - utilized_heat_transfer
    return {
        "q_ht": q_ht,
        "q_gn": q_gn,
        "utilized_heat_transfer": utilized_heat_transfer,
        "non_utilized_heat_transfer": non_utilized_heat_transfer,
        "q_c_nd_continuous": max(0.0, q_gn - utilized_heat_transfer),
    }


def system_flow_accounting_requirements(mode: Mode) -> tuple[str, ...]:
    """Return Annex K system-side accounting requirements by mode."""
    if mode == "heating":
        return (
            "count delivered energy separately per carrier",
            "distinguish recovered and non-recovered system losses",
            "avoid double counting system losses recovered within the system",
            "represent renewable and exported heat/electricity where present",
        )
    if mode == "cooling":
        return (
            "count delivered energy separately per carrier",
            "distinguish warm-side and cold-side cooling-system losses",
            "avoid double counting losses recovered within the system",
            "represent exported cold/heat/electricity where present",
        )
    raise AnnexKValueError(f"Unsupported mode: {mode!r}")


def run_annex_k_self_checks() -> dict[str, object]:
    """Run deterministic checks for Annex K metadata and helper logic."""
    heating_terms = heating_flowchart_balance_terms(100.0, 40.0, 0.75)
    cooling_terms = cooling_flowchart_balance_terms(70.0, 100.0, 0.6)
    checks = [
        {"check": "six_flowcharts_present", "pass": len(ANNEX_K_FLOWCHARTS) == 6},
        {"check": "four_heating_flowcharts", "pass": len(flowcharts_by_mode("heating")) == 4},
        {"check": "two_cooling_flowcharts", "pass": len(flowcharts_by_mode("cooling")) == 2},
        {"check": "figure_k1_building_heating", "pass": find_flowchart("K.1").mode == "heating" and find_flowchart("K.1").part == "building"},
        {"check": "figure_k6_system_cooling", "pass": find_flowchart("K.6").mode == "cooling" and find_flowchart("K.6").part == "system"},
        {"check": "heating_balance_decomposition", "pass": heating_terms["utilized_gains"] == 30.0 and heating_terms["q_h_nd_continuous"] == 70.0},
        {"check": "heating_non_utilized_gains", "pass": heating_terms["non_utilized_gains_equal_extra_heat_transfer"] == 10.0},
        {"check": "cooling_balance_decomposition", "pass": cooling_terms["utilized_heat_transfer"] == 42.0 and cooling_terms["q_c_nd_continuous"] == 58.0},
        {"check": "heating_system_requirements", "pass": "count delivered energy separately per carrier" in system_flow_accounting_requirements("heating")},
        {"check": "cooling_system_distinguishes_warm_cold", "pass": any("warm-side" in item for item in system_flow_accounting_requirements("cooling"))},
    ]
    return {
        "implemented_annex_k_equation_ids": sorted(IMPLEMENTED_ANNEX_K_EQUATION_IDS),
        "implemented_annex_k_equation_count": len(IMPLEMENTED_ANNEX_K_EQUATION_IDS),
        "implemented_annex_k_table_ids": sorted(IMPLEMENTED_ANNEX_K_TABLE_IDS),
        "implemented_annex_k_table_count": len(IMPLEMENTED_ANNEX_K_TABLE_IDS),
        "flowcharts": [chart.__dict__ for chart in ANNEX_K_FLOWCHARTS],
        "checks": checks,
        "all_checks_pass": all(c["pass"] for c in checks),
    }
