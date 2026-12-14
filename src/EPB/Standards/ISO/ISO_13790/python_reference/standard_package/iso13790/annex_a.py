"""ISO 13790:2008 Annex A parallel routes in normative references.

Implemented source references
-----------------------------
- Annex A, Table A.1: normative reference routes for the CEN area and
  elsewhere.
- Annex A text after Table A.1: CEN-area rule for EN ISO vs ISO variants and
  the list of indispensable CEN referenced documents.

Audit notes
-----------
Annex A contains no numbered equations. It is nevertheless normative: it
selects the external standards or national documents that shall be used when
ISO 13790 delegates detailed procedures. The code therefore represents Annex A
as strict data and selection/validation helpers, not as numerical equations.
"""
from __future__ import annotations

from dataclasses import dataclass
from typing import Literal, Sequence


class AnnexAValueError(ValueError):
    """Raised when Annex A reference-route input data are invalid."""


Region = Literal["CEN", "elsewhere"]


@dataclass(frozen=True)
class NormativeReferenceRoute:
    """One row from Annex A Table A.1.

    Attributes
    ----------
    clause:
        Clause or annex location in ISO 13790 where the external route is used.
    subject:
        Delegated subject.
    cen_area:
        Reference route for countries whose national standards body is a CEN
        member, subject to legal/national requirements.
    elsewhere:
        Reference route outside the CEN area.
    notes:
        Short audit note where the row contains extra restrictions or caveats.
    """

    clause: str
    subject: str
    cen_area: tuple[str, ...]
    elsewhere: tuple[str, ...]
    notes: str = ""


IMPLEMENTED_ANNEX_A_EQUATION_IDS: set[str] = set()
IMPLEMENTED_ANNEX_A_TABLE_IDS: set[str] = {"TABLE_A_1"}


