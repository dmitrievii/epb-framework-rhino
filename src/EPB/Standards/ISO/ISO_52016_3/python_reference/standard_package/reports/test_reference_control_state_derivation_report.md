# Run report - test_reference_control_state_derivation

Package version: v1.0_final_audit_validated
Schema valid: True
Calculation status: completed_reference_control_state_and_hc_occ_mode_derivation_demo

## Outputs

- derived_hc_mode_from_previous_day_needs: CO
- derived_occupancy_mode: OCC-AW
- reference_control_state: {'table_number': 'Table C.2', 'state_number': 18, 'state_identifier': 'DA-CO-TV-RH-GX-LL', 'control_mode': 'automated', 'occupancy_mode': 'OCC-AW', 'selection_rule': 'occupied_awake_direct_state_match', 'modes_used': {'day_mode': 'DA', 'hc_mode': 'CO', 'tint_mode': 'TV', 'rad_mode': 'RH', 'glare_mode': 'GN', 'daylight_mode': 'LL'}, 'qualitative_table_32': {'qualitative_state': 'dark_or_darkest', 'manual_user_behaviour': 'fraction_keeps_light', 'automated_user_behaviour': 'fraction_intervenes_to_get_more_daylight'}, 'fraction_extended_by_rule': 1.0, 'occupant_correction_fraction': -0.2, 'occupant_correction_applied': True, 'corrected_extended_fraction': 0.8, 'state_extension_number_for_extended_part': 1, 'source_row': {'audit_id': 'ISO52016-3-TBL-C2', 'table_number': 'Table C.2', 'element_family': 'external_or_integrated_roller_or_chromogenic', 'space_category': 'residential', 'control_mode': 'automated', 'occupancy_case': 'occupied_awake', 'state_number': '18', 'state_identifier': 'DA-CO-TV-RH-GX-LL', 'fraction_extended_by_rule': '1', 'occupant_correction_fraction': '-0.2', 'state_extension_number_for_extended_part': '1', 'manual_unoccupied_rule': 'occupied_sleeping_or_unoccupied_same_position_as_last_occupied_hour', 'automated_unoccupied_rule': 'same_as_occupied_because_no_occupancy_sensor_assumed_without_occupant_correction', 'source_page': '49-50', 'comments': 'Flattened Annex C state-position row. Negative/above-unity values are preserved exactly as table data and are not clamped by lookup functions.'}}
