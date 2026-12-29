# AB9 Active Shifter — SimHub

Community plugin for using the **MOZA AB9** as an active shifter in SimHub. It provides sequential and H-pattern gearbox behaviour, with configurable profiles for different shift-gate layouts.

**Version: 0.31.4**

## Features

- Sequential and H-pattern shifter modes.
- Selectable and persistent tuning profiles.
- Automatic profile selection for vehicles detected by SimHub.
- Vehicle management through the plugin's **Garage** tab.
- Per-vehicle tuning configurations.
- English and French interface.
- Stream Deck commands for shifter and profile management.
- Optional companion overlay, when included in the distribution.

## H-pattern gates

### 4+R Sport — New in 0.31.4

A new **4+R Sport** preset has been added, based on the 5+R Sport tuning.

- H4R layout: gears 1/2 on the left, 3/4 in the centre, reverse on the right.
- Compact Sport gate width and guidance.
- Feel settings adapted to the 4+R layout.
- The classic 4+R preset remains available.

### 5+R Sport

- Compact gate.
- Narrower shift lanes.
- Tuned guidance for sporty driving.
- Different resistance for gear engagement and disengagement.

### 6+R

- Dedicated six-speed plus reverse mapping.
- Matching gate geometry.
- Specific reverse-lockout handling.

## H-pattern behaviour

H-pattern feel combines several distinct elements:

- Lane guidance.
- Progressive gate-wall resistance.
- Damping and rebound absorption.
- Lateral centring while in neutral, where enabled by the preset.
- Different engagement and disengagement resistance on Sport gates.
- Reverse-lockout logic based on speed and direction, where enabled by the preset.

The reverse lockout is intended to prevent accidental reverse selection while moving forward.

Configured thresholds:
- Activation above 20 km/h.
- Release below 15 km/h.
- Also released while reversing.

Missing or stale telemetry must not keep the lockout engaged.

## Sequential shifter

The stable version retains the standard sequential mode.

**Sequential V2 has been removed** and is no longer included in this version's presets.

The shift impulse has been adjusted to make the mechanical click more noticeable during gameplay, without intentionally changing the base travel or spring.

Sequential tuning remains independent from H-pattern changes.

## Garage — Assigning profiles to vehicles

The **Garage** tab lets you assign a profile to a vehicle that has already been detected by SimHub.

1. Open the Garage tab.
2. Select a vehicle.
3. Choose the desired profile.
4. Click **Assign Profile**.

Two situations are supported:

- **Currently loaded vehicle:** the profile is assigned and applied immediately, provided the plugin is available.
- **Previously detected but not currently loaded vehicle:** the association is saved and the profile will be applied the next time that vehicle is detected.

A vehicle should only be associated with one profile. Assigning it to another profile moves it from its previous association.

Per-vehicle custom tuning remains managed separately.

### Garage fix — 0.31.4

Fixed an issue that prevented profile assignment from the Garage.

The profile list was being rebuilt during every periodic UI refresh, which could clear the selected profile before it was saved.

Changes:
- The profile list is rebuilt only when the available profiles change.
- The selected profile is preserved during periodic refreshes.
- The Assign Profile button can be enabled after selecting a profile.
- The Garage view is refreshed after the assignment.

**Limitation:** a vehicle must have been detected by SimHub at least once to appear in the Garage.

## Change log

### Version 0.31.4

- Added the **4+R Sport** preset, based on 5+R Sport tuning with an H4R gear mapping.
- Kept the classic 4+R preset.
- Fixed Garage profile selection.
- Preserved the selected profile during periodic refreshes.
- Refresh the Garage after assigning a profile.

### Version 0.31.3

- Added manual vehicle-to-profile assignment from the Garage.
- Immediately applies the profile when the selected vehicle is currently loaded and the plugin is available.
- Saves the association for the next detection when the vehicle is not currently loaded.
- Moves a vehicle from its previous profile when assigning it to another one.

### Version 0.31.2

