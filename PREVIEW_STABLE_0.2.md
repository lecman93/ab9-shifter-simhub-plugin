# AB9 Active Shifter – Stable Preview 0.2 (source)

This is a source-only experimental fork. The upstream project files are retained; changes are limited to the following:

## Changes

- **Loaded-wall motion brake:** `ForceComposer.WallMotionDamping` adds a smooth velocity-opposing term only when a wall force is present. It is zero at or below 4,000 counts/s, ramps linearly to a maximum of 18% of the current wall force at 18,000 counts/s, and does not reduce static force while the lever is held still. It complements the existing Yield and wall-friction stages.
- **Compact 5+R sport preset:** raises `WallYieldPct` from the inherited 10% to 25% and `WallFrictionPct` from 5% to 12%. The pattern geometry and width values are not rewritten.
- **Sequential preset:** raises `DetentResistPct` 60→80%, `SeqClickPct` 71→85%, and `DetentHoldPct` 35→45%.
- **Language selector:** adds English/French UI selection and an initial translation dictionary for common controls and settings. English remains the source language; language choice is kept for the current plugin process only.

## Important limitations

- This archive has **not** been compiled or run in SimHub. The build host used to prepare it has no .NET Framework/MSBuild toolchain. Treat it as source for review/build, not as an installable DLL.
- The first translation pass covers common labels, tabs, profile/output controls and the principal tuning controls. Some advanced descriptions, tooltips, dynamically generated status text and less common settings remain English. It is not yet a complete localization.
- The wall-motion brake is an experimental control-loop change. It has not been validated on the user's AB9 hardware. Start with low overall gain, keep the physical emergency stop accessible, and stop immediately if the lever oscillates or behaves unexpectedly.
- Existing saved profiles are not overwritten. New preset values apply when a preset is newly created/reset; a previously saved user profile keeps its saved values.

## Suggested first validation

1. Build with the repository's documented SimHub stub build on Windows.
2. Confirm the plugin loads before enabling force output.
3. Set a low overall gain and test H-pattern movement away from walls.
4. Test the neutral-to-first virtual wall with the compact 5+R sport preset and the user's narrow-width value. Do not lean hard against the actuator.
5. Test sequential shifts separately at low gain; reduce the sequential resistance if the stroke becomes difficult to complete.
6. Switch English/French and verify labels; report any untranslated screens or strings.
