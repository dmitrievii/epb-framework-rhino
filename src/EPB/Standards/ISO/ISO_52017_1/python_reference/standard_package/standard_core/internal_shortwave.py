"""Internal short-wave solar distribution builders for ISO 52017-1 Formulae (21)-(25)."""

from __future__ import annotations

from dataclasses import dataclass
from math import isclose, isfinite
from typing import Any

from .coefficient_builder import AirBalanceInput, InternalSurfaceBalanceInput, SurfaceAirCoefficientBuildResult, build_and_optionally_solve_surface_air_global_balance_c, surface_air_build_result_to_dict
from .solar import direct_solar_entering_zone_w, diffuse_solar_entering_zone_w, internal_opaque_shortwave_flux_w_m2, solar_to_air_heat_flow_w


@dataclass(frozen=True)
class SurfaceShortwaveDistributionInput:
    """
    Summary:
        Input data structure for one internal surface receiving distributed short-wave solar heat.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.4.2
        Table/Equation: Formula (21)
        Audit ID: EQ-52017-021

    Fields:
        surface_index:
            Type: int
            Unit: count
            Meaning: One-based surface index matching an InternalSurfaceBalanceInput row.
            Required: yes
            Default: none
            Valid range: >= 1 and present in the surface-balance input list.
        distribution_factor:
            Type: float
            Unit: dimensionless
            Meaning: Distribution factor f_d for solar radiation absorbed at this internal surface.
            Required: yes
            Default: none
            Valid range: 0 <= value <= 1.
        source_note:
            Type: str
            Unit: dimensionless
            Meaning: Traceability note for the source of the distribution factor.
            Required: no
            Default: empty string
            Valid range: String.

    Validation:
        - surface_index shall be a positive integer.
        - distribution_factor shall be finite and within [0, 1].

    Used by:
        - standard_core.internal_shortwave.calculate_internal_shortwave_distribution_terms_c
        - standard_core.internal_shortwave.build_surface_air_system_with_internal_shortwave_distribution_c
    """

    surface_index: int
    distribution_factor: float
    source_note: str = ""


@dataclass(frozen=True)
class InternalShortwaveDistributionInput:
    """
    Summary:
        Input data structure for internal short-wave distribution from transmitted direct and diffuse solar gains.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.4.2 and 6.4.5.4.4
        Table/Equation: Formulae (21), (22), (23) and (25)
        Audit ID: EQ-52017-021; EQ-52017-022; EQ-52017-023; EQ-52017-025

    Fields:
        direct_irradiance_w_m2:
            Type: list[float]
            Unit: W/m2
            Meaning: Direct irradiance reaching each glazing system.
            Required: yes
            Default: none
            Valid range: each value >= 0.
        direct_solar_transmittance:
            Type: list[float]
            Unit: dimensionless
            Meaning: Direct solar transmittance for each glazing system.
            Required: yes
            Default: none
            Valid range: each value in [0, 1].
        sunlit_glazing_area_m2:
            Type: list[float]
            Unit: m2
            Meaning: Sunlit glazing area for the direct component of each glazing system.
            Required: yes
            Default: none
            Valid range: each value >= 0.
        diffuse_irradiance_w_m2:
            Type: list[float]
            Unit: W/m2
            Meaning: Diffuse irradiance reaching each glazing system.
            Required: yes
            Default: none
            Valid range: each value >= 0.
        diffuse_solar_transmittance:
            Type: list[float]
            Unit: dimensionless
            Meaning: Diffuse solar transmittance for each glazing system.
            Required: yes
            Default: none
            Valid range: each value in [0, 1].
        glazing_area_m2:
            Type: list[float]
            Unit: m2
            Meaning: Full glazing area for the diffuse component of each glazing system.
            Required: yes
            Default: none
            Valid range: each value >= 0.
        solar_to_air_factor:
            Type: float
            Unit: dimensionless
            Meaning: Fraction of entering solar heat immediately transferred to internal air.
            Required: yes
            Default: none
            Valid range: 0 <= value <= 1.
        solar_loss_factor:
            Type: float
            Unit: dimensionless
            Meaning: Fraction of entering solar radiation reflected back to the external environment.
            Required: yes
            Default: none
            Valid range: 0 <= value <= 1.
        surface_distributions:
            Type: list[SurfaceShortwaveDistributionInput]
            Unit: dimensionless
            Meaning: Distribution factors keyed by receiving internal surface index.
            Required: yes
            Default: none
            Valid range: Non-empty list with unique surface indices.
        source_note:
            Type: str
            Unit: dimensionless
            Meaning: Traceability note for glazing, optical, shading and distribution-factor inputs.
            Required: no
            Default: empty string
            Valid range: String.

    Validation:
        - Direct arrays shall have equal length and diffuse arrays shall have equal length.
        - Factors shall be finite and within their documented ranges.
        - Surface distribution indices shall be unique.

    Used by:
        - standard_core.internal_shortwave.calculate_internal_shortwave_distribution_terms_c
        - standard_core.internal_shortwave.build_surface_air_system_with_internal_shortwave_distribution_c
    """

    direct_irradiance_w_m2: list[float]
    direct_solar_transmittance: list[float]
    sunlit_glazing_area_m2: list[float]
    diffuse_irradiance_w_m2: list[float]
    diffuse_solar_transmittance: list[float]
    glazing_area_m2: list[float]
    solar_to_air_factor: float
    solar_loss_factor: float
    surface_distributions: list[SurfaceShortwaveDistributionInput]
    source_note: str = ""


