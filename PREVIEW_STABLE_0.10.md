# AB9 Active Shifter — Stable 0.10

## Garage vehicle photos

- Add a **Choose photo** action to the selected vehicle in Garage.
- Images are copied into `%LOCALAPPDATA%\AB9ActiveShifter\VehicleImages` and remain available after the source file is moved.
- Each photo is associated with the SimHub game + vehicle identity and persisted in the profile store.
- Vehicle cards and the selected-vehicle detail panel display the assigned image.
- Add **Remove photo** to clear the association and delete the copied image.
- Supported formats: JPG, JPEG, PNG, BMP and GIF; maximum source size 15 MB.
- Vehicles without a photo keep a neutral AB9 Garage placeholder.
- Existing 0.9 settings migrate automatically because the image path is optional.

No changes to force feedback, profile switching, vehicle tuning, Stream Deck commands or Motion integration.

## Validation

Source changes are prepared for .NET Framework 4.8. Build and unit tests must be run on the user's SimHub development environment before installing the DLL.
