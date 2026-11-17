# Track catalogue and manufacturer counterparts

Current basis: Hornby OO, expanded and checked 9 November 2026. Rail gauge is 16.5 mm; the OO scale ratio remains a separate definition. Names, identifiers and comments in C# are generic. Manufacturer references belong in this document only.

## Available parts

Each row is one available in-game part. Dimensions describe the authored planning centreline, in millimetres. Curves are analytic circular arcs. LH/RH denotes the branch hand when looking from the common toe toward the heels.

| In-game part | Authored dimensions | Hornby counterpart | Mapping |
| --- | --- | --- | --- |
| Short Straight (`s38`) | 38 mm | R610, Short/Quarter Straight | Published length |
| Long Straight (`s670`) | 670 mm | R603, Long Straight | Published length |
| Radius 4 Single Curve (`r4-22`) | R572, 22.5 degrees | R8261 | Published radius/angle |
| Radius 4 Double Curve (`r4-45`) | R572, 45 degrees | R8262 | Published radius/angle |
| Single Straight | 168 mm | R600, Straight | Published length |
| Double Straight | 335 mm | R601, Double Straight | Published length |
| Radius 1 Single Curve | R371, 22.5 degrees | R604 | Published radius/angle |
| Radius 1 Double Curve | R371, 45 degrees | R605 | Published radius/angle |
| Radius 2 Single Curve | R438, 22.5 degrees | R606 | Published radius/angle |
| Radius 2 Double Curve | R438, 45 degrees | R607 | Published radius/angle |
| Radius 3 Single Curve | R505, 22.5 degrees | R608 | Published radius/angle |
| Radius 3 Double Curve | R505, 45 degrees | R609 | Published radius/angle |
| Small LH Turnout | Through 168; branch R438, 22.5 degrees | R8072, Left Hand Point | Standard footprint |
| Small RH Turnout | Through 168; branch R438, 22.5 degrees | R8073, Right Hand Point | Mirrored standard footprint |
| Large LH Turnout | Through 245; branch R852, 11.25 degrees plus tangent tail | R8077, Left Hand Express Point | Express planning footprint |
| Large RH Turnout | Through 245; branch R852, 11.25 degrees plus tangent tail | R8078, Right Hand Express Point | Mirrored express footprint |

These are geometry counterparts, not licensed replicas. Sleepers, rail cross-sections, operating levers and the 6 mm insulated-frog region are simplified game geometry. The current electrical model uses insulated frogs and switched route buses for both sizes.

The standard/express range supplies two sizes for the present scope. The previous Medium LH/RH Turnout entries have been removed from the placement catalogue. Existing saved small/medium/large turnouts from the earlier PECO-based implementation remain loadable with their original geometry and links; they are labelled Legacy Turnout and cannot be newly placed from the catalogue.

Large-radius plain curves, curved/Y turnouts, crossings and flex track remain outside the current catalogue. Controller feeders and uncoupling ramps are separate functional objects rather than extra branded track pieces.

## Construction expansion sources — 9 November 2026

