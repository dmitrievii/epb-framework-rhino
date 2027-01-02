# Usage profile authoring qualification

The reference-scenario matrix contains 48 historical fixture variants with a populated
`Project.UseZones[].UsageProfileId.Value`. They use three distinct catalogue profiles.
Nineteen use WG_1_2, 21 use WG_10_PLUS, and eight use OFFICE. All 48
`Project.UseZones[].ProfileOverrides` entries are null. This accounts for one
unique populated authoring input at that boundary, the profile assignment. The
fixtures inherit their parameter values from the catalogue.

The Austrian workspace exposes 24 scalar or categorical source quantities and one
monthly source calendar. Twenty scalar keys and the calendar have override handlers,
subject to profile applicability and the existing validation rules. Humidity class,
moisture excess, humidity requirement and the complementary equipment gain fraction
are read-only. Aggregate hours and split gains are derived. The H5057 fixed-source
calendar rejects project overrides without separate calendar authority. A profile edit
in the comparative workflow does not confer statutory authority.

Provenance includes the edition, dataset, profile ID and exact dataset member.
The dataset identifies B 8110-5 Tables 4–9 as a group. Cooling internal gains have
a narrower Table 9 citation in the source resolver. The remaining fields retain
the dataset's source granularity.

## Manual Rhino 8 acceptance

1. Close Rhino. Back up the previously installed GHA and place the candidate in the
   Grasshopper Libraries folder. Keep one installed EPB assembly. Reopen Rhino 8
   and Grasshopper. Use a copy of the working Grasshopper document.
2. From Zone Manager's context menu open **Building → Usage Profiles**. In the
   Default Functional Set, select an Austrian source such as OFFICE. Expand all
   sections and inspect a row's context menu for its default, effective value,
   unit, provenance and admissibility.
3. Clone the profile and assign the clone to a custom Functional Set. Use the
   zone filter and **Assign visible zones to this set** to assign a subset.
   Verify that zones outside the subset still inherit their previous profile.
4. Change an applicable setpoint or hygienic air-change rate. Open **Monthly use
   days** and inspect the source and effective table and bars. Edit the calendar,
   save, close and reopen. Check both edits and assignment membership.
5. Run the existing **Complete Calculation** downstream. Confirm the edited input
   produces a fresh solve. Reset it and verify the inherited value returns.
   Record any held assessment, along with its diagnostics. Verify that a
   fixed-authority H5057 calendar rejects an engineering calendar override.

Native save/reopen, the live Grasshopper cache and complete six-state execution are
host acceptance checks. The managed profile tests exercise the archive code and
calculation-ready inputs.
