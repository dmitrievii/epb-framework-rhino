"""Implementation registry for ISO 52017-1 equation kernels."""

IMPLEMENTED_EQUATION_AUDIT_IDS = [
    "EQ-52017-001", "EQ-52017-002", "EQ-52017-003", "EQ-52017-004",
    "EQ-52017-005", "EQ-52017-006", "EQ-52017-007", "EQ-52017-008",
    "EQ-52017-009", "EQ-52017-010", "EQ-52017-011", "EQ-52017-012",
    "EQ-52017-013", "EQ-52017-014", "EQ-52017-015", "EQ-52017-016",
    "EQ-52017-017", "EQ-52017-018", "EQ-52017-019", "EQ-52017-020",
    "EQ-52017-021", "EQ-52017-022", "EQ-52017-023", "EQ-52017-024",
    "EQ-52017-025", "EQ-52017-026", "EQ-52017-027", "EQ-52017-028",
    "EQ-52017-029", "EQ-52017-030", "EQ-52017-031", "EQ-52017-032",
    "EQ-52017-033", "EQ-52017-034",
]


def implemented_equation_ids() -> list[str]:
    """
    Summary:
        Return audit IDs for equations implemented in the current package version.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4
        Annex: None
        Equation/Table: Formulae 1-34 implementation registry
        Audit ID: EQ-52017-001..EQ-52017-034
        Normative status: project audit rule

    Mathematical form:
        static implementation registry -> list of audit IDs

    Parameters:
        None:
            Type: None
            Unit: dimensionless
            Meaning: This function accepts no parameters.
            Valid range: Not applicable.
            Source: package metadata

    Returns:
        Type: list[str]
        Unit: dimensionless
        Meaning: Implemented equation audit IDs.

    Assumptions:
        - v0.2 implements equation kernels and residual assemblers, not full ISO 52016-1 application procedures.

    Sign convention:
        - No heat-flow sign convention is applied by this registry function.

    Unit convention:
        - No unit conversion is performed.

    Applicability:
        - Use to report equation implementation coverage for the current package version.

    Limitations:
        - The function reports code presence; it does not execute validation cases.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> len(implemented_equation_ids())
        34

    Tests:
        Unit tests:
            - tests/test_equations.py::test_all_equation_ids_are_registered_in_v0_2
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return list(IMPLEMENTED_EQUATION_AUDIT_IDS)
