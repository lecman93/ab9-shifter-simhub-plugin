# Stable 0.8 — vehicle-specific tuning

## What changed

- SimHub vehicle detection now builds a persistent **recently detected vehicles** list (up to 60 entries), newest first, with the game name alongside the reported car model.
- Vehicle identity is keyed by both the SimHub game name and `DataCorePlugin.GameData.CarModel`, avoiding collisions when two games use the same model string.
- Each detected vehicle uses the active shifter profile as its baseline. A saved vehicle tune overrides only the explicit feel/effects whitelist (overall gain, damping, spring/inertia/friction, detent and sequential feel, telemetry effects, clutch/grind and float-shift settings).
- Gate pattern, geometry, gear mapping, lockout layout, hardware calibration, output-device configuration and session enable/free-stick state remain profile- or rig-level.
- **Save settings for this vehicle** is explicit. Without a saved tune, the car inherits the active profile. **Reset vehicle settings** removes that override and returns to the profile baseline.
- Unsaved per-vehicle feel edits are held as in-session drafts when changing cars or profiles, and the UI indicates when the current car has unsaved changes. Drafts are intentionally not persisted until the save button is pressed.
- The existing profile-to-vehicle auto-switch list remains supported for users who already configured it.

## Important test notes

- Source archive only; not compiled or tested against SimHub in this environment.
- Test first with the AB9 disabled: verify vehicle detection, recent-list persistence after restarting SimHub, profile switching, save/reload of a vehicle tune, reset-to-profile, and the separation between vehicle feel settings and shared gate geometry.
- Then test force output at low gain and verify that changing cars loads the intended tune without arming/disarming the shifter or changing rig calibration.