@dataclass(frozen=True)
class InternalShortwaveDistributionResult:
    """
    Summary:
        Result data structure for Formula (21) internal-surface short-wave terms and Formula (25) solar-to-air flow.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.4.2 and 6.4.5.4.4
        Table/Equation: Formulae (21), (22), (23) and (25)
        Audit ID: EQ-52017-021; EQ-52017-022; EQ-52017-023; EQ-52017-025

    Fields:
        direct_solar_entering_zone_w:
            Type: float
            Unit: W
            Meaning: Formula (22) direct solar heat flow entering the zone.
            Required: yes
            Default: none
            Valid range: >= 0.
        diffuse_solar_entering_zone_w:
            Type: float
            Unit: W
            Meaning: Formula (23) diffuse solar heat flow entering the zone.
            Required: yes
            Default: none
            Valid range: >= 0.
        solar_to_air_heat_flow_w:
            Type: float
            Unit: W
            Meaning: Formula (25) heat flow directly transferred to internal air.
            Required: yes
            Default: none
            Valid range: >= 0.
        surface_shortwave_fluxes_w_m2:
            Type: dict[int, float]
            Unit: W/m2
            Meaning: Formula (21) absorbed internal short-wave heat-flow density per receiving surface.
            Required: yes
            Default: none
            Valid range: finite non-negative values.
        surface_absorbed_heat_flows_w:
            Type: dict[int, float]
            Unit: W
            Meaning: Absorbed internal short-wave heat flow per surface after multiplying by area.
            Required: yes
            Default: none
            Valid range: finite non-negative values.
        total_surface_absorbed_heat_flow_w:
            Type: float
            Unit: W
            Meaning: Sum of surface_absorbed_heat_flows_w.
            Required: yes
            Default: none
            Valid range: >= 0.
        distribution_factor_sum:
            Type: float
            Unit: dimensionless
            Meaning: Sum of supplied receiving-surface distribution factors.
            Required: yes
            Default: none
            Valid range: >= 0.
        notes:
            Type: list[str]
            Unit: dimensionless
            Meaning: Audit notes and consistency warnings.
            Required: yes
            Default: none
            Valid range: List of strings.

    Validation:
        - Surface fluxes shall match Formula (21) for each receiving surface.
        - The result records whether distribution factors sum to approximately one.

    Used by:
        - standard_core.internal_shortwave.apply_internal_shortwave_distribution_to_surface_air_inputs_c
        - standard_core.internal_shortwave.surface_air_internal_shortwave_build_result_to_dict
    """

    direct_solar_entering_zone_w: float
    diffuse_solar_entering_zone_w: float
    solar_to_air_heat_flow_w: float
    surface_shortwave_fluxes_w_m2: dict[int, float]
    surface_absorbed_heat_flows_w: dict[int, float]
    total_surface_absorbed_heat_flow_w: float
    distribution_factor_sum: float
    notes: list[str]


