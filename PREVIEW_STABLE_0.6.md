# AB9 Active Shifter – Stable 0.6 (source preview)

Based on the supplied 0.5 source archive. Source-only preview; no compiled DLL is included.

## Sequential feel

- Adds an independent **Sequential return spring (%)** control. Outward movement continues to use the existing `Resistance entering a gear` setting; the return stroke uses the new spring setting. At rest, the restoring spring is selected so the lever is pulled back toward neutral.
- The default return spring is 72%. This is intentionally a strong starting point, not a final tuning value.
- The `Sequential (stiff, short)` shipped preset now starts with 18% base inertia, giving a modest moving-mass sensation. The existing Base inertia control remains the adjustment point; no second inertia control was added. Existing saved profile values are not overwritten.
- The 18 ms shift click, 3 ms peak, 100% click/end-stop values, and existing combined X/Y force limiter from 0.5 are retained.

## Translation

- Keeps the expanded French translation pass for the Geometry and Feel windows; a static scan of their literal labels, descriptions, headers and tooltips found no untranslated entries. The new return-spring control is translated as well.

## SimHub Motion and dashboards

- Adds `DashboardProfileName` as another read-only AB9 profile-name property for dashboard binding. Existing `ActiveProfileName`, `ActiveProfileDisplay`, and `ProfileName` remain unchanged.
- Motion is deliberately not modified. The official SimHub Motion add-on documentation describes its own motion profiles and controls; it does not publish a supported third-party API for replacing the Motion profile label with an unrelated shifter profile. The AB9 property can be shown as a separate dashboard text field, while Motion continues to display its own active platform profile.

## Validation / safety

- XML validation passed for the WPF settings and project files. A focused regression test was added for independent entry/return force selection.
- The C# solution and tests were **not compiled or executed here** because this environment has no .NET SDK/MSBuild toolchain. Treat this as a source preview until compiled and tested on Windows.
- Compile from the repository root with: `dotnet build AB9ActiveShifter.sln -c Release -p:UseSimHubStubs=true`.
- Test with low overall gain first. Keep a hand near the physical emergency stop. If the lever shakes, kicks, drives to a stop, or does not return predictably, disable the shifter and cut base power if necessary.
