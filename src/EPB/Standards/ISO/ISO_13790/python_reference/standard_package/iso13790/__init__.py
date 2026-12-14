"""ISO 13790:2008 audit-driven implementation scaffold.

This package is intentionally traceability-first. It contains a full audit inventory
of detected equations/tables and implemented reference functions for the reviewed
subset.
"""

__version__ = "0.18.0-annex-h-accuracy-annex-k-flowcharts"

# Annex C simple-hourly 5R1C implementation is available in iso13790.annex_c.
# Clause 8 transmission heat transfer is available in iso13790.transmission.
# Clause 9 ventilation heat transfer is available in iso13790.ventilation.
# Clause 10 internal heat gains are available in iso13790.internal_gains.
# Clause 11 solar heat gains are available in iso13790.solar_gains.
# Clause 12 dynamic parameters are available in iso13790.dynamic_parameters.
# Clause 13 indoor conditions are available in iso13790.indoor_conditions.

# Clause 14 energy use for space heating and cooling is available in iso13790.energy_use.
# Clause 7 energy need procedure completion is available in iso13790.energy_need.

# Annex E special elements are available in iso13790.annex_e.

# Annex D alternative monthly cooling formulation is available in iso13790.annex_d.

# Annex F climate-related data are available in iso13790.annex_f.
# Annex G simplified methods and standard input data are available in iso13790.annex_g.
# Annex I utilization-factor derivations are available in iso13790.annex_i.
from .annex_g import *  # noqa: F401,F403
from .annex_i import *  # noqa: F401,F403

# Annex A parallel routes in normative references are available in iso13790.annex_a.
# Clause 15 reporting helpers are available in iso13790.reporting.
from .annex_a import *  # noqa: F401,F403
from .reporting import *  # noqa: F401,F403

# Annex H accuracy guidance and Annex K flow-chart metadata are available in
# iso13790.annex_h and iso13790.annex_k.
from .annex_h import *  # noqa: F401,F403
from .annex_k import *  # noqa: F401,F403