@dataclass(frozen=True)
class SurfaceAirInternalShortwaveBuildResult:
    """
    Summary:
        Result structure for a Formula (10) surface-air system including derived internal short-wave distribution terms.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.2, 6.4.3.3, 6.4.4, 6.4.5.4.2 and 6.4.5.4.4
        Table/Equation: Formulae (3), (4), (10), (21), (22), (23) and (25)
        Audit ID: EQ-52017-003; EQ-52017-004; EQ-52017-010; EQ-52017-021; EQ-52017-022; EQ-52017-023; EQ-52017-025

    Fields:
        surface_air_result:
            Type: SurfaceAirCoefficientBuildResult
            Unit: dimensionless
            Meaning: Assembled and optionally solved Formula (10) system after adding short-wave terms.
            Required: yes
            Default: none
            Valid range: Valid build result.
        shortwave_distribution:
            Type: InternalShortwaveDistributionResult
            Unit: dimensionless
            Meaning: Derived surface and air solar terms used in the build.
            Required: yes
            Default: none
            Valid range: Valid internal short-wave distribution result.
        augmented_surface_inputs:
            Type: list[InternalSurfaceBalanceInput]
            Unit: dimensionless
            Meaning: Surface inputs after adding Formula (21) fluxes to known_heat_flux_to_surface_w_m2.
            Required: yes
            Default: none
            Valid range: Same length as the original surface inputs.
        augmented_air_balance_input:
            Type: AirBalanceInput
            Unit: dimensionless
            Meaning: Air-balance input after adding Formula (25) solar-to-air heat flow.
            Required: yes
            Default: none
            Valid range: Valid air input.
        notes:
            Type: list[str]
            Unit: dimensionless
            Meaning: Audit notes for the coupled build.
            Required: yes
            Default: none
            Valid range: List of strings.

    Validation:
        - Surface distribution indices shall map to existing internal surfaces.
        - The assembled Formula (10) system shall remain square and traceable.

    Used by:
        - standard_core.internal_shortwave.surface_air_internal_shortwave_build_result_to_dict
        - standard_core.runner_support.run_case_file
    """

    surface_air_result: SurfaceAirCoefficientBuildResult
    shortwave_distribution: InternalShortwaveDistributionResult
    augmented_surface_inputs: list[InternalSurfaceBalanceInput]
    augmented_air_balance_input: AirBalanceInput
    notes: list[str]


