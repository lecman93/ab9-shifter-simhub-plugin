# AB9 Active Shifter – Stable 0.5 (source preview)

Based on the user's supplied 0.3 source and the 0.4 iteration. Source-only preview; no DLL is included.

## Sequential feel

- The `Sequential (stiff, short)` shipped preset now uses 100% entry resistance, 100% shift-click strength, 28% in-gear hold, 100% end-stop force, and 0% base inertia.
- The sequential spring curve is no longer linear. It has a smooth, stronger early/mid-stroke slope while remaining zero at neutral and reaching the configured maximum at the firing threshold. This is intended to make the lever feel more mechanically loaded and give it more useful restoring force before it reaches the centre.
- The shift click is now an 18 ms pulse with a short 3 ms full-strength peak and a fast tail, rather than a 25 ms linear fade. This is intended to feel like a short mechanical engagement rather than a soft buzz.
- Existing user profiles are not overwritten. The new shipped preset values apply when selecting/resetting to that preset; the spring curve and pulse envelope apply to sequential mode generally.

## Stability and localization

- Retains the 0.4 per-axis lateral wall damping and combined X/Y vector limiter. The vector limiter scales both force components together so the combined constant-force vector does not exceed `ForceMax`.
- Geometry and Feel dialog windows now invoke the same language translation pass as the main settings page. The translator now handles `SHSection.Title` properties as well as text, slider titles, content, headers and tooltips.
- The French dictionary has been substantially expanded across Geometry and Feel. Some generated labels or strings added by future upstream changes may still require dictionary entries.
- Existing Stream Deck actions and dashboard profile properties are retained unchanged.

## Validation / safety

- Static checks only: XAML XML parsing, dictionary duplicate-key check, and source structure checks. No .NET/MSBuild toolchain is available here, so the C# project and tests were not compiled or run.
- This is not a certified stable build and no DLL is included. Compile on Windows using the same build command that succeeded for 0.3.
- Test the sequential preset at low overall gain first. Keep Base inertia at 0%; if return still feels sluggish, reduce onboard Base damper gradually (for example, test 20% before changing other forces). Do not increase force if the lever oscillates, kicks or moves by itself. Stop immediately and use the physical emergency stop if behaviour is unexpected.
- The non-linear return-support curve and sharper pulse are experimental and require validation on the user's AB9 hardware.
