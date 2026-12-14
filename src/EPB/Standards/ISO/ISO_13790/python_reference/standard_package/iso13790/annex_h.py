"""ISO 13790:2008 Annex H accuracy of the method.

Implemented source references
-----------------------------
- Annex H.1--H.4: qualitative accuracy, reproducibility and validation guidance.
- Annex H.5, Table H.1: annual RMS deviations for monthly-method validation cases.

Audit notes
-----------
Annex H is informative. It contains no numbered equations. The implementation
therefore represents Annex H as auditable data structures and diagnostic helpers
rather than normative calculation functions. These helpers do not change the
ISO 13790 heat-balance results; they classify calculation risk, validation scope
and reporting warnings.
"""
from __future__ import annotations

from dataclasses import dataclass
from typing import Literal, Sequence


class AnnexHValueError(ValueError):
    """Raised when Annex H diagnostic input is invalid."""


IMPLEMENTED_ANNEX_H_EQUATION_IDS: set[str] = set()
IMPLEMENTED_ANNEX_H_TABLE_IDS: set[str] = {"TABLE_H_1"}

ApplicationType = Literal[
    "regulatory_compliance",
    "energy_certificate",
    "design_comparison",
    "tailored_advice",
    "building_stock_prediction",
]

MethodType = Literal["monthly", "seasonal", "simple_hourly", "detailed_simulation"]


@dataclass(frozen=True)
class QualityAspect:
    """Quality aspect discussed in Annex H.2.4."""

    key: str
    short_label: str
    implementation_consequence: str


QUALITY_ASPECTS: tuple[QualityAspect, ...] = (
    QualityAspect("legal_security", "Legally secure", "Document national/regional choices and avoid hidden options."),
    QualityAspect("unambiguous_reproducible", "Unambiguous and reproducible", "Use deterministic algorithms, explicit defaults and source-linked inputs."),
    QualityAspect("enforceable", "Enforceable", "Flag inputs that may deteriorate through maintenance or user intervention."),
    QualityAspect("verifiable", "Verifiable", "Keep input sources, calculation route and intermediate values reportable."),
    QualityAspect("consensus", "National/regional consensus", "Separate national defaults from the ISO core implementation."),
    QualityAspect("credible_accurate", "Credible and accurate", "Use validation cases and warn when input uncertainty dominates."),
    QualityAspect("distinctive", "Distinctive", "Check that relevant design changes have visible result changes."),
    QualityAspect("transparent_internal", "Transparent, internal", "Keep equation-level functions and traceability matrices."),
    QualityAspect("transparent_external", "Transparent, external", "Expose component-level result breakdowns."),
    QualityAspect("robust", "Robust", "Prefer bounded, physically based parameters and defensive validation."),
    QualityAspect("affordable_efficient", "Affordable and efficient", "Balance input effort against intended application."),
    QualityAspect("innovative", "Open to future developments", "Allow audited extensions without changing the ISO core."),
    QualityAspect("flexible", "Flexible", "Support non-standard inputs only when their source and uncertainty are declared."),
)


@dataclass(frozen=True)
class ValidationResultRMS:
    """One Table H.1 result: RMS deviation on annual basis."""

    service: Literal["heating", "cooling"]
    paris_percent: float
    rome_percent: float
    stockholm_percent: float


TABLE_H_1_ANNUAL_RMS_DEVIATIONS: tuple[ValidationResultRMS, ...] = (
    ValidationResultRMS("heating", paris_percent=10.0, rome_percent=3.0, stockholm_percent=8.0),
    ValidationResultRMS("cooling", paris_percent=6.0, rome_percent=8.0, stockholm_percent=7.0),
)


VALIDATION_LIMITATIONS: tuple[str, ...] = (
    "EN 15265 test cases have limited scope: single room, prescribed glazing/ventilation data and no ground-floor or adjacent-space heat transfer.",
    "Simple-hourly validation criteria cover monthly results; individual hourly results should be treated as illustrative.",
    "Monthly-method deviations tend to occur near heating/cooling season edges.",
    "Differences between actual measured and calculated energy use can be large when occupant behaviour or airflow rates differ from standard values.",
)


def table_h1_as_dict() -> dict[str, dict[str, float]]:
    """Return Table H.1 as a nested dictionary keyed by service and climate."""
    return {
        row.service: {
            "Paris": row.paris_percent,
            "Rome": row.rome_percent,
            "Stockholm": row.stockholm_percent,
        }
        for row in TABLE_H_1_ANNUAL_RMS_DEVIATIONS
    }