def calculate_internal_shortwave_distribution_terms_c(shortwave_input: InternalShortwaveDistributionInput, surface_inputs: list[InternalSurfaceBalanceInput] | tuple[InternalSurfaceBalanceInput, ...]) -> InternalShortwaveDistributionResult:
    """
    Summary:
        Calculate internal short-wave surface fluxes and solar-to-air heat flow from transmitted solar gains.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.4.2 and 6.4.5.4.4
        Annex: None
        Equation/Table: Formulae (21), (22), (23) and (25)
        Audit ID: EQ-52017-021; EQ-52017-022; EQ-52017-023; EQ-52017-025
        Normative status: normative equation with explicit distribution-factor inputs

    Mathematical form:
        Phi_sol_dir and Phi_sol_dif are calculated from glazing data; q_sol_int,j = f_d,j*(1-f_sa)*(1-f_sl)*(Phi_sol_dir+Phi_sol_dif)/A_j; Phi_sa = f_sa*(1-f_sl)*(Phi_sol_dir+Phi_sol_dif)

    Parameters:
        shortwave_input:
            Type: InternalShortwaveDistributionInput
            Unit: dimensionless
            Meaning: Glazing solar data, solar factors and receiving-surface distribution factors.
            Valid range: Validated dataclass instance.
            Source: climate/solar preprocessing, glazing data and application-specific distribution model
        surface_inputs:
            Type: list[InternalSurfaceBalanceInput] | tuple[InternalSurfaceBalanceInput, ...]
            Unit: dimensionless
            Meaning: Surface rows providing the receiving surface areas for Formula (21).
            Valid range: Non-empty sequence with unique one-based surface indices.
            Source: zone geometry and coefficient-builder input

    Returns:
        Type: InternalShortwaveDistributionResult
        Unit: dimensionless
        Meaning: Direct/diffuse entering solar gains, solar-to-air heat flow and per-surface absorbed short-wave fluxes.

    Assumptions:
        - Irradiance values have already been projected to the relevant glazing systems.
        - Transmittance, sunlit areas, solar-to-air factor, solar-loss factor and distribution factors are explicit inputs.
        - Surface areas are taken from the matching InternalSurfaceBalanceInput objects.

    Sign convention:
        - Positive q_sol_int is absorbed at the internal surface.
        - Positive Phi_sa is supplied to the internal air balance.

    Unit convention:
        - W/m2 multiplied by m2 gives W for glazing gains.
        - Internal surface fluxes remain W/m2 for insertion into Formula (4) rows.

    Applicability:
        - Applicable to the generic single-zone short-wave distribution step when distribution factors are already known.

    Limitations:
        - Does not calculate solar angles, shading geometry, view-dependent transmittance, solar-loss factor or distribution factors.
        - Does not split covered and uncovered glazing/blind portions; such preprocessing must be explicit upstream.

    Raises:
        ValueError: If arrays, factors, surface mappings or areas are invalid.

    Examples:
        >>> s = [InternalSurfaceBalanceInput(1, 10.0, 3.0)]
        >>> sw = InternalShortwaveDistributionInput([100.0], [0.5], [1.0], [50.0], [0.5], [2.0], 0.1, 0.2, [SurfaceShortwaveDistributionInput(1, 1.0)])
        >>> round(calculate_internal_shortwave_distribution_terms_c(sw, s).surface_shortwave_fluxes_w_m2[1], 3)
        7.2

    Tests:
        Unit tests:
            - tests/test_internal_shortwave_distribution_builder.py::test_calculate_internal_shortwave_distribution_terms
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    surfaces = _surface_map(surface_inputs)
    _validate_shortwave_input(shortwave_input, surfaces)
    direct_w = direct_solar_entering_zone_w(
        shortwave_input.direct_irradiance_w_m2,
        shortwave_input.direct_solar_transmittance,
        shortwave_input.sunlit_glazing_area_m2,
    )
    diffuse_w = diffuse_solar_entering_zone_w(
        shortwave_input.diffuse_irradiance_w_m2,
        shortwave_input.diffuse_solar_transmittance,
        shortwave_input.glazing_area_m2,
    )
    solar_to_air_w = solar_to_air_heat_flow_w(shortwave_input.solar_to_air_factor, shortwave_input.solar_loss_factor, direct_w, diffuse_w)
    fluxes: dict[int, float] = {}
    absorbed_w: dict[int, float] = {}
    distribution_sum = 0.0
    for distribution in shortwave_input.surface_distributions:
        area_m2 = surfaces[distribution.surface_index].area_m2
        q_w_m2 = internal_opaque_shortwave_flux_w_m2(
            distribution.distribution_factor,
            shortwave_input.solar_to_air_factor,
            shortwave_input.solar_loss_factor,
            direct_w,
            diffuse_w,
            area_m2,
        )
        fluxes[distribution.surface_index] = q_w_m2
        absorbed_w[distribution.surface_index] = q_w_m2 * area_m2
        distribution_sum += distribution.distribution_factor
    total_absorbed_w = sum(absorbed_w.values())
    notes = [
        "Internal short-wave terms derived from Formulae (21), (22), (23) and (25).",
        "Distribution factors are accepted as explicit input; this package does not derive them from room geometry or solar angles.",
    ]
    if not isclose(distribution_sum, 1.0, rel_tol=1e-9, abs_tol=1e-9):
        notes.append(f"Distribution-factor sum is {distribution_sum}; it is recorded for audit review and not normalized silently.")
    else:
        notes.append("Distribution-factor sum is approximately 1.0; no normalization was applied.")
    return InternalShortwaveDistributionResult(
        direct_solar_entering_zone_w=direct_w,
        diffuse_solar_entering_zone_w=diffuse_w,
        solar_to_air_heat_flow_w=solar_to_air_w,
        surface_shortwave_fluxes_w_m2=fluxes,
        surface_absorbed_heat_flows_w=absorbed_w,
        total_surface_absorbed_heat_flow_w=total_absorbed_w,
        distribution_factor_sum=distribution_sum,
        notes=notes,
    )


def apply_internal_shortwave_distribution_to_surface_air_inputs_c(surface_inputs: list[InternalSurfaceBalanceInput] | tuple[InternalSurfaceBalanceInput, ...], air_balance_input: AirBalanceInput, shortwave_result: InternalShortwaveDistributionResult) -> tuple[list[InternalSurfaceBalanceInput], AirBalanceInput]:
    """
    Summary:
        Add Formula (21) surface fluxes and Formula (25) solar-to-air flow to surface-air coefficient-builder inputs.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.2, 6.4.3.3, 6.4.5.4.2 and 6.4.5.4.4
        Annex: None
        Equation/Table: Formulae (3), (4), (21) and (25)
        Audit ID: EQ-52017-003; EQ-52017-004; EQ-52017-021; EQ-52017-025
        Normative status: normative equation coupling with package coefficient-builder interface

    Mathematical form:
        q_known,j,new = q_known,j,old + q_sol_int,j and Phi_known_air,new = Phi_known_air,old + Phi_sa

    Parameters:
        surface_inputs:
            Type: list[InternalSurfaceBalanceInput] | tuple[InternalSurfaceBalanceInput, ...]
            Unit: dimensionless
            Meaning: Surface coefficient-builder inputs before adding short-wave terms.
            Valid range: Non-empty sequence with unique one-based surface indices.
            Source: user input or upstream coefficient builders
        air_balance_input:
            Type: AirBalanceInput
            Unit: dimensionless
            Meaning: Air-balance input before adding solar-to-air heat flow.
            Valid range: Validated dataclass instance.
            Source: user input or upstream coefficient builders
        shortwave_result:
            Type: InternalShortwaveDistributionResult
            Unit: dimensionless
            Meaning: Derived short-wave surface fluxes and solar-to-air heat flow.
            Valid range: Valid result from calculate_internal_shortwave_distribution_terms_c.
            Source: Formulae (21), (22), (23) and (25)

    Returns:
        Type: tuple[list[InternalSurfaceBalanceInput], AirBalanceInput]
        Unit: dimensionless
        Meaning: Augmented surface and air inputs ready for Formula (10) assembly.

    Assumptions:
        - Existing known_heat_flux_to_surface_w_m2 terms do not already include the same Formula (21) short-wave component.
        - Existing known_heat_flow_to_air_w does not already include the same Formula (25) solar-to-air component.

    Sign convention:
        - Positive surface short-wave flux is added to known_heat_flux_to_surface_w_m2.
        - Positive solar-to-air heat flow is added to known_heat_flow_to_air_w.

    Unit convention:
        - Surface terms remain W/m2 and air terms remain W.
        - No hidden area conversion is performed in this augmentation step.

    Applicability:
        - Use directly before Formula (10) surface-air assembly when short-wave terms are generated by this package.

    Limitations:
        - Does not detect double counting beyond traceability notes.

    Raises:
        ValueError: If surface mappings, air terms or short-wave values are invalid.

    Examples:
        >>> s = [InternalSurfaceBalanceInput(1, 10.0, 3.0, known_heat_flux_to_surface_w_m2=1.0)]
        >>> r = InternalShortwaveDistributionResult(0.0, 0.0, 2.0, {1: 3.0}, {1: 30.0}, 30.0, 1.0, [])
        >>> new_s, new_air = apply_internal_shortwave_distribution_to_surface_air_inputs_c(s, AirBalanceInput(), r)
        >>> (new_s[0].known_heat_flux_to_surface_w_m2, new_air.known_heat_flow_to_air_w)
        (4.0, 2.0)

    Tests:
        Unit tests:
            - tests/test_internal_shortwave_distribution_builder.py::test_apply_internal_shortwave_distribution_augments_surface_and_air_terms
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    surfaces = list(surface_inputs)
    surface_by_index = _surface_map(surfaces)
    _validate_air_balance_input(air_balance_input)
    _validate_shortwave_result(shortwave_result, surface_by_index)
    augmented_surfaces: list[InternalSurfaceBalanceInput] = []
    for surface in surfaces:
        added_flux_w_m2 = shortwave_result.surface_shortwave_fluxes_w_m2.get(surface.surface_index, 0.0)
        note_parts = [part for part in [surface.source_note, "Formula (21) internal short-wave flux added by internal_shortwave builder." if added_flux_w_m2 else ""] if part]
        augmented_surfaces.append(
            InternalSurfaceBalanceInput(
                surface_index=surface.surface_index,
                area_m2=surface.area_m2,
                convective_coefficient_w_m2k=surface.convective_coefficient_w_m2k,
                additional_surface_temperature_coefficient_w_m2k=surface.additional_surface_temperature_coefficient_w_m2k,
                known_heat_flux_to_surface_w_m2=surface.known_heat_flux_to_surface_w_m2 + added_flux_w_m2,
                source_note=" ".join(note_parts),
            )
        )
    air_note = " ".join(part for part in [air_balance_input.source_note, "Formula (25) solar-to-air heat flow added by internal_shortwave builder."] if part)
    augmented_air = AirBalanceInput(
        known_heat_flow_to_air_w=air_balance_input.known_heat_flow_to_air_w + shortwave_result.solar_to_air_heat_flow_w,
        additional_air_temperature_coefficient_w_k=air_balance_input.additional_air_temperature_coefficient_w_k,
        air_capacity_heat_flow_w=air_balance_input.air_capacity_heat_flow_w,
        source_note=air_note,
    )
    return augmented_surfaces, augmented_air


