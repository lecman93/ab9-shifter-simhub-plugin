# Preview 0.31.4 — Garage assignment fix and 4+R Sport

## Changes

- Fixed the Garage profile ComboBox being cleared during the 200 ms status poll. The list is now rebuilt only when the selected vehicle or available profile list changes, and a pending selection is preserved across ordinary refreshes.
- Kept the H4R gate as its own pattern (four forward gears plus reverse). The pattern selector label is simplified to **H pattern, 4 gears + R**.
- Added `(Preset) 4+R (narrow, short throw, stiff, sport)`, cloned from the existing 5+R Sport tune with only `Pattern` changed to `H4R`. This retains the 40% width, lateral pin scaling, wall-yield/friction settings and release depth. The existing classic-rally 4+R preset remains unchanged.
- Added a default-profile test asserting that the new 4+R Sport preset matches the 5+R Sport tuning property-for-property except for the gate pattern.

## Validation

The Garage ComboBox refresh path and H4R preset construction were inspected and updated. Build and tests still need to be run on Windows with the .NET SDK:

```powershell
dotnet build AB9ActiveShifter.sln -c Release -p:UseSimHubStubs=true
dotnet test tests/AB9ActiveShifter.Tests
```

This source preview has not been compiled in the current environment.
