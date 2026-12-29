# Preview 0.31.1 — ACR profile coverage and shifter refinements

## H-pattern

- Enabled a 25% home-column return in shipped H presets. It is composed only in the Neutral state;
  it is not allowed to leak into a partially entered or engaged gear.
- Changed `PatternDefault` to guard the reverse slot's fore/aft entry on every H pattern that
  has R. Existing profiles left on PatternDefault therefore move off the lateral gap; 6th/7th
  remain selectable without a sideways lockout. Explicit gap placement remains available.
- The 5+R, 7+R and 4+R presets explicitly use the same reverse-slot entry guard.
- Added a forward-speed interlock with hysteresis: arm at 20 km/h in a forward gear, retain the
  latch through the neutral transition while still above 15 km/h, and release below 15 km/h or
  immediately in reverse. Missing/stale telemetry fails open.
- Updated the English/French placement label and hid the gap-width control for slot guards.
- Kept the compact 5+R sport layout at 40% column spacing and 468-count free corridor. Its lateral
  pin force is reduced to 55% because geometry limits the slot-wall face to 2590 counts; this
  matches the standard 80% / 3816-count wall gradient and leaves headroom for velocity damping.
  The 3816-count configured ramp remains unchanged for the neutral tunnel wall.

## Sequential

- Extended the click transient from 18 ms / 3 ms peak to 28 ms / 6 ms peak. Peak percentage,
  spring curve, throw, end stop, and telemetry effects are unchanged.

## Regression coverage

- Added unit tests for speed hysteresis, reverse/neutral/stale telemetry fail-open behaviour,
  strict neutral-only home spring, and enabling/disabling a reverse-slot toll.
- Added a profile regression for the compact 5+R wall-gradient calculation.

## Validation status

- Source and test changes are included. On Windows, run:

  ```powershell
  dotnet build AB9ActiveShifter.sln -c Release -p:UseSimHubStubs=true
  dotnet test tests/AB9ActiveShifter.Tests
  ```

- This environment has no .NET SDK, MSBuild, `csc`, or `mcs`; compilation and the full test suite
  have **not** been run here. Run the Windows build and tests before deploying to SimHub.
- No hardware feel test has been performed. Start with low overall gain and keep the AB9 power
  switch accessible during first testing.
- The supplied source archive did not contain an `AB9 Overlay` project; this preview changes only
  the main plugin and its tests, and does not replace or rebuild a separately installed overlay DLL.


## ACR profile coverage correction

- Added a dedicated 6+R preset. It uses the H6R map (six forward gears plus reverse, with
  the 7th position absent), the same neutral-only home spring and reverse-slot lockout as
  5+R, and a 60% four-column width. That gives the same column pitch as the compact 5+R
  sport profile at 40% width (two gaps versus three), without guessing a new force scale.
- Removed the obsolete Sequential V2 name from the reserved preset-name list as well as
  keeping it absent from the shipped preset collection.