- [Hornby R610](https://uk.hornby.com/products/quarter-straight-r610) explicitly specifies 38 mm despite its “quarter” naming; no inferred quarter of 168 mm is used.
- [Hornby R603](https://uk.hornby.com/products/long-straight-r603) and the official [24-pack description](https://uk.hornby.com/products/long-straight-24-pack-bundle-bundleh13) specify 670 mm. This is twice the 335 mm double straight, not four 168 mm singles.
- The manufacturer-authored [Hornby International / Jouef 2017/18 catalogue, printed page 35](https://www.monsieurvapeur.fr/h_hob/jouef/2018_jouef_catalogue.pdf) lists R8261 as R572 / 22.5 degrees and R8262 as R572 / 45 degrees, alongside R610 / 38 mm and R603 / 670 mm. This primary manufacturer publication is hosted by a retailer. The [R8261 product page](https://uk.hornby.com/products/curve-4th-radius-r8261) uses inconsistent 235 mm length/radius wording; that field is not used as the planning radius. The [R8262 product page](https://uk.hornby.com/products/double-curve-4th-radius-r8262) identifies the corresponding double curve.

The four additions preserve nominal physical millimetres. The international catalogue also serves H0 products sharing the same physical sectional pieces; its model scale is not used to rescale the OO catalogue or fitting solver. No unsupported short-straight length was invented.

## Sources and decisions

- [Hornby Single Straight](https://uk.hornby.com/products/straight-track-r600) and [Double Straight](https://uk.hornby.com/products/double-straight-r601) provide the straight basis.
- The manufacturer's [first-radius single](https://uk.hornby.com/products/curve-1st-radius-r604), [first-radius double](https://uk.hornby.com/products/double-curve-1st-radius-r605), [second-radius single](https://uk.hornby.com/products/curve-2nd-radius-r606), [second-radius double](https://uk.hornby.com/products/double-curve-2nd-radius-r607), [third-radius single](https://uk.hornby.com/products/curve-3rd-radius-r608) and [third-radius double](https://uk.hornby.com/products/double-curve-3rd-radius-r609) pages identify the corresponding curve family.
- [Left Hand Point](https://uk.hornby.com/products/left-hand-point-r8072) explicitly gives 168 mm, R438 and 22.5 degrees; [Right Hand Point](https://uk.hornby.com/products/right-hand-point-r8073) is its other hand.
- [Left Hand Express Point](https://uk.hornby.com/products/left-hand-express-point-r8077) gives a 245 mm route, R852 and 11.25 degrees; [Right Hand Express Point](https://uk.hornby.com/products/right-hand-express-point-r8078) is its other hand. The product page's physical bounding-length field differs from the stated track route length; the model uses the route length.
- [Raily's authored Hornby geometry database](https://www.enigon.com/raily/modules/en/ho_hornby.html) independently exposes the planning paths: the older standard equivalents have a circular branch; the older express equivalents have a R852 arc followed by a tangent to the 245 mm longitudinal heel. The game derives that tangent analytically, rather than copying the SVG's rounded coordinates.
- [The supplied Trackplanner reference](https://trackplanner.io/en/track-systems/hornby-standard) confirms the regular straight/curve family and turnout exit angles. Its 858.6 mm large-radius plain curve entry differs from the manufacturer's 852 mm express radius. It also leaves turnout dimensions incomplete. This implementation uses the manufacturer's express radius, and does not claim interchangeability with that 858.6 mm curve.

Published dimensions have finite source accuracy. Double storage preserves the authored numbers and their calculations; it does not turn nominal catalogue measurements into physical metrology. The model never silently stretches a piece to make a connection. See [turnout compatibility](turnouts.md) for exact substitution examples and the remaining nominal-dimension differences.

## Extending the mapping

Add documentation rows or a separate manufacturer table for future PECO or other counterparts, with source, dimensions and an explicit exact/approximate mapping. Matching rail gauge alone does not establish matching footprint. Parts with different planning geometry need separate stable generic definition IDs; manufacturer names and product codes must stay out of runtime/editor source. Geometry profile versions and saved dimensions protect existing layouts from catalogue changes. Gauge and scale remain independent of supplier and track geometry.

## Physical fitting update — 8 November 2026

Nominal authored dimensions above remain unchanged. Explicit longitudinal joint fitting accommodates feasible small loop mismatches without stretching track geometry. Current play-testing defaults are 1 mm per eligible joint and 10 mm total per connected circuit. Version 5 introduced joint allowances and fitting profiles; version 9 added double-precision track elevation. Later schema versions preserve both. See [physical track fitting](track-fitting.md) for bounds, profile assignment, analytic traversal, persistence and verification.

## Level crossings

Track Accessories contains traditional gated and modern barrier variants for single and double track. The single uses the [Hornby R645 footprint](https://uk.hornby.com/products/level-crossing-single-track-r645-1), 168 × 95 mm. The double uses the [Hornby R636 footprint](https://uk.hornby.com/products/level-crossing-double-track-r636), 168 × 134 mm. The simulator uses 67 mm track centres for the double, matching the difference between Hornby's [438 mm second radius](https://uk.hornby.com/products/curve-2nd-radius-r606) and [505 mm third radius](https://uk.hornby.com/products/curve-3rd-radius-r608).

All four variants place the road base and its 168 mm rails together. The black base covers 156 mm of the track length and carries a marked two-lane road. The single has two connection ends and the double has four. Each line retains its own topology and electrical circuit. Select the crossing and press **U** to operate the gates or barriers. The modern warning lights are decorative.
