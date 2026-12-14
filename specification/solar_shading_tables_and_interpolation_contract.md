# Solar shading tables and interpolation contract

Tables 12, 13 and 14 are stored in `b8110-6-1-solar-factors.json` as 60 exact rows. The axes are surface tilt 0/30/60/90 degrees, obstruction angle 0/20/40/60/80 degrees and orientation groups south/east-west/north. Intermediate values are calculated by sequential linear interpolation; the order is mathematically equivalent to trilinear interpolation.

Azimuth uses the public project convention north=0, east=90, south=180, west=270. It is reduced to absolute angular distance from south for the symmetric east/west table branch.

No extrapolation is performed. Detailed obstruction angles outside 0..80 degrees are rejected. Overhang and side-fin inputs at or below 30 degrees are set to the unshaded 0-degree table branch.