- Tuned the sequential shift click to make it more noticeable in-game.
- Improved the 5+R Sport and 6+R presets.
- Added directional response on Sport gates: firmer engagement and easier disengagement.
- Adjusted reverse-lockout behaviour.
- Corrected lockout placement so it does not interfere with higher gears supported by the selected mapping.
- Removed Sequential V2 from presets and reserved names.

## Installation

### Manual installation

1. Close SimHub.
2. Back up the currently installed DLL.
3. Copy `AB9ActiveShifter.dll` into the SimHub installation folder, usually:

   `C:\Program Files (x86)\SimHub\`

4. Restart SimHub.
5. Enable **AB9 Active Shifter** in SimHub if required.

If a companion overlay DLL is included, installing it is optional.

### PowerShell installer

If the repository contains `install.ps1`:

1. Close SimHub.
2. Open PowerShell in the repository folder.
3. Run:

   `.\install.ps1`

4. Follow the prompts. The installer may offer to install the companion overlay if it is present.

## Building from source

Requirements:
- Windows.
- A .NET SDK compatible with the solution.
- SimHub installed for integration testing.

From the repository root:

```powershell
dotnet build AB9ActiveShifter.sln -c Release -p:UseSimHubStubs=true
dotnet test tests/AB9ActiveShifter.Tests
```

Building with `UseSimHubStubs=true` does not replace real testing inside SimHub with the AB9 hardware.

## Notes and troubleshooting

- Close SimHub before replacing the DLL.
- Keep a backup of the previous DLL so you can roll back.
- If a vehicle does not appear in the Garage, first check that SimHub has detected it.
- If a profile switch is refused for the currently loaded vehicle, check that the plugin is not busy and that the AB9 base is available.
- Test new presets at low force before increasing the output.
- This project does not modify the official SimHub Motion plugin.

## Disclaimer

Unofficial community project. It is not developed, endorsed or supported by MOZA Racing or SimHub. Use at your own risk.# AB9 Active Shifter — Community Fork

[![FR](https://img.shields.io/badge/FR-Fran%C3%A7ais-555555?style=flat)](README.md) [![EN](https://img.shields.io/badge/EN-English-0055A4?style=flat)](README_EN.md)

**A community fork of the AB9 Active Shifter SimHub plugin**, focused on improving mechanical feel, force-feedback stability, per-vehicle configuration, an illustrated Garage and additional gear-gate layouts.

> This is an independent project. It is not affiliated with or officially supported by MOZA, Simagic, SimHub or vJoy.

## Overview

AB9 Active Shifter turns a MOZA AB9 force-feedback base — or another compatible DirectInput FFB device — into a configurable shifter. It can emulate an H-pattern gearbox, a sequential shifter, an automatic PRND selector or an analogue handbrake.

Force feedback generates the gates, detents, resistance, end stops and other sensations felt through the lever. Gear inputs can be sent to a game through **vJoy** or **SimHub Control Mapper**. The upstream project also includes a Linux UDP output mode.

This fork focuses on making the AB9 more convincing for rally and racing use, while making it easier to switch between cars and simulators.

## Changes introduced by this fork

### 1. Sequential shifter feel

The sequential-shifter behaviour has been refined with the goal of getting closer to a real competition sequential shifter. A commercial unit such as the **Simagic Q1S** is used as a feel reference.

The mechanical adjustments are separated so that each part of the sensation can be tuned independently:

- **Resistance before engagement** — effort required before a gear change is registered.
- **Shift click / impulse** — a distinct sensation as the gear change engages.
- **In-gear holding force** — resistance felt after the shift has completed.
- **End stop** — simulated mechanical limit after the shift trigger.
- **Return spring** — force pulling the lever back towards neutral.
- **Inertia** — adjustable mass-like sensation while moving the lever.

A “stiff / short” sequential preset is provided as a starting point, with a pronounced click, firm end stop, adjustable return force and a small amount of inertia to avoid an overly light lever.

**Please note:** matching the feel of a Q1S is a development goal, not a claim that its exact mechanics are reproduced. Feel depends on the mounting, settings, firmware and hardware. Further refinement of gear engagement and sequential behaviour remains planned for future versions.

### 2. Reduced force-feedback runaway and oscillation

The force calculation has been adjusted to reduce oscillations that could occur when pushing the lever hard against a virtual wall or end stop.

The work includes:

- dynamic damping based on lever velocity;
- damping applied while the lever is moving, preserving static force when deliberately holding a wall;
- limiting excessive energy returned during wall impacts and rebounds;
- smoother transitions to prevent end stops from kicking the lever back too aggressively;
- safeguards against unstable reactions during repeated hard inputs.

Dynamic damping is zero below a speed threshold of approximately **4,000 counts/s**. It then increases progressively and is capped within the force engine's limits: up to **25%** on the X axis and **18%** on the Y axis.

The aim is to calm runaway behaviour without simply making the whole shifter feel soft. These protections do not replace sensible gain and force settings.

### 3. French and English interface

The plugin interface is available in:

- **English**
- **French**

Translations cover settings pages, categories, mechanical parameters, profiles and interface commands. English remains the source language for the translation dictionary.

### 4. Per-vehicle profiles and settings

Vehicle-specific configuration has been expanded so that settings do not need to be recreated every time the car changes.

The system separates three levels:

1. **Shifter profile** — gate type and geometry, gears, lockouts and baseline behaviour.
2. **Vehicle settings** — feel and effects that may differ from one car to another.
3. **Global hardware settings** — calibration and cockpit-level settings that should remain consistent.

How it works:

- SimHub detects the game and vehicle from telemetry.
- The plugin keeps a list of recently detected vehicles.
- A shifter profile can be associated with a vehicle.
- If a vehicle-specific configuration exists, its settings are loaded automatically; otherwise, the vehicle inherits the active profile settings.
- Saving vehicle settings is explicit: use the save action when you want to keep the current tuning for that car.
- Resetting a vehicle removes its custom override and restores profile inheritance.
- Unsaved changes are kept temporarily in memory when switching vehicles or profiles, helping prevent accidental loss during a session.

Vehicle-specific tuning does not replace the gate geometry or hardware calibration shared by the profile and cockpit.

### 5. Vehicle Garage with photos

The **Garage** tab lets you browse vehicles detected by SimHub. It includes:

- a list of recently detected vehicles;
- search by vehicle name or game;
- an indicator for the currently driven vehicle;
- an indicator showing whether a vehicle has custom settings;
- a detail view showing its assigned profile and settings state;
- local photo assignment for each vehicle;
- actions to choose or remove a photo;
- save and reset actions for the currently detected vehicle's settings.

Selecting another vehicle in the Garage is for viewing its details; it does not switch the shifter's active configuration. Saving and resetting settings apply to the vehicle currently detected by the game.

#### Photo formats, size and storage

Supported formats: **JPG, JPEG, PNG, BMP and GIF**.

Maximum source-file size: **15 MB**.

There is no mandatory pixel dimension. For a clean result in the vehicle cards, a landscape image around **1200 × 675 pixels (16:9)** is recommended. Images fill their display area, so some cropping may occur depending on the card or detail-view aspect ratio.

Photos are copied into the local plugin data folder rather than merely linked to their original location:

```text
%LOCALAPPDATA%\AB9ActiveShifter\VehicleImages
```

Each photo is associated with the **game + vehicle identity** pair. This avoids collisions when two simulators use the same vehicle name. The stored filename is generated from a fingerprint of that identity.

Photos remain available after SimHub is closed, even if the original image is moved or deleted. Images are not downloaded from the Internet; users select their own local photos.

### 6. Dedicated H-pattern 4+R layout for classic cars

A true **H4R** gate has been added for classic and historic rally cars, such as the Escort Mk1/Mk2 and Alpine A110.

This is a dedicated four-forward-gear plus reverse layout, not a 6+R gate with fifth and sixth gear simply disabled.

Default layout:

- first and second gears in the left column;
- third and fourth gears in the centre column;
- reverse in the outer rear position;
- the remaining outer position is left empty.

Column and slot mirroring options allow the layout to be adapted to cars with a different reverse position.

Default output mapping:

- gears 1–4: buttons 1–4;
- reverse: button 8.

A **4+R classic rally** preset is included.

### 7. SimHub actions and Stream Deck control

The plugin exposes SimHub actions that can be triggered from an Elgato Stream Deck, a wheel button, a shortcut or another automation tool.

| SimHub action | Function |
|---|---|
| `EnableShifter` | Enables shifter force feedback. Idempotent: calling it repeatedly is safe. |
| `DisableShifter` | Disables shifter force feedback. Idempotent: calling it repeatedly is safe. |
| `ToggleShifterFFB` | Toggles the shifter FFB state. |
| `RefreshShifter` | Refreshes native AB9 mode when using native operating mode. In virtual mode, automatic reconnection remains responsible for reconnecting devices. |
| `NextProfile` | Switches to the next profile. |
| `PreviousProfile` | Switches to the previous profile. |
| `SelectProfile` | Selects a profile using its exact name as the action argument. |
| `ReleaseAllGears` | Safety action that releases the gear state, triggers the emergency stop and disables the shifter. |
| `ToggleLockout` | Toggles the configured lockout. |
| `EngageLockout` | Engages the lockout. |
| `ReleaseLockout` | Releases the lockout. |

Because `EnableShifter` and `DisableShifter` set an explicit state, they are safer for automation than relying only on a toggle action.

Example flight-simulator automation:

1. call `DisableShifter`;
2. launch MOZA Cockpit and the flight simulator;
3. close the flight simulator;
4. close MOZA Cockpit;
5. call `EnableShifter`;
6. call `RefreshShifter` if a native AB9 refresh is required.

The plugin remains loaded in SimHub during this sequence. Stream Deck is responsible for launching and closing external applications; the plugin does not do that itself.

#### Dashboard properties

The plugin also publishes read-only SimHub properties that can be used in dashboard elements:

- `AB9ShifterPlugin.ActiveProfileName`
- `AB9ShifterPlugin.ActiveProfileDisplay`
- `AB9ShifterPlugin.ProfileName`
- `AB9ShifterPlugin.DashboardProfileName`
- `AB9ShifterPlugin.ActiveProfileIndex`
- `AB9ShifterPlugin.ActiveProfileCount`
- `AB9ShifterPlugin.ShifterEnabled`
- `AB9ShifterPlugin.ActivePattern`

For example, add a Text/Label element to a SimHub dashboard and bind it to `AB9ShifterPlugin.DashboardProfileName` to display the active AB9 profile. The plugin exposes the property; it does not automatically edit existing dashboards.

These properties are independent of SimHub Motion. The plugin does not read or modify Motion's selected profile, settings or internal code.

### 8. Companion DLL: gearbox profile-change overlay

The repository also includes a **companion DLL for the overlay**, located in the `AB9 Overlay` folder.

This overlay displays **gearbox profile changes**. It provides a visual indication of which gearbox profile is currently selected when the user switches between configurations (for example, H-pattern, sequential, or another configured gate layout).

It is **not** a gear indicator and does not display every individual gear shift. Its purpose is to notify the user when the selected gearbox profile changes.

The overlay DLL is included in this same repository, under `AB9 Overlay`, alongside the main `AB9 Active Shifter` plugin. Build and install it according to the project and instructions provided in that folder.

## Features retained from the upstream project

The fork also retains the main features of the original plugin:

- multiple H-pattern layouts (7+R, 6+R, 5+R and variants), sequential and PRND;
- analogue handbrake with configurable resistance curves and damped return;
- configurable gate width, travel, slot openings, walls, detents and neutral centring;
- gear and zone lockouts;
- telemetry effects such as engine vibration, rev limiter, ABS, traction control, road impacts, clutch and gear rejection;
- clutchless shifting with RPM synchronisation (*float shifting*), subject to available telemetry;
- built-in presets, custom profiles and import/export;
- gear output through vJoy or SimHub Control Mapper;
- native AB9 mode and generic DirectInput FFB mode;
- calibration, diagnostics and trace tools.

## Installation

The main plugin is provided as a **.NET Framework 4.8** DLL. The repository also contains the **AB9 Overlay** companion component, which displays gearbox profile changes (not individual gear selections).

There are two ways to install the components.

### Method 1 — Manual installation

1. Close SimHub.
2. Copy the compiled main plugin DLL:
   ```text
   src\AB9ActiveShifter\bin\Release\AB9ActiveShifter.dll
   ```
3. If you also want the overlay, copy the compiled overlay DLL from the build-output folder of the project located in `AB9 Overlay`.
4. Paste the selected DLL file(s) into the SimHub installation folder, usually:
   ```text
   C:\Program Files (x86)\SimHub\
   ```
5. Restart SimHub.
6. Enable **AB9 Active Shifter** under **Settings → Plugins**, then open the **AB9 Shifter** configuration page.

Installing **AB9 Overlay** is optional: the main plugin works without this companion component.

### Method 2 — Automatic installation (recommended)

The repository provides a PowerShell installer named `install.ps1` in the project root. From that root folder:

1. Run `install.ps1` in PowerShell.
2. The script builds the main plugin using the `Release` configuration.
3. It then asks whether you also want to build and install **AB9 Overlay**:
   - answer `Y` to include the overlay;
   - answer `N` to install only the main plugin.
4. The script closes SimHub if needed, copies the selected DLLs into the SimHub installation folder, and restarts SimHub if it was running (unless an option disables the restart).

The script may request administrator elevation to copy files into the SimHub folder. The `-SkipBuild`, `-NoRestart` and `-SimHubDir` options are available to adjust its behaviour; run `Get-Help .\install.ps1` for the script help.

### After installation

- Make sure **AB9 Active Shifter** is enabled under **Settings → Plugins**.
- Configure the base, choose the gear-output method and test each gear at low force before normal use.
- If the overlay was installed, also check its activation/configuration in SimHub as applicable to the supplied component.

Output dependencies (for example vJoy or SimHub Control Mapper) must be configured for the selected mode. See the repository documentation for detailed setup instructions.

## Build from source

Requirements:
- Windows;
- a .NET SDK compatible with the solution;
- .NET Framework 4.8 reference/developer assemblies;
- SimHub installed when building against the real SimHub assemblies. The supplied stubs can be used to build without a SimHub installation.

Build using the stubs:

```powershell
dotnet build AB9ActiveShifter.sln -c Release -p:UseSimHubStubs=true
```

Run tests:

```powershell
dotnet test tests/AB9ActiveShifter.Tests
```

For a build against a local SimHub installation, set `SimHubDir` as described in the project and build with `UseSimHubStubs=false`.

## Development status

This README describes the **Stable 0.10** working baseline.

Implemented work includes the illustrated Garage, per-vehicle settings, French localisation, the H4R layout and force-feedback oscillation safeguards.

Future work is expected to focus on gear engagement realism and further refinement of the sequential shifter. The comparison with a commercial sequential shifter such as the Simagic Q1S is an ongoing development target, not a claim that the current implementation is mechanically identical.

## Safety

A MOZA AB9 base can produce up to **12 Nm**. Incorrect settings or unexpected behaviour may cause injury or damage hardware.

- Start with low force/gain settings.
- Keep hands and fingers clear of pinch points.
- Test profile changes and automation actions at low force.
- Check end stops, neutral return and lockouts before intensive use.
- Use the emergency stop or disable force feedback if behaviour becomes abnormal.

Use at your own risk. Also read the safety documentation supplied with the upstream project.

## Credits and attribution

This repository is a fork of **[ab9-shifter-simhub-plugin](https://github.com/Gugic/ab9-shifter-simhub-plugin)**. Thanks to the original authors and contributors for their work.

Keep the upstream licence files, notices and attributions. Review `LICENSE` and `NOTICE.md` before redistributing this fork.