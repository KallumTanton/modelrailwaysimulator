# Layout templates

Open **Room > Templates**. Select one of the six entries to load it, or use Close/Escape to return. The Stock tab also has a shortcut to this modal.

Loading replaces the current layout as one undoable transaction. The board is enlarged to the template minimum only when necessary; it is never reduced automatically. Ctrl+Z restores the previous tracks, stock, couplings, ramps, controller state and board dimensions. Ctrl+Y restores the loaded template. New template controllers start Off at zero throttle. Unfinished placement is cancelled before opening the modal.

Trains pause while the modal is open. Workshop keyboard commands, camera movement, selection and background buttons are blocked; the modal itself remains interactive. Closing it resumes the existing train state. The window is built using the existing uGUI/TMP components without new packages.

| Template | Minimum board (mm) | Contents and purpose |
| --- | --- | --- |
| Starter Circle | 1000 × 1100 | Original eight-piece second-radius circle, locomotive and controller. |
| Shunting Oval | 1700 × 1100 | Original closed oval, locomotive, open wagon, covered van and lowered uncoupling ramp under the first coupling. |
| Turnout Junction | 1000 × 1100 | Original small RH turnout demonstration: approach, through and branch legs, coupled train and controller. |
| Loop with One Siding | 1100 × 1100 | Second-radius circle with one Small RH Turnout replacing a curve, a straight siding, lowered ramp and coupled train. |
| Loop with Two Sidings | 1100 × 1100 | Mirrored circle with two Small LH Turnouts replacing opposite curves, two straight sidings and ramps, plus a coupled train. |
| Express Oval with Sidings | 1700 × 1200 | Oval with Large RH and Large LH Turnouts on opposite straights, two sidings and ramps, plus a coupled train. |

All six fit the normal 1800 × 1200 mm board. All point ports are physically connected, including inactive heels. Stock begins clear of the points so they can be switched immediately. Sidings use one 335 mm Double Straight each. Extra loops use the exact double-precision catalogue paths; no synthetic filler pieces, forced joins or rounded placement poses are needed.

For the small-turnout circle templates, **Branch** preserves the running circle and **Through** leads into a siding. For the large-turnout oval, **Through** preserves the oval and **Branch** leads into a siding. Approach the common toe to enter a siding; approaching a closed heel stops the train. Select a turnout and use U before stock reaches it. The full vehicle/coupler footprint must clear before switching again. Select a ramp and use U to test tension-lock uncoupling; ramps start lowered to keep the initial train intact.

Definitions and descriptions live in `Core/LayoutTemplates.cs`. Builders return a complete validated `LayoutSession`, independently of Unity rendering. The simulator constructs the new session before replacing existing work and records the replacement through the normal layout history. The three original demo entry methods delegate to the same builders and retain their empty-board guard for existing callers; the modal provides the explicit undoable replacement workflow.

## Verification

Run **Railway > Verify layout templates**, or `ModelRailway.Editor.TemplateVerification.RunAll()` through the Unity CLI. Its 610 assertions verify advertised board bounds, exact reciprocal joins, all turnout ports, clear initial occupancy, both loop traversal directions, a complete running lap with constrained coupled stock, selected siding access and DC, ramp placement, bit-exact save/load, undersized-board rejection and template/board history restoration. See [validation](validation.md) for the current combined suite total.

Live Editor checks on 4 November 2026 confirmed:

- The Room Templates button opens the modal; all six template buttons are enabled while background controls are disabled.
- Selecting an entry loads the layout and closes the modal.
- A powered train's entire serialized state stayed unchanged across 2,691 advancing frames while the modal was open, including queued Delete/U/D input.
- Escape closes the modal and restores normal controls.
- Replacing a populated layout and undoing restores its serialized state exactly.
- Loading the express template from an empty 300 × 300 mm board grows it to 1700 × 1200 mm; Undo restores the exact smaller-board session and Redo restores the complete template.
- Current console errors and warnings were both zero. The modal and express oval captures were inspected at `Artifacts/templates-modal.png` and `Artifacts/template-express-oval.png` (ignored by Git).
