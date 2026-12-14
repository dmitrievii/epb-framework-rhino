# B 8110 policy resolution contract

Policy resolution is evidence-driven. A branch is frozen only when all B 8110-6-2 checks pass and all passing candidates agree on that branch.

Statuses:

- `RESOLVED`: every all-pass candidate uses one value.
- `UNDERDETERMINED`: two or more values survive all checks.
- `UNRESOLVED`: no all-pass candidate exists.
- `NOT_EXERCISED`: the official validation corpus does not reach the branch.

A policy sweep must never select the candidate with merely the smallest numerical error and call it normative. "Best fit" is diagnostic only. Release freeze requires the published rounding intervals to pass.

The high-risk dimensions in beta.2 are ANOM-001 (equations 48/62), ANOM-008 (mu_L), and ANOM-009 (cooling term order). ANOM-005/006/007 are reported even where the B 8110-6-2 corpus cannot uniquely discriminate them.