def build_surface_air_system_with_internal_shortwave_distribution_c(surface_inputs: list[InternalSurfaceBalanceInput] | tuple[InternalSurfaceBalanceInput, ...], air_balance_input: AirBalanceInput, shortwave_input: InternalShortwaveDistributionInput, solve: bool = True) -> SurfaceAirInternalShortwaveBuildResult:
    """
    Summary:
        Build and optionally solve a Formula (10) surface-air system with derived internal short-wave solar distribution terms.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.2, 6.4.3.3, 6.4.4, 6.4.5.4.2 and 6.4.5.4.4
        Annex: None
        Equation/Table: Formulae (3), (4), (10), (21), (22), (23) and (25)
        Audit ID: EQ-52017-003; EQ-52017-004; EQ-52017-010; EQ-52017-021; EQ-52017-022; EQ-52017-023; EQ-52017-025
        Normative status: normative equations with explicit non-standard distribution inputs

    Mathematical form:
        derive Phi_sol_dir, Phi_sol_dif, q_sol_int,j and Phi_sa; augment surface/air known terms; assemble Pi*theta = Gamma

    Parameters:
        surface_inputs:
            Type: list[InternalSurfaceBalanceInput] | tuple[InternalSurfaceBalanceInput, ...]
            Unit: dimensionless
            Meaning: Surface rows before internal short-wave augmentation.
            Valid range: Non-empty sequence with unique one-based indices.
            Source: user input or upstream coefficient builders
        air_balance_input:
            Type: AirBalanceInput
            Unit: dimensionless
            Meaning: Internal-air row input before solar-to-air augmentation.
            Valid range: Validated dataclass instance.
            Source: user input or upstream coefficient builders
        shortwave_input:
            Type: InternalShortwaveDistributionInput
            Unit: dimensionless
            Meaning: Glazing solar data and distribution-factor input.
            Valid range: Validated dataclass instance.
            Source: climate, glazing, shading and distribution-factor preprocessing
        solve:
            Type: bool
            Unit: dimensionless
            Meaning: Whether to solve the assembled Formula (10) system.
            Valid range: True or False.
            Source: user input

    Returns:
        Type: SurfaceAirInternalShortwaveBuildResult
        Unit: dimensionless
        Meaning: Derived short-wave terms, augmented inputs and assembled/solved Formula (10) result.

    Assumptions:
        - The short-wave distribution terms are not already included in the input surface and air known terms.
        - Distribution factors are used exactly as supplied and are not normalized.
        - The builder remains a single-time-step coefficient assembly, not a complete hourly zone simulation.

    Sign convention:
        - Positive Formula (21) flux is added to internal surface known heat flux.
        - Positive Formula (25) heat flow is added to internal air known heat flow.

    Unit convention:
        - W/m2 surface terms and W air terms remain separated until the air row performs explicit area weighting for convection.
        - No unit conversion is performed.

    Applicability:
        - Applicable to auditable coefficient assembly where glazing solar gains and distribution factors are explicit inputs.

    Limitations:
        - Does not calculate solar position, irradiation conversion, shading geometry, distribution factors, solar-loss factor or glazing optical properties.
        - Does not include nonlinear radiosity, transient conduction, ground coupling, controls or multi-zone coupling unless combined with other builders by an application layer.

    Raises:
        ValueError: If inputs are invalid or the assembled system cannot be solved when solve is True.

    Examples:
        >>> s = [InternalSurfaceBalanceInput(1, 10.0, 3.0, -1.0, 20.0)]
        >>> sw = InternalShortwaveDistributionInput([100.0], [0.5], [1.0], [50.0], [0.5], [2.0], 0.1, 0.2, [SurfaceShortwaveDistributionInput(1, 1.0)])
        >>> result = build_surface_air_system_with_internal_shortwave_distribution_c(s, AirBalanceInput(), sw, solve=False)
        >>> result.shortwave_distribution.solar_to_air_heat_flow_w
        8.0

    Tests:
        Unit tests:
            - tests/test_internal_shortwave_distribution_builder.py::test_build_surface_air_system_with_internal_shortwave_distribution
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    shortwave_result = calculate_internal_shortwave_distribution_terms_c(shortwave_input, surface_inputs)
    augmented_surfaces, augmented_air = apply_internal_shortwave_distribution_to_surface_air_inputs_c(surface_inputs, air_balance_input, shortwave_result)
    surface_air_result = build_and_optionally_solve_surface_air_global_balance_c(augmented_surfaces, augmented_air, solve)
    notes = [
        "Formula (21) internal short-wave surface fluxes and Formula (25) solar-to-air heat flow were inserted before Formula (10) assembly.",
        "This builder does not normalize distribution factors or derive them from geometry.",
    ]
    return SurfaceAirInternalShortwaveBuildResult(
        surface_air_result=surface_air_result,
        shortwave_distribution=shortwave_result,
        augmented_surface_inputs=augmented_surfaces,
        augmented_air_balance_input=augmented_air,
        notes=notes,
    )


def surface_air_internal_shortwave_build_result_to_dict(result: SurfaceAirInternalShortwaveBuildResult) -> dict[str, Any]:
    """
    Summary:
        Convert a surface-air internal-shortwave build result to a JSON-serializable dictionary.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1
        Annex: None
        Equation/Table: Calculation report requirement
        Audit ID: CL-52017-026
        Normative status: normative report requirement

    Mathematical form:
        dataclass result -> JSON-serializable audit payload

    Parameters:
        result:
            Type: SurfaceAirInternalShortwaveBuildResult
            Unit: dimensionless
            Meaning: Result object to serialize for reports and runner outputs.
            Valid range: Valid build result.
            Source: build_surface_air_system_with_internal_shortwave_distribution_c

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: JSON-serializable report payload.

    Assumptions:
        - The result object has already been validated by the builder.

    Sign convention:
        - Numeric values keep the signs used by the underlying equation kernels.

    Unit convention:
        - Units are encoded in key names where relevant.

    Applicability:
        - Use for runner output and audit reporting.

    Limitations:
        - Does not perform additional calculations or validation.

    Raises:
        ValueError: If result is not a SurfaceAirInternalShortwaveBuildResult instance.

    Examples:
        >>> s = [InternalSurfaceBalanceInput(1, 10.0, 3.0)]
        >>> sw = InternalShortwaveDistributionInput([0.0], [0.0], [1.0], [0.0], [0.0], [1.0], 0.0, 0.0, [SurfaceShortwaveDistributionInput(1, 1.0)])
        >>> payload = surface_air_internal_shortwave_build_result_to_dict(build_surface_air_system_with_internal_shortwave_distribution_c(s, AirBalanceInput(), sw, False))
        >>> 'shortwave_distribution' in payload
        True

    Tests:
        Unit tests:
            - tests/test_internal_shortwave_distribution_builder.py::test_result_serialization_contains_shortwave_payload
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not isinstance(result, SurfaceAirInternalShortwaveBuildResult):
        raise ValueError("result must be a SurfaceAirInternalShortwaveBuildResult instance.")
    solution_payload = None
    base_payload = surface_air_build_result_to_dict(result.surface_air_result)
    if base_payload.get("solution"):
        solution_payload = base_payload["solution"]
    return {
        "surface_air_result": base_payload,
        "shortwave_distribution": {
            "direct_solar_entering_zone_w": result.shortwave_distribution.direct_solar_entering_zone_w,
            "diffuse_solar_entering_zone_w": result.shortwave_distribution.diffuse_solar_entering_zone_w,
            "solar_to_air_heat_flow_w": result.shortwave_distribution.solar_to_air_heat_flow_w,
            "surface_shortwave_fluxes_w_m2": {str(k): v for k, v in result.shortwave_distribution.surface_shortwave_fluxes_w_m2.items()},
            "surface_absorbed_heat_flows_w": {str(k): v for k, v in result.shortwave_distribution.surface_absorbed_heat_flows_w.items()},
            "total_surface_absorbed_heat_flow_w": result.shortwave_distribution.total_surface_absorbed_heat_flow_w,
            "distribution_factor_sum": result.shortwave_distribution.distribution_factor_sum,
            "notes": result.shortwave_distribution.notes,
        },
        "augmented_surface_inputs": [
            {
                "surface_index": item.surface_index,
                "area_m2": item.area_m2,
                "convective_coefficient_w_m2k": item.convective_coefficient_w_m2k,
                "additional_surface_temperature_coefficient_w_m2k": item.additional_surface_temperature_coefficient_w_m2k,
                "known_heat_flux_to_surface_w_m2": item.known_heat_flux_to_surface_w_m2,
                "source_note": item.source_note,
            }
            for item in result.augmented_surface_inputs
        ],
        "augmented_air_balance_input": {
            "known_heat_flow_to_air_w": result.augmented_air_balance_input.known_heat_flow_to_air_w,
            "air_capacity_heat_flow_w": result.augmented_air_balance_input.air_capacity_heat_flow_w,
            "source_note": result.augmented_air_balance_input.source_note,
        },
        "notes": result.notes,
        "solution": solution_payload,
    }


