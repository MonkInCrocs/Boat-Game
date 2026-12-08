# Boat Game

A 3D sailing game built in Unity (Universal Render Pipeline) featuring three playable sailboat classes imported from Blender, Gerstner-style wave buoyancy, tidal currents, dynamic wind gusts, telltales, floating obstacles, five selectable navigation courses, hull health & scoring, a frosted-glass UI, and WebGL browser support.

---

## Gameplay Video

![Gameplay Preview](docs/media/gameplay.gif)

> Full MP4 video: [gameplay.mp4](docs/media/gameplay.mp4)

---

## UI & Gameplay Screenshots

### Boat Selection Menu (Slanted Cover Cards)
![Boat Selection UI](docs/screenshots/boat_select_ui.png)

### Course Selection Menu (2-Row Minimap Tiles)
![Course Selection UI](docs/screenshots/course_select_ui.png)

### Live Sailing HUD (Compass, Minimap, Health & Obstacles)
![Gameplay HUD](docs/screenshots/gameplay_class40_hud.png)

---

## Playable Boat Classes

Choose your vessel before selecting a course:

| 1. J/24 Keelboat | 2. 470 Olympic Dinghy | 3. Class40 Offshore Racer |
| :---: | :---: | :---: |
| ![J/24 Keelboat](docs/screenshots/boat_j24.png) | ![470 Olympic Dinghy](docs/screenshots/boat_470.png) | ![Class40 Offshore Racer](docs/screenshots/boat_class40.png) |
| `7.4 m • 1,400 kg` (`SailboatPhysics`) | `4.7 m • 380 kg` (`Dinghy470Physics`) | `12.2 m • 4,500 kg` (`Class40Physics`) |

---

## Features

- **Dynamic Wind & Sail Physics**
  - True wind with Perlin-noise gusts, lulls, direction shifts, and spatial wind streaks (`WindSystem`).
  - Apparent wind ($\vec{W}_{\text{app}} = \vec{W}_{\text{true}} - \vec{V}_{\text{boat}}$) driving auto-trimmed boom swing, tacking, gybing, heeling, and keel lateral resistance.
  - Animated `Rudder_Tiller`, twin rudders (`Rudder_Port` / `Rudder_Stbd` on Class40), and `Boom_Mainsail` (`SailboatRigController`).
  - Animated port (red), starboard (green), and masthead (yellow) telltale ribbons streaming in the apparent wind (`SailTelltales`).
- **Ocean Waves, Tide, Water Mask & Boundary**
  - Matched CPU/GPU 3-octave wave heightfield (`WaterSimulation` + `URP_SailingWater.shader`) with procedural noise ripples and Fresnel sky reflection.
  - **Hull Interior Water Mask**: Discards water fragments inside the active boat's cockpit footprint to prevent clipping.
  - Sinusoidal flood/ebb tidal currents with spatial eddies (`TideCurrentSystem`).
  - `2000 m × 2000 m` open-sea arena with 16 boundary buoys at `R = 950 m` and soft restoring current.
- **5 Selectable Courses & Floating Obstacles**
  - **Courses** (`SailingCourseManager`): *Harbor Triangle* (6 marks), *Windward Sprint* (5 marks), *Archipelago Slalom* (7 marks), *Outer Sea Marathon* (6 marks), and *Crosswind Gauntlet* (6 marks).
  - **Floating Obstacles** (`FloatingObstacle`): 8 Blender-imported low-poly logs and weathered oil barrels dynamically placed along each course's legs.
- **Hull Health, Capsize Flip & Scoring** (`BoatHealthAndScore`)
  - Excess heel (`>= 50°`) drains hull health and points; buoy & obstacle collisions deduct hull HP and score.
  - When hull health reaches `0`, the boat capsizes and flips upside down (`180°`), flashes a red screen tint, and displays the capsize dialogue.
  - Awards points for rounding marks (`+500 pts`), clean fast sailing, and course completion bonuses.
- **Modern Frosted-Glass UI & Multi-Angle Camera** (`SailingHUD`, `SailboatCamera`, `UI_FrostedGlass.shader`)
  - Uses commercially free **Poppins** (`OFL-1.1`) typography, 9-sliced rounded frosted-glass panels, and slanted parallelogram selection tiles.
  - **Right-Side Compass**: Rotating compass rose, true/apparent wind arrows, wind speed (knots), boat speed (SOG/STW), tide readout, throttle bar, and rudder indicator.
  - **Left-Side Minimap**: Arena boundary ring, course legs, mark dots, live boat heading icon, distance/bearing to active mark, and elapsed time.
  - **Pause Menu** (`Esc` / `P` or HUD button): Resume, Restart Course, or Exit to Boat Menu.
  - **4 Camera Modes**: Chase (orbit + zoom), Cockpit, Bow, and Broadside.

---

## Controls

| Action | Keys / Input |
| :--- | :--- |
| **Throttle / Reverse** | `W` / `S` or `Up` / `Down` Arrow |
| **Steer Rudder** | `A` / `D` or `Left` / `Right` Arrow |
| **Cycle Camera Angle** | `C` (or `1` Chase, `2` Cockpit, `3` Bow, `4` Broadside) |
| **Orbit & Zoom (Chase Cam)** | Left/Right/Middle Mouse Drag (or `Q`/`E`) + Scroll Wheel |
| **Pause / Menu** | `Esc` or `P` |
| **Restart Course & Boat** | `R` |

---

## Project Structure

```text
Assets/
├── Fonts/                  # Poppins-Regular.ttf, Poppins-Bold.ttf (OFL 1.1)
├── Materials/
│   ├── Boat470/            # Double-sided 470 materials
│   ├── BoatClass40/        # Double-sided Class40 materials
│   ├── BuoyOrange.mat
│   ├── SailingWater.mat
│   ├── UIFrostedGlass.mat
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
├── Shaders/                # URP_SailingWater.shader, UI_FrostedGlass.shader
└── UI/BoatCards/           # Bow-POV tacking cover renders (J/24, 470, Class40)
docs/
├── media/                  # gameplay.gif, gameplay.mp4
└── screenshots/            # UI, boat, and gameplay screenshots
```

---

## Tech Stack

- **Unity** with **Universal Render Pipeline (`17.6.0`)**
- **Unity Input System (`1.20.1`)**
- **Unity uGUI (`2.6.0`)**
- **WebGL Build Support** (`Gzip` + `DecompressionFallback`)
