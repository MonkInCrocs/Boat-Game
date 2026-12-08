# Boat Game — 3D Sailing Simulator (Unity URP)

A 3D sailing game built in Unity (Universal Render Pipeline) featuring three playable sailboat classes imported from Blender, Gerstner-style wave buoyancy, tidal currents, dynamic wind gusts, telltales, floating obstacles, five selectable navigation courses, hull health & scoring, a pause menu, and a nautical HUD with a compass and minimap.

---

## Screenshots

### Gameplay & Ocean View
![Gameplay Chase View](docs/screenshots/camera_chase.png)

### Sailboat Rig & Waterline Multi-Angle View
![Sailboat Multi-Angle View](docs/screenshots/sailboat_multiangle.png)

---

## Playable Boat Classes

Choose your boat before selecting a course in the start menu:

| Boat Class | Specs | Physics Class |
| :--- | :--- | :--- |
| **1. J/24 Keelboat** | `7.4 m • 1,400 kg` | `SailboatPhysics` — Steady keelboat with high stability |
| **2. 470 Olympic Dinghy** | `4.7 m • 380 kg` | `Dinghy470Physics` — Lightweight & nimble with surface-clamped wave riding |
| **3. Class40 Offshore Racer** | `12.2 m • 4,500 kg` | `Class40Physics` — Twin-rudder ocean racer with high sail power & speed |

---

## Features

- **Dynamic Wind & Sail Physics**
  - True wind with Perlin-noise gusts, lulls, direction shifts, and spatial wind streaks (`WindSystem`).
  - Apparent wind ($\vec{W}_{\text{app}} = \vec{W}_{\text{true}} - \vec{V}_{\text{boat}}$) driving auto-trimmed boom swing, tacking, gybing, heeling, and keel lateral resistance.
  - Animated `Rudder_Tiller`, twin rudders (`Rudder_Port` / `Rudder_Stbd` on Class40), and `Boom_Mainsail` (`SailboatRigController`).
  - Animated port (red), starboard (green), and masthead (yellow) telltale ribbons streaming in the apparent wind (`SailTelltales`).
- **Ocean Waves, Tide, Water Mask & Boundary**
  - Matched CPU/GPU 3-octave wave heightfield (`WaterSimulation` + `URP_SailingWater.shader`) with procedural noise ripples and Fresnel sky reflection.
  - **Hull Interior Water Mask**: Discards water fragments inside the active boat's tapered hull footprint to prevent cockpit clipping.
  - Sinusoidal flood/ebb tidal currents with spatial eddies (`TideCurrentSystem`).
  - `2000 m × 2000 m` open-sea arena with 16 boundary buoys at `R = 950 m` and soft restoring current.
- **5 Selectable Courses & Floating Obstacles**
  - **Courses** (`SailingCourseManager`): *Harbor Triangle* (6 marks), *Windward Sprint* (5 marks), *Archipelago Slalom* (7 marks), *Outer Sea Marathon* (6 marks), and *Crosswind Gauntlet* (6 marks).
  - **Floating Obstacles** (`FloatingObstacle`): 8 Blender-imported low-poly logs and weathered oil barrels bobbing on waves across the course.
- **Hull Health, Capsize Flip & Scoring** (`BoatHealthAndScore`)
  - Excess heel (`>= 50°`) drains hull health and points; buoy & obstacle collisions deduct hull HP and score.
  - When hull health reaches `0`, the boat capsizes and flips upside down (`180°`), flashes a red screen tint, and displays the capsize dialogue.
  - Awards points for rounding marks (`+500 pts`), clean fast sailing, and course completion bonuses.
- **Nautical HUD, Pause Menu & Multi-Angle Camera** (`SailingHUD`, `SailboatCamera`)
  - **Right-Side Compass**: Rotating compass rose, true/apparent wind arrows, wind speed (knots), boat speed (SOG/STW), tide readout, throttle bar, and rudder indicator.
  - **Left-Side Minimap**: Arena boundary ring, course legs, mark dots, live boat heading icon, distance/bearing to active mark, and elapsed time.
  - **Top Health & Score Bar**: Hull HP bar, live score, and event notifications.
  - **Pause Menu** (`Esc` / `P` or HUD button): Resume, Restart Course, or Exit to Boat Menu.
  - **4 Camera Modes**: Chase (orbit + zoom), Cockpit, Bow, and Broadside.

---

## Controls

| Action | Keys / Input |
| :--- | :--- |
| **Throttle / Reverse** | `W` / `S` or `Up` / `Down` Arrow |
| **Steer Rudder** | `A` / `D` or `Left` / `Right` Arrow |
| **Cycle Camera Angle** | `C` (or `1` Chase, `2` Cockpit, `3` Bow, `4` Broadside) |
| **Orbit & Zoom (Chase Cam)** | Hold Right/Middle Mouse Button + Scroll Wheel |
| **Pause / Menu** | `Esc` or `P` |
| **Restart Course & Boat** | `R` |

---

## Project Structure

```text
Assets/
├── Materials/
│   ├── Boat470/            # Double-sided 470 materials
│   ├── BoatClass40/        # Double-sided Class40 materials
│   ├── BuoyOrange.mat
│   ├── SailingWater.mat
│   └── WaterPlaneMesh.asset
├── Models/
│   ├── Obstacles/          # 8 Blender log & oil barrel FBXs
│   ├── Sailboat.fbx        # Rigged J/24
│   ├── Sailboat_470.fbx    # Rigged 470
│   └── Sailboat_Class40.fbx# Rigged Class40
├── Prefabs/
│   ├── Obstacles/          # 8 floating obstacle prefabs
│   ├── PlayerSailboat.prefab
│   ├── PlayerSailboat_470.prefab
│   └── PlayerSailboat_Class40.prefab
├── Scenes/
│   └── SampleScene.unity
├── Scripts/
│   ├── Boat/               # SailboatPhysics, Dinghy470Physics, Class40Physics,
│   │                       # SailboatRigController, SailTelltales, BoatHealthAndScore, SailboatCamera
│   ├── Environment/        # WindSystem, TideCurrentSystem, WaterSimulation,
│   │                       # SailingCourseManager, FloatingObstacle
│   └── UI/                 # SailingHUD
└── Shaders/                # URP_SailingWater.shader
docs/
└── screenshots/            # Game screenshots for README
```

---

## Tech Stack

- **Unity** with **Universal Render Pipeline (`17.6.0`)**
- **Unity Input System (`1.20.1`)**
- **Unity uGUI (`2.6.0`)**