def _surface_map(surface_inputs: list[InternalSurfaceBalanceInput] | tuple[InternalSurfaceBalanceInput, ...]) -> dict[int, InternalSurfaceBalanceInput]:
    surfaces = list(surface_inputs)
    if not surfaces:
        raise ValueError("surface_inputs must not be empty.")
    mapping: dict[int, InternalSurfaceBalanceInput] = {}
    for surface in surfaces:
        if not isinstance(surface.surface_index, int) or surface.surface_index < 1:
            raise ValueError("surface_index values must be positive integers.")
        if surface.surface_index in mapping:
            raise ValueError("surface_index values must be unique.")
        if not isfinite(surface.area_m2) or surface.area_m2 <= 0.0:
            raise ValueError("surface areas must be finite and greater than zero.")
        if not isfinite(surface.convective_coefficient_w_m2k) or surface.convective_coefficient_w_m2k < 0.0:
            raise ValueError("convective coefficients must be finite and non-negative.")
        if not isfinite(surface.additional_surface_temperature_coefficient_w_m2k) or not isfinite(surface.known_heat_flux_to_surface_w_m2):
            raise ValueError("surface coefficient and known flux values must be finite.")
        mapping[surface.surface_index] = surface
    return mapping


def _validate_shortwave_input(shortwave_input: InternalShortwaveDistributionInput, surfaces: dict[int, InternalSurfaceBalanceInput]) -> None:
    if not shortwave_input.surface_distributions:
        raise ValueError("surface_distributions must not be empty.")
    distribution_indices: set[int] = set()
    for distribution in shortwave_input.surface_distributions:
        if not isinstance(distribution.surface_index, int) or distribution.surface_index < 1:
            raise ValueError("short-wave surface_index values must be positive integers.")
        if distribution.surface_index not in surfaces:
            raise ValueError("each short-wave distribution surface_index must map to a surface input.")
        if distribution.surface_index in distribution_indices:
            raise ValueError("short-wave distribution surface_index values must be unique.")
        if not isfinite(distribution.distribution_factor) or not 0.0 <= distribution.distribution_factor <= 1.0:
            raise ValueError("distribution factors must be finite and within [0, 1].")
        distribution_indices.add(distribution.surface_index)
    for name, value in (("solar_to_air_factor", shortwave_input.solar_to_air_factor), ("solar_loss_factor", shortwave_input.solar_loss_factor)):
        if not isfinite(value) or not 0.0 <= value <= 1.0:
            raise ValueError(f"{name} must be finite and within [0, 1].")


def _validate_air_balance_input(air_balance_input: AirBalanceInput) -> None:
    if not isfinite(air_balance_input.known_heat_flow_to_air_w) or not isfinite(air_balance_input.air_capacity_heat_flow_w):
        raise ValueError("air-balance heat-flow values must be finite.")


def _validate_shortwave_result(shortwave_result: InternalShortwaveDistributionResult, surfaces: dict[int, InternalSurfaceBalanceInput]) -> None:
    if not isfinite(shortwave_result.solar_to_air_heat_flow_w) or shortwave_result.solar_to_air_heat_flow_w < 0.0:
        raise ValueError("solar_to_air_heat_flow_w must be finite and non-negative.")
    for surface_index, flux in shortwave_result.surface_shortwave_fluxes_w_m2.items():
        if surface_index not in surfaces:
            raise ValueError("shortwave_result contains a surface not present in surface_inputs.")
        if not isfinite(flux) or flux < 0.0:
            raise ValueError("surface short-wave flux values must be finite and non-negative.")
