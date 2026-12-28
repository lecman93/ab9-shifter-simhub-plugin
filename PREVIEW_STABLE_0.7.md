# AB9 Active Shifter – Stable 0.7 (source preview)

Based on the user's Stable 0.6 source archive. Source-only preview; no compiled DLL is included.

## H4R classic rally pattern

- Adds a dedicated `H4R` H-pattern option without changing the numeric values of existing pattern enums or saved profiles.
- Default layout: 1/2 in the left column, 3/4 in the centre column, reverse in the outer rear slot. The outer forward slot is intentionally empty.
- Uses the shared reverse output button 8 and forward gear buttons 1–4, so game bindings remain consistent with the other H patterns.
- Existing mirror-columns and mirror-slots controls can move the reverse location to suit a different classic gearbox.
- Adds a shipped `(Preset) 4+R classic rally` profile, based on the established H-gate tune with the three-column pattern narrowed to 60%.
- Default lockout remains off for this pattern. The existing per-slot lockout can be assigned to reverse (gear 8) if the user's car has a reverse detent/lift collar.

## Compatibility

- Existing profile enum values are preserved; `H4R` is appended as value 7.
- Existing 7+R, 6+R, 5+R, truck, sequential, PRND and handbrake patterns are not remapped.
- Stream Deck actions and Motion integration are untouched.

## Validation / safety

- XAML XML parsing passed. Focused geometry/output regression tests were added and all-pattern geometry/edge-wall/lockout test sets include H4R.
- The C# solution and tests were **not compiled or executed here** because this environment has no .NET SDK or MSBuild.
- Project version prefix is bumped to `0.27.0`.
- Build on Windows from the repository root: `dotnet build AB9ActiveShifter.sln -c Release -p:UseSimHubStubs=true`. Then run `dotnet test tests/AB9ActiveShifter.Tests`.
- Test first at low overall gain. Confirm all five active slots (1–4 and R), the intentionally empty slot, and reverse output before driving.
