# Reference heating-month operator transfer

Baseline CI 49539921425: managed historical replay 44/44, Master 35/36; 11 normative blockers. The equipment receipt is now bound and annual Eq82/84 arithmetic independently verifies.

The common reference generator and reference fan previously called the generic `AllowableMonthlyUsefulHeating` operator (which cuts off at reference gamma > 2) even after applying a real-gamma gate. H5050-1:2025 section 7.4.2 Eq58–67 and 7.4.3 Eq68–77 instead select the inactive month by the real gamma, independently of the reference/allowable gamma. Section 8 applies the analogous calculation to NWG. Restore the existing signed-gain operator H5050B12LGainBoundary for both common reference consumers, keeping the real gain-ratio numerator distinct from the real base-gain sign test. The original historical entry point and frozen expected receipts are unchanged. This corrects the actual monthly demand consumed by H5056 heating-period and H5057 air-treatment scheduling, not merely a closure flag.

The new M01 thermal assertions test positive Eq77 heat despite reference gamma >2, negative controls for real gamma >2 and signed Eq75, and distinct real base-gain sign. Do not infer the result of the synthetic M01 campaign without execution. Retain the explicit heating-calendar residual, raw characteristic validity, cooling allocation shortfall, independent HP rating and normative reference requirement gates. Extra scoped diagnostics expose zone/month and actual unsupported characteristic and unserved cooling quantities in the existing closure report.

No claim of all 44 canonical-route qualification or native Rhino release.
