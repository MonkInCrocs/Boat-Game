# Boat Game — 3D Sailing Simulator (Unity URP)

A 3D sailing game built in Unity (Universal Render Pipeline) featuring a rigged J/24 sailboat, Gerstner-style wave buoyancy, tidal currents, dynamic wind gusts, telltales, a 6-mark navigation course, hull health & scoring, and a nautical HUD with a compass and minimap.

---

## Screenshots

### Gameplay & Ocean View
![Gameplay Chase View](docs/screenshots/camera_chase.png)

### Sailboat Rig & Waterline Multi-Angle View
![Sailboat Multi-Angle View](docs/screenshots/sailboat_multiangle.png)

---

## Features

- **Dynamic Wind & Sail Physics**
  - True wind with Perlin-noise gusts, lulls, direction shifts, and spatial wind streaks (`WindSystem`).
  - Apparent wind calculation ($\vec{W}_{\text{app}} = \vec{W}_{\text{true}} - \vec{V}_{\text{boat}}$) driving boom swing, tacking, gybing, heeling, and keel lateral resistance (`SailboatPhysics`).
  - Auto-trimming mainsail and animated `Rudder_Tiller` / `Boom_Mainsail` rig (`SailboatRigController`).
  - Animated port (red), starboard (green), and masthead (yellow) telltale ribbons streaming in the apparent wind (`SailTelltales`).
- **Ocean Waves, Tide & Boundary**
  - Matched CPU/GPU 3-octave wave heightfield (`WaterSimulation` + `URP_SailingWater.shader`) with procedural noise ripples and Fresnel sky reflection.
  - 4-point hull buoyancy for realistic heave, pitch, and roll.
  - Sinusoidal flood/ebb tidal currents with spatial eddies (`TideCurrentSystem`).
  - `2000 m × 2000 m` open-sea arena with 16 boundary buoys at `R = 950 m` and soft restoring current.
- **Navigation Course, Health & Scoring**
  - 6-mark sailing loop (`SailingCourseManager`) with color-coded beacons (gold = active, white = upcoming, green = rounded) and course timer.
  - Hull health & scoring (`BoatHealthAndScore`): capsize health/point drain (`> 50°` heel), buoy collision penalties (`-150 pts`, `-10 HP`), mark-rounding awards (`+500 pts`), clean fast-sailing bonuses, and finish bonuses.
- **Nautical HUD & Multi-Angle Camera**
  - **Right-Side Compass**: Rotating compass rose, true/apparent wind arrows, wind speed (knots), boat speed (SOG/STW), tide readout, throttle bar, and rudder indicator (`SailingHUD`).
  - **Left-Side Minimap**: Arena boundary ring, course legs, mark dots, live boat heading icon, distance/bearing to active mark, and elapsed time.
  - **Top Health & Score Bar**: Hull HP bar, live score, and event toast notifications.
  - **4 Camera Modes** (`SailboatCamera`): Chase (orbit + zoom), Cockpit, Bow, and Broadside.

---

## Controls

| Action | Keys / Input |
| :--- | :--- |
| **Throttle / Reverse** | `W` / `S` or `Up` / `Down` Arrow |
| **Steer Rudder** | `A` / `D` or `Left` / `Right` Arrow |
| **Cycle Camera Angle** | `C` (or `1` Chase, `2` Cockpit, `3` Bow, `4` Broadside) |
| **Orbit & Zoom (Chase Cam)** | Hold Right/Middle Mouse Button + Scroll Wheel |
| **Restart Course & Boat** | `R` |

---

## Project Structure

```text
Assets/
├── Materials/          # SailingWater.mat, WaterPlaneMesh.asset, BuoyOrange.mat
├── Models/             # Rigged J/24 Sailboat.fbx
├── Prefabs/            # PlayerSailboat.prefab
├── Scenes/             # SampleScene.unity
├── Scripts/
│   ├── Boat/           # SailboatPhysics, SailboatRigController, SailTelltales, BoatHealthAndScore, SailboatCamera
│   ├── Environment/    # WindSystem, TideCurrentSystem, WaterSimulation, SailingCourseManager
│   └── UI/             # SailingHUD
└── Shaders/            # URP_SailingWater.shader
docs/
└── screenshots/        # Game screenshots for README
```

---

## Tech Stack

- **Unity** with **Universal Render Pipeline (`17.6.0`)**
- **Unity Input System (`1.20.1`)**
- **Unity uGUI (`2.6.0`)**
