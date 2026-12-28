# AB9 Active Shifter – Stable 0.3 (source preview)

Fork based on the supplied 0.22.0 source and the 0.2 experimental stability/localization work.

## Included

- Retains the experimental wall-motion brake in `ForceComposer`: velocity-opposing force only while a wall force is present, 0 below 4,000 counts/s, ramp to a maximum 18% of the current wall force at 18,000 counts/s. Existing yield/friction stages remain.
- 5+R sport preset: wall yield 25%, wall friction 12%; original geometry and PatternWidthPct are retained.
- Sequential base preset: 80% detent resistance, 85% click, 45% hold. The `Sequential (stiff, short)` variant is strengthened to 60% detent resistance and 82% click (was 45/70).
- English/French language selector and first-pass dictionary. Translation remains partial; language selection is process-local, not persisted.
- Dashboard properties: `ActiveProfileName`, `ActiveProfileIndex` (1-based), `ActiveProfileCount`, `ShifterEnabled`, `ActivePattern`.
- SimHub actions: existing `ToggleShifterFFB`, `NextProfile`, `PreviousProfile`; new idempotent `EnableShifter`, `DisableShifter`; `SelectProfile` (action argument is exact profile name); `RefreshShifter`.

## Action semantics / limitations

- `EnableShifter` and `DisableShifter` are safe to repeat and leave the plugin loaded in SimHub. They change the session FFB enable flag only.
- `RefreshShifter` re-reads native AB9 firmware/input mode when operating in `Ab9Native`. Other virtual FFB and gear-output backends already have automatic reconnect logic; this action logs that automatic reconnect is in charge. It does not forcibly tear down/reopen a DirectInput device.
- `SelectProfile` expects the profile name as its action argument. Profile names containing punctuation/spaces are supported as an exact string.
- These commands are exposed as SimHub plugin actions; Stream Deck can invoke them through SimHub's supported action/hotkey integration. The plugin does not launch/close games or MOZA Cockpit; that orchestration belongs in Stream Deck multi-actions.
- Dashboard values are attached as SimHub properties under the plugin's normal property namespace. They are read-only status properties.

## Build and safety status

Source-only experimental preview. No DLL is included. This environment has no .NET Framework/MSBuild toolchain, so compilation and runtime compatibility are not certified. Build on Windows using the repository's documented stub/SimHub build process before installing.

The anti-oscillation term has not been validated on the user's AB9 hardware. Start at low overall gain, keep the physical emergency stop accessible, do not force the lever against a wall, and stop if oscillation or unexpected force occurs. Existing saved user profiles are not overwritten by changes to shipped defaults.
