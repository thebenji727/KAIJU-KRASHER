Here's the updated `README.md` you can copy-paste:

```markdown
# KAIJU KRASHER!

**A growing rampage simulator in VR**

You hatch as a small kaiju in a dense, procedurally generated cartoon city. Smash cars, bite props, and tear through buildings to grow. Each stage makes you larger, changes how you move, and unlocks new ways to unmake the skyline. By the end of a run you stand where you once hid, peeling roofs off towers with both hands.

This is a CIST 1423 (Virtual Reality Programming and Technology) project built with Unity, C#, and the XR Interaction Toolkit. It targets Meta Quest 2 and HTC Vive Pro 2.

> **Current state:** The city generates correctly and the project runs. Core systems (procedural city generation, stage-based growth, XR setup, and destructibles) are in place. **Player locomotion is currently broken** — the player cannot move around in either VR or desktop mode in the current build. Growth and city generation still function. Full destruction polish, ability branches, AI crowds, and locomotion fixes are still in progress. Treat this as a working prototype with known issues rather than a finished game.

## Scenes

| Scene | Description |
|-------|-------------|
| **SampleScene** | Main VR scene. Procedural city + kaiju growth + XR Origin. Open this to play. |

Always start with `Assets/Scenes/SampleScene.unity`.

## Requirements

- **Unity 2022.3 LTS** (tested on 2022.3.62f3). Open the project with a matching or compatible LTS editor.
- SteamVR (for Vive / Index / other SteamVR headsets) **or** OpenXR + Meta Quest Link / Air Link (for Quest).
- XR Interaction Toolkit (pulled automatically via the Package Manager).
- Windows recommended for SteamVR. Quest builds require the Android build support module.

## Getting Started

### Option 1: Run the Pre-Built Executable (Fastest)

A build is included:

```
KAIJU-KRASHER\Krash!\Kaiju Krasher\ProjectBuild\Kaiju Krasher.exe
```

1. Navigate to the `ProjectBuild` folder inside the project.
2. Run `Kaiju Krasher.exe`.
3. The city should generate. **Note:** Player movement is currently non-functional in this build (see Known Issues below).

### Option 2: Open the Unity Project

1. **Clone or download the repository**
   ```bash
   git clone https://github.com/thebenji727/KAIJU-KRASHER.git
   ```
   Or download the ZIP from the GitHub page and extract it.

2. **Open in Unity**
   - Launch Unity Hub.
   - Click **Add** → **Add project from disk**.
   - Select the folder `KAIJU-KRASHER\Krash!\Kaiju Krasher` (the folder that contains `Assets`, `Packages`, and `ProjectSettings`).
   - Choose Unity **2022.3 LTS**. Unity will import packages on first open (this can take several minutes).

3. **Open the scene**
   - In the Project window go to `Assets/Scenes/SampleScene`.
   - Double-click to open it.

4. **Run**
   - Press Play. The city will generate.
   - **Known issue:** The player cannot currently move (see below).

## Known Issues

- **Player cannot move.** Locomotion (both XR continuous/snap/teleport and desktop WASD) is non-functional in the current build. The city generates and growth systems exist, but the player remains stationary. This is under active investigation (see `KaijuLocomotionManager`, `VRLocomotionSetup`, and `DesktopLocomotion` in `Assets/Scripts/`).

## Controls (Intended)

- **VR:** Move / turn with the XR locomotion providers (configured per growth stage). Grab with XR Grab Interactables. Destroy objects by colliding with them to gain growth.
- **Desktop:** WASD + mouse (activates automatically when no XR device is present). F1 toggles desktop locomotion.
- Growth stages: Pest → Menace → Titan (scale and locomotion are intended to change on stage-up).

## Project Structure (high level)

- `Assets/Scripts/` — Custom C# (CityGenerator, KaijuGrowth, locomotion managers, destructibles, UI, etc.)
- `Assets/ithappy/Cartoon_City_Free/` — Building, car, and prop prefabs used by the procedural generator
- `Assets/Monster Pack/` — Kaiju / creature models and prefabs
- `Assets/XRI/` and `Assets/XR/` — XR Interaction Toolkit setup
- `Assets/SteamVR/` — SteamVR Unity Plugin (for Vive)
- `ProjectBuild/` — Pre-built Windows executable (`Kaiju Krasher.exe`)

## Third-Party Assets & Packages

The following third-party content is included. Please respect the original licenses.

| Asset / Package | Source | License / Notes |
|-----------------|--------|-----------------|
| **Cartoon City Free** | ithappy (Unity Asset Store) | Standard Unity Asset Store EULA. Free low-poly city pack (buildings, cars, roads, props). |
| **Monster Pack** | Included under `Assets/Monster Pack` | Check the `ReadMe.rtf` inside the folder for author and license details. Used for kaiju models. |
| **SteamVR Unity Plugin** | Valve Corporation | BSD-style license (see Valve’s steamvr_unity_plugin repository). Required for Vive / SteamVR headsets. |
| **XR Interaction Toolkit** | Unity Technologies | Unity package (Apache 2.0 / Unity terms). |
| **OpenXR, Oculus, AR Foundation, TextMesh Pro, etc.** | Unity Technologies | Standard Unity package licenses. |

Custom scripts and project-specific code are released under the MIT License (see `LICENSE` in the repository root). Third-party assets remain under their original licenses and are not relicensed by this project.

## Building

- **Windows / SteamVR:** File → Build Settings → PC, Mac & Linux Standalone → Build. Output is currently placed in `ProjectBuild/`.
- **Quest:** Switch platform to Android, ensure OpenXR or Oculus is active in XR Plug-in Management, then Build. Test with Quest Link first.

If you encounter missing references after a fresh clone, open the Package Manager and resolve any packages, then reimport the ithappy and Monster Pack folders if needed.

## License

Custom code: **MIT License** (Copyright 2026 thebenji727).  
See the `LICENSE` file for the full text.

Third-party assets are used under their respective licenses as noted above.

---

*KAIJU KRASHER! — become the skyline.*
```
