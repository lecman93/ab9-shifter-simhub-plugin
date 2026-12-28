# Stream Deck / Dashboard integration

Dashboard properties:
- `ActiveProfileName`: current profile name
- `ActiveProfileDisplay` and `ProfileName`: aliases returning the same current profile name

To show the name in-game, add a Text/Label element to the SimHub dashboard used by the game and bind its text to the custom property `AB9ShifterPlugin.ActiveProfileName` (or choose one of the aliases in the property picker). The plugin exposes the value; it cannot inject a new element into an existing user dashboard automatically.
- `ActiveProfileIndex`: 1-based position in the profile list (0 if unresolved)
- `ActiveProfileCount`: number of stored profiles
- `ShifterEnabled`: current session enable state
- `ActivePattern`: current gate pattern enum name

Actions:
- `EnableShifter`: enable FFB, idempotent
- `DisableShifter`: disable FFB, idempotent
- `RefreshShifter`: refresh native AB9 mode when in native operating mode; otherwise automatic reconnect remains responsible
- `SelectProfile`: pass the exact profile name as the action argument
- `NextProfile`, `PreviousProfile`, `ToggleShifterFFB`: existing actions

Suggested Stream Deck multi-actions:

Flight Sim start: DisableShifter -> launch MOZA Cockpit -> launch flight sim.
Flight Sim stop: close flight sim -> close MOZA Cockpit -> EnableShifter -> RefreshShifter.
Car sim start: EnableShifter -> RefreshShifter -> SelectProfile (optional).

The plugin intentionally does not launch/close applications. Stream Deck owns that orchestration.


## Dashboard profile label (including dashboards used alongside Motion)

The plugin publishes `AB9ShifterPlugin.DashboardProfileName` as a read-only SimHub string property. Bind a dashboard text element to this property to show the active AB9 shifter profile. The existing `ActiveProfileName`, `ActiveProfileDisplay`, and `ProfileName` aliases remain available for existing dashboards.

This is intentionally independent of SimHub Motion: it does not read or write Motion's selected profile, change Motion settings, or call undocumented Motion internals. Motion's profile label continues to represent the motion platform profile; the AB9 label represents the shifter profile.