TABLE_A_1_NORMATIVE_REFERENCE_ROUTES: tuple[NormativeReferenceRoute, ...] = (
    NormativeReferenceRoute(
        clause="3",
        subject="Overall energy use, definitions",
        cen_area=("EN 15315",),
        elsewhere=("National standards or other appropriate documents",),
    ),
    NormativeReferenceRoute(
        clause="5.1",
        subject="Energy balance of technical building systems",
        cen_area=("Heating: EN 15316-2.1, EN 15316-2.3", "Ventilation: EN 15241", "Cooling: EN 15243"),
        elsewhere=("National standards or other appropriate documents",),
    ),
    NormativeReferenceRoute(
        clause="6.1",
        subject="Energy performance rating",
        cen_area=("EN 15217",),
        elsewhere=("National standards or other appropriate documents",),
    ),
    NormativeReferenceRoute(
        clause="6.3",
        subject="Influence of system boundaries on zoning rules",
        cen_area=("Heating: EN 15316-2.1, EN 15316-2.3", "Ventilation: EN 15241", "Cooling: EN 15243"),
        elsewhere=("National standards or other appropriate documents",),
    ),
    NormativeReferenceRoute(
        clause="7.2.3",
        subject="Validation of detailed simulation methods",
        cen_area=("EN 15265",),
        elsewhere=("National standards or other appropriate documents",),
    ),
    NormativeReferenceRoute(
        clause="8.3.2",
        subject="Thermal transmission: curtain walls",
        cen_area=("EN 13947",),
        elsewhere=("National standards or other appropriate documents",),
    ),
    NormativeReferenceRoute(
        clause="8.3.2",
        subject="Thermal transmission: glazing",
        cen_area=("EN 673",),
        elsewhere=("ISO 10292",),
    ),
    NormativeReferenceRoute(
        clause="8.3.2",
        subject="Thermal transmission: window frames",
        cen_area=("ISO 10077-2",),
        elsewhere=("ISO 10077-2",),
    ),
    NormativeReferenceRoute(
        clause="8.3.2",
        subject="Thermal transmission: whole window or door",
        cen_area=("ISO 10077-1",),
        elsewhere=("ISO 10077-1", "ISO 15099"),
    ),
    NormativeReferenceRoute(
        clause="8.3.2",
        subject="Overall heat transfer by thermal transmission",
        cen_area=("ISO 13789",),
        elsewhere=("ISO 13789",),
        notes="The CE-marked product U-value based on EN 14351-1 shall not be used for detailed building heat-loss calculation; design values for the relevant size are required.",
    ),
    NormativeReferenceRoute(
        clause="9.3.1, 9.3.3",
        subject="Ventilation air flows, time fractions and supply temperatures of infiltration, natural ventilation and/or mechanical ventilation",
        cen_area=("EN 15242 and/or EN 15241",),
        elsewhere=("Overall heat transfer by ventilation: ISO 13789", "National standards or other appropriate documents"),
    ),
    NormativeReferenceRoute(
        clause="9.3.1, 9.3.3",
        subject="Energy performance or supply temperature of heat recovery unit; supply temperature of central pre-heating and pre-cooling",
        cen_area=("If applicable: EN 15241 and subsequent EN standards", "Otherwise: national standards"),
        elsewhere=("National standards or other appropriate documents",),
    ),
    NormativeReferenceRoute(
        clause="10.4.3",
        subject="Internal heat sources, contribution from lighting systems",
        cen_area=("EN 15193-1",),
        elsewhere=("National standards or other appropriate documents",),
    ),
    NormativeReferenceRoute(
        clause="10.4.4",
        subject="Internal heat sources, contribution from hot water systems",
        cen_area=("EN 15316-3.1",),
        elsewhere=("National standards or other appropriate documents",),
    ),
    NormativeReferenceRoute(
        clause="10.4.5",
        subject="Internal heat sources, contribution from heating, ventilation and cooling systems",
        cen_area=("If applicable: Heating: EN 15316-2.1, EN 15316-2.3", "Ventilation: EN 15241", "Cooling: EN 15243", "Otherwise: national standards"),
        elsewhere=("National standards or other appropriate documents (e.g. from ISO/TC 205)",),
    ),
    NormativeReferenceRoute(
        clause="11.4.2",
        subject="Solar transmittance: non-scattering glazings",
        cen_area=("EN 410",),
        elsewhere=("ISO 9050",),
    ),
    NormativeReferenceRoute(
        clause="11.4.2",
        subject="Solar transmittance: windows with scattering glazing and/or solar shading devices",
        cen_area=("For normal incidence angle: EN 13363-2", "Otherwise: ISO 15099"),
        elsewhere=("ISO 15099",),
    ),
    NormativeReferenceRoute(
        clause="13.1",
        subject="Set-point temperature due to control systems: heating",
        cen_area=("EN 15316-2.1:2007, Clause 6.5.2",),
        elsewhere=("National standards or other appropriate documents",),
    ),
    NormativeReferenceRoute(
        clause="13.1",
        subject="Set-point temperature due to control systems: heating and/or cooling",
        cen_area=("EN 15243:2007, Clause 14.3.2",),
        elsewhere=("National standards or other appropriate documents",),
    ),
    NormativeReferenceRoute(
        clause="14.3",
        subject="Overall energy use, definitions",
        cen_area=("EN 15315",),
        elsewhere=("National standards or other appropriate documents",),
    ),
    NormativeReferenceRoute(
        clause="14.3",
        subject="System losses and auxiliary energy use: heating system",
        cen_area=("If applicable: EN 15316-2.1, EN 15316-2.3", "Otherwise: national standards"),
        elsewhere=("National standards or other appropriate documents",),
    ),
    NormativeReferenceRoute(
        clause="14.3",
        subject="System losses and auxiliary energy use: cooling system or combined heating and cooling system, including dehumidification",
        cen_area=("If applicable: EN 15243", "Otherwise: national standards"),
        elsewhere=("National standards or other appropriate documents",),
    ),
    NormativeReferenceRoute(
        clause="14.3",
        subject="System losses and auxiliary energy use: ventilation system, including humidification",
        cen_area=("If applicable: EN 15241", "Otherwise: national standards"),
        elsewhere=("National standards or other appropriate documents",),
    ),
    NormativeReferenceRoute(
        clause="14.3",
        subject="Energy use for ventilation air transport",
        cen_area=("If applicable: EN 15241", "Otherwise: national standards"),
        elsewhere=("National standards or other appropriate documents",),
    ),
    NormativeReferenceRoute(
        clause="14.3",
        subject="Energy use for central pre-heating and/or pre-cooling",
        cen_area=("EN 15316-2.1, EN 15316-2.3", "EN 15243"),
        elsewhere=("National standards or other appropriate documents",),
    ),
    NormativeReferenceRoute(
        clause="Annex E",
        subject="Solar transmittance",
        cen_area=("See route under Clause 11.4.2",),
        elsewhere=("See route under Clause 11.4.2",),
    ),
)

CEN_INDISPENSABLE_REFERENCED_DOCUMENTS: tuple[str, ...] = (
    "EN 410",
    "EN 673",
    "EN 13363-2",
    "EN 13947",
    "EN 15193-1",
    "EN 15217",
    "EN 15241",
    "EN 15242",
    "EN 15243",
    "EN 15265",
    "EN 15316-2-1",
    "EN 15316-2-3",
    "EN 15316-3-1:2007",
)


def all_reference_routes() -> tuple[NormativeReferenceRoute, ...]:
    """Return Annex A Table A.1 as immutable Python data."""

    return TABLE_A_1_NORMATIVE_REFERENCE_ROUTES


def find_reference_routes(*, clause: str | None = None, subject_contains: str | None = None) -> tuple[NormativeReferenceRoute, ...]:
    """Find Annex A routes by clause and/or subject substring."""

    rows = TABLE_A_1_NORMATIVE_REFERENCE_ROUTES
    if clause is not None:
        c = clause.strip().lower()
        rows = tuple(row for row in rows if row.clause.lower() == c or c in row.clause.lower())
    if subject_contains is not None:
        s = subject_contains.strip().lower()
        rows = tuple(row for row in rows if s in row.subject.lower())
    return rows