def rms_deviation_percent(service: Literal["heating", "cooling"], climate: Literal["Paris", "Rome", "Stockholm"]) -> float:
    """Look up the Table H.1 annual RMS deviation percentage."""
    data = table_h1_as_dict()
    try:
        return data[service][climate]
    except KeyError as exc:
        raise AnnexHValueError(f"Unsupported service/climate combination: {service!r}, {climate!r}") from exc


def annual_need_fraction_of_heat_transfer(annual_need: float, annual_heat_transfer: float) -> float:
    """Return annual need divided by annual heat transfer.

    Annex H.3.1 flags cases where annual heating need is below one third of
    heat transfer as sensitive to input uncertainty. This generic helper is also
    useful for cooling diagnostics, although the Annex H statement is about
    heating.
    """
    if annual_heat_transfer <= 0:
        raise AnnexHValueError("annual_heat_transfer must be > 0")
    if annual_need < 0:
        raise AnnexHValueError("annual_need must be non-negative")
    return annual_need / annual_heat_transfer


def should_perform_error_analysis(
    annual_heating_need: float,
    annual_heat_transfer: float,
    *,
    standardized_regulatory_input: bool = False,
) -> bool:
    """Annex H.3.1 diagnostic for input-uncertainty sensitivity.

    Returns False for standardized regulatory input because Annex H states that
    error analysis is not necessary in that case. Otherwise returns True when
    the heating need is less than one third of heat transfer.
    """
    if standardized_regulatory_input:
        return False
    return annual_need_fraction_of_heat_transfer(annual_heating_need, annual_heat_transfer) < (1.0 / 3.0)


def uncertainty_amplification_range_for_gamma(gamma: float) -> tuple[float, float] | None:
    """Return the Annex H.3.1 qualitative uncertainty multiplier range.

    Annex H states that at heat-balance ratio 0.75 the uncertainty multiplier is
    between 4 and 7 depending on the time constant. The standard does not provide
    a general equation here, so this helper only returns the stated range for
    gamma close to 0.75 and None otherwise.
    """
    if gamma < 0:
        raise AnnexHValueError("gamma must be non-negative")
    if abs(gamma - 0.75) <= 1e-12:
        return (4.0, 7.0)
    return None


def input_uncertainty_to_need_uncertainty_range(input_uncertainty_fraction: float, gamma: float = 0.75) -> tuple[float, float] | None:
    """Apply the Annex H.3.1 stated multiplier range for gamma = 0.75.

    Example: 0.05 input uncertainty at gamma = 0.75 gives 0.20--0.35 output
    uncertainty, matching the Annex H discussion.
    """
    if input_uncertainty_fraction < 0:
        raise AnnexHValueError("input_uncertainty_fraction must be non-negative")
    rng = uncertainty_amplification_range_for_gamma(gamma)
    if rng is None:
        return None
    return (input_uncertainty_fraction * rng[0], input_uncertainty_fraction * rng[1])


def measured_energy_use_ratio_warning(measured_energy_use: float, calculated_average_use: float) -> dict[str, object]:
    """Classify measured-vs-calculated ratio using Annex H.3.2 guidance.

    Annex H notes that behaviour and airflow may change actual energy use from
    50 % to 150 % of calculated average value, and even more in some cases. The
    helper returns a warning if the ratio lies outside this broad range.
    """
    if calculated_average_use <= 0:
        raise AnnexHValueError("calculated_average_use must be > 0")
    if measured_energy_use < 0:
        raise AnnexHValueError("measured_energy_use must be non-negative")
    ratio = measured_energy_use / calculated_average_use
    return {
        "ratio": ratio,
        "within_annex_h_behavior_range": 0.5 <= ratio <= 1.5,
        "warning": None if 0.5 <= ratio <= 1.5 else "Measured/calculated ratio outside the broad Annex H behavioural range.",
    }


def recommended_quality_aspects(application: ApplicationType) -> tuple[str, ...]:
    """Return the quality aspects that should be emphasized for an application."""
    if application in {"regulatory_compliance", "energy_certificate"}:
        return (
            "legal_security",
            "unambiguous_reproducible",
            "verifiable",
            "transparent_internal",
            "transparent_external",
            "robust",
            "consensus",
        )
    if application == "design_comparison":
        return ("credible_accurate", "distinctive", "transparent_external", "flexible")
    if application == "tailored_advice":
        return ("credible_accurate", "flexible", "affordable_efficient", "innovative")
    if application == "building_stock_prediction":
        return ("robust", "affordable_efficient", "credible_accurate", "reproducible")
    raise AnnexHValueError(f"Unsupported application: {application!r}")


