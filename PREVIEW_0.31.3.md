# Preview 0.31.3 — Assign vehicle profiles from the Garage

## Scope

The Garage now allows a detected/recent vehicle to be associated with any existing shifter profile without waiting to enter a race or stage.

- The selected vehicle's profile can be changed directly from its Garage details panel.
- The association is saved in the existing profile vehicle-ID mapping, so the existing automatic profile switch uses it the next time SimHub reports that vehicle.
- If the selected vehicle is currently reported by the game, the new profile is applied immediately to the live shifter.
- If it is not the current vehicle, only the association is changed; the active shifter is not disturbed.
- Assigning a vehicle removes duplicate claims from other profiles, ensuring one deterministic profile owns that vehicle ID.
- Existing per-vehicle tuning remains keyed by game, vehicle ID and profile name. Switching a vehicle's associated profile therefore does not overwrite its tune for another profile.
- The current vehicle cannot be switched from the Garage while the base is busy or unavailable; the assignment control is disabled in that state.

## Validation

Added `ProfileStore` tests for moving a vehicle mapping to exactly one profile and rejecting unknown profiles/empty vehicle IDs. XAML and project XML were parsed successfully in the authoring environment.

Build and test on Windows with the .NET SDK:

```powershell
dotnet build AB9ActiveShifter.sln -c Release -p:UseSimHubStubs=true
dotnet test tests/AB9ActiveShifter.Tests
```

This source preview has not been compiled in the current environment because the .NET SDK/MSBuild is unavailable here.
