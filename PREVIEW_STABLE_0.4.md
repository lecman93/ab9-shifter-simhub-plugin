# AB9 Active Shifter – 0.4 (source preview)

Based on the user's tested 0.3 source archive. Source-only preview; no DLL is included.

## Changes

- Sequential (stiff, short): detent resistance increased from 60% to 70%; shift click increased from 82% to 90%. The stronger restoring slope is intended to make the lever return to neutral more decisively. This is a first tuning step and must be checked at low gain.
- Lateral wall stabilization: the latest supplied trace contains repeated X-axis force-clamp samples at +/-10,000 and lateral speeds above 150,000 counts/s. X now has a dedicated wall-motion brake that ramps from 4,000 to 50,000 counts/s and caps at 25% of the current shaped wall force. Y keeps the previous 4,000-to-18,000 counts/s ramp and 18% cap. This isolates the change to left/right; it does not prove the hardware loop is stable.
- Dashboard property aliases: retains `ActiveProfileName` and adds `ActiveProfileDisplay` and `ProfileName`, all returning the current active profile name. These are SimHub custom properties, not an automatic overlay. Add a Text/Label control to the in-game SimHub dashboard and bind its text to `AB9ShifterPlugin.ActiveProfileName` (or either alias as exposed by the SimHub property picker).
- Localization: expands the English/French dictionary and also translates literal ToolTips. This is broader coverage, but strings not present in the dictionary remain English; this is not yet a certified complete translation. Language remains process-local.

## Retained

- Stream Deck actions and their names are retained: `EnableShifter`, `DisableShifter`, `RefreshShifter`, `SelectProfile`, `NextProfile`, `PreviousProfile`, `ToggleShifterFFB`, and lockout actions.
- Existing properties remain compatible.

## Safety / validation

This is source code, not a compiled or tested DLL. Build on Windows with the same project build procedure used for 0.3. Static checks do not certify compilation or SimHub runtime behavior.

The AB9 is a 12 Nm active device. Test with low overall gain, keep the emergency stop accessible, and stop immediately if the stick oscillates, kicks or moves by itself. Do not lean against the walls to provoke the fault. The X-axis damping is experimental and may need further adjustment from a new trace.