def validation_scope_summary(method: MethodType) -> dict[str, object]:
    """Return Annex H validation-context notes for a calculation method."""
    if method == "simple_hourly":
        return {
            "validated_against_en_15265": True,
            "hourly_results_status": "illustrative",
            "primary_validation_granularity": "monthly results",
            "limitations": tuple(x for x in VALIDATION_LIMITATIONS if "Simple-hourly" in x or "EN 15265" in x),
        }
    if method == "monthly":
        return {
            "validated_against_en_15265": True,
            "additional_climates_discussed": ("Rome", "Stockholm"),
            "table_h1_rms_deviations_percent": table_h1_as_dict(),
            "limitations": tuple(x for x in VALIDATION_LIMITATIONS if "Monthly" in x or "EN 15265" in x),
        }
    if method == "seasonal":
        return {
            "validated_against_en_15265": False,
            "note": "Annex H focuses on monthly and simple-hourly validation discussions; seasonal use needs application-specific justification.",
        }
    if method == "detailed_simulation":
        return {
            "validation_reference": "Use relevant detailed-simulation validation procedures and ensure ISO 13790 boundary/input consistency.",
            "uncertainty_note": "Detailed algorithms do not remove input-data uncertainty and can introduce arbitrary modelling choices.",
        }
    raise AnnexHValueError(f"Unsupported method: {method!r}")


def run_annex_h_self_checks() -> dict[str, object]:
    """Run deterministic checks for Annex H data and diagnostic helpers."""
    quality_keys = {q.key for q in QUALITY_ASPECTS}
    checks = [
        {"check": "quality_aspect_count", "pass": len(QUALITY_ASPECTS) == 13},
        {"check": "table_h1_heating_paris", "pass": rms_deviation_percent("heating", "Paris") == 10.0},
        {"check": "table_h1_cooling_rome", "pass": rms_deviation_percent("cooling", "Rome") == 8.0},
        {"check": "one_third_error_analysis_trigger", "pass": should_perform_error_analysis(30.0, 100.0) is True},
        {"check": "regulatory_input_suppresses_error_analysis", "pass": should_perform_error_analysis(30.0, 100.0, standardized_regulatory_input=True) is False},
        {"check": "gamma_075_uncertainty_range", "pass": input_uncertainty_to_need_uncertainty_range(0.05, 0.75) == (0.2, 0.35000000000000003)},
        {"check": "measured_energy_ratio_inside_range", "pass": measured_energy_use_ratio_warning(120.0, 100.0)["within_annex_h_behavior_range"] is True},
        {"check": "measured_energy_ratio_outside_range", "pass": measured_energy_use_ratio_warning(180.0, 100.0)["within_annex_h_behavior_range"] is False},
        {"check": "regulatory_quality_aspects", "pass": {"legal_security", "robust", "verifiable"}.issubset(set(recommended_quality_aspects("regulatory_compliance")))},
        {"check": "monthly_validation_scope_has_table_h1", "pass": "table_h1_rms_deviations_percent" in validation_scope_summary("monthly")},
        {"check": "simple_hourly_results_illustrative", "pass": validation_scope_summary("simple_hourly")["hourly_results_status"] == "illustrative"},
        {"check": "quality_keys_include_transparency", "pass": {"transparent_internal", "transparent_external"}.issubset(quality_keys)},
    ]
    return {
        "implemented_annex_h_equation_ids": sorted(IMPLEMENTED_ANNEX_H_EQUATION_IDS),
        "implemented_annex_h_equation_count": len(IMPLEMENTED_ANNEX_H_EQUATION_IDS),
        "implemented_annex_h_table_ids": sorted(IMPLEMENTED_ANNEX_H_TABLE_IDS),
        "implemented_annex_h_table_count": len(IMPLEMENTED_ANNEX_H_TABLE_IDS),
        "quality_aspects": [q.__dict__ for q in QUALITY_ASPECTS],
        "table_h1": table_h1_as_dict(),
        "validation_limitations": VALIDATION_LIMITATIONS,
        "checks": checks,
        "all_checks_pass": all(c["pass"] for c in checks),
    }