def select_reference_route(row: NormativeReferenceRoute, region: Region) -> tuple[str, ...]:
    """Select the required reference route for a CEN or non-CEN context."""

    if region == "CEN":
        return row.cen_area
    if region == "elsewhere":
        return row.elsewhere
    raise AnnexAValueError("region must be 'CEN' or 'elsewhere'")


def select_routes_for_region(region: Region) -> dict[str, tuple[str, ...]]:
    """Return a clause/subject keyed map of reference routes for one region."""

    if region not in {"CEN", "elsewhere"}:
        raise AnnexAValueError("region must be 'CEN' or 'elsewhere'")
    return {f"{row.clause} | {row.subject}": select_reference_route(row, region) for row in TABLE_A_1_NORMATIVE_REFERENCE_ROUTES}


def validate_cen_document_list(documents: Sequence[str]) -> dict[str, object]:
    """Check whether a supplied CEN reference list covers Annex A's CEN documents.

    This is a practical project-audit helper. It does not check document editions
    except where the Annex A text explicitly includes an edition in the name.
    """

    provided = {d.strip() for d in documents}
    required = set(CEN_INDISPENSABLE_REFERENCED_DOCUMENTS)
    missing = sorted(required - provided)
    extra = sorted(provided - required)
    return {
        "required_count": len(required),
        "provided_count": len(provided),
        "missing": missing,
        "extra": extra,
        "complete": not missing,
    }


def en_iso_variant_rule(region: Region, iso_reference: str, en_iso_reference: str | None = None) -> str:
    """Apply Annex A's CEN-area EN ISO priority rule.

    Where an EN ISO and ISO version differ, Annex A requires use of the EN ISO
    version within the CEN area. Outside the CEN area this helper returns the
    ISO reference unless a national route is selected separately.
    """

    if region == "CEN" and en_iso_reference:
        return en_iso_reference
    if region in {"CEN", "elsewhere"}:
        return iso_reference
    raise AnnexAValueError("region must be 'CEN' or 'elsewhere'")


def run_annex_a_self_checks() -> dict[str, object]:
    """Run deterministic checks for Annex A implementation."""

    glazing = find_reference_routes(clause="8.3.2", subject_contains="glazing")[0]
    solar = find_reference_routes(clause="11.4.2", subject_contains="non-scattering")[0]
    cen_routes = select_routes_for_region("CEN")
    doc_check = validate_cen_document_list(CEN_INDISPENSABLE_REFERENCED_DOCUMENTS)
    checks = [
        {"check": "table_a1_has_expected_route_count", "pass": len(TABLE_A_1_NORMATIVE_REFERENCE_ROUTES) == 26},
        {"check": "glazing_cen_route_en_673", "pass": select_reference_route(glazing, "CEN") == ("EN 673",)},
        {"check": "glazing_elsewhere_route_iso_10292", "pass": select_reference_route(glazing, "elsewhere") == ("ISO 10292",)},
        {"check": "solar_non_scattering_cen_route_en_410", "pass": select_reference_route(solar, "CEN") == ("EN 410",)},
        {"check": "cen_route_map_contains_14_3_system_loss_rows", "pass": sum(1 for key in cen_routes if key.startswith("14.3 | System losses")) == 3},
        {"check": "cen_indispensable_document_list_complete", "pass": doc_check["complete"] is True},
        {"check": "en_iso_variant_rule_prefers_en_iso_in_cen", "pass": en_iso_variant_rule("CEN", "ISO X", "EN ISO X") == "EN ISO X"},
        {"check": "en_iso_variant_rule_returns_iso_elsewhere", "pass": en_iso_variant_rule("elsewhere", "ISO X", "EN ISO X") == "ISO X"},
    ]
    return {
        "implemented_annex_a_equation_ids": sorted(IMPLEMENTED_ANNEX_A_EQUATION_IDS),
        "implemented_annex_a_equation_count": len(IMPLEMENTED_ANNEX_A_EQUATION_IDS),
        "implemented_annex_a_table_ids": sorted(IMPLEMENTED_ANNEX_A_TABLE_IDS),
        "implemented_annex_a_table_count": len(IMPLEMENTED_ANNEX_A_TABLE_IDS),
        "reference_route_count": len(TABLE_A_1_NORMATIVE_REFERENCE_ROUTES),
        "cen_indispensable_document_count": len(CEN_INDISPENSABLE_REFERENCED_DOCUMENTS),
        "checks": checks,
        "all_checks_pass": all(c["pass"] for c in checks),
        "sample_values": {
            "glazing_cen": select_reference_route(glazing, "CEN"),
            "glazing_elsewhere": select_reference_route(glazing, "elsewhere"),
            "cen_document_check": doc_check,
        },
    }
