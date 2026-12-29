# Preview 0.31.2 — ACR H-pattern directional engagement

## Scope

This preview targets the three ACR shifter modes the user is prioritising:

- Sequential: retain the existing 28 ms / 6 ms click impulse and the existing return spring.
- 5+R: retain the compact gate, neutral-only lateral home spring, angled slot mouths and reverse-slot lockout.
- 6+R: retain the matching column pitch and the missing seventh slot, with the same reverse-slot lockout.

## H-pattern engagement / disengagement asymmetry

The 5+R and 6+R detent now uses the filtered Y-axis velocity to distinguish travel deeper into a slot from travel back toward neutral:

- On entry, the positive detent face is increased progressively by up to 30%.
- After the over-centre point, the existing pull-in/snick remains unchanged.
- On exit, the negative seated pull/hold is reduced progressively by up to 45%, so the lever can leave the engaged gear with less effort.
- The change fades in above an 800 counts/s intent deadband and reaches full effect over the next 4,200 counts/s.
- At rest, below the intent deadband, during clutch/grind balk, and on other H patterns, the previous static detent curve is unchanged.

This is a directional modification of the slot detent, not an extra spring or a force that pulls the stick along its direction of travel. It cannot create a force at zero velocity and does not change the neutral spring, slot walls, wall attack, wall yield, wall friction, lateral guide, gear-state machine, or reverse-lockout logic.

## Validation

Added regression tests cover entry resistance, reduced exit hold, mirrored reverse-slot behaviour, the zero/low-velocity deadband, unchanged H7R behaviour, and unchanged muted/grinding behaviour.

Build and test on Windows with the .NET SDK:

```powershell
dotnet build AB9ActiveShifter.sln -c Release -p:UseSimHubStubs=true
dotnet test tests/AB9ActiveShifter.Tests
```

This source preview has not been compiled in the current environment because the .NET SDK/MSBuild is unavailable here.
