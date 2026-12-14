# EN ISO 13370 — M2-5 ground heat transfer

Country-neutral implementation of EN ISO 13370:2017 / ISO 13370:2017, using the Austrian identical issue ÖNORM EN ISO 13370:2018-02 as the primary source.

Phase 7.3 implements the scalar/procedural Formulae (1)-(20), Clause 7.5, Annex C (C.1-C.15), Annex D (D.1-D.6), Annex E (E.1-E.4), Annex F (F.1-F.3 interface), Annex G (G.1-G.7), and Annex H (H.1-H.11), plus explicit Annex-A/B choice contracts and normative table data required by the generic route.

The formula path accepts ISO 6946 construction resistances. Wall/floor `Psi_wf` remains a typed external input until ISO 14683 is integrated; the implementation never silently substitutes zero. Annex F is a capability surface for future dynamic ISO 52016 use and does not add an hourly solver to AT2025.
