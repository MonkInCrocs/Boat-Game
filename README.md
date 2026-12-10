# Boat Game — REGATTA

![REGATTA — Offshore Racing Simulation](docs/media/cover.jpg)

A 3D sailing game built in Unity (Universal Render Pipeline) featuring three playable sailboat classes imported from Blender, Gerstner-style wave buoyancy, tidal currents, dynamic wind gusts, telltales, floating obstacles, five selectable navigation courses, hull health & scoring, a dark navy-slate frosted-glass tactical HUD, Supabase global scoreboard persistence, and WebGL browser support.

---

## Gameplay Video

![Gameplay Preview](docs/media/gameplay.gif)

> Full MP4 video: [gameplay.mp4](docs/media/gameplay.mp4)

---

## UI & Gameplay Screenshots

### Desktop Web Version
#### Startup Callsign Prompt (Supabase UID)
![Startup Callsign Prompt](docs/screenshots/web_callsign.png)

#### Boat Selection Menu (Slanted Cover Cards)
![Boat Selection UI](docs/screenshots/web_boat_select.png)

#### Global Scoreboard (Supabase Top Runs)
![Global Scoreboard UI](docs/screenshots/web_scoreboard.png)

#### Course Selection Menu (Tactical Radar Cards)
![Course Selection UI](docs/screenshots/web_course_select.png)

#### Pre-Race Sailing Briefing & Controls
![Sailing Briefing UI](docs/screenshots/web_instructions.png)

#### Live Sailing HUD (Class40 — Compass, Course Map, Health & Obstacles)
![Gameplay HUD](docs/screenshots/web_hud.png)

### Mobile Browser Version (`820x1460` Portrait Safe-Area Layout)
| Vertical Alternating Boat Selection | 3D Spin Helm Wheel (`Boat_Wheel.fbx`) |
| :---: | :---: |
| ![Mobile Boat Selection](docs/screenshots/mobile_boat_select.jpg) | ![Mobile 3D Spin Wheel](docs/screenshots/mobile_wheel.png) |

- **2-Column Course Selection:** Five tactical radar cards arranged in a 2-column portrait grid.
- **Pre-Race Sailing Briefing:** Visual No-Go Zone & target buoy diagram with mobile touch instructions (`START RACE >`).
- **Mobile HUD & Touch Controls:**
  - **Bottom-Center:** 3D Spin Helm Wheel (`Boat_Wheel.fbx`) for circular touch steering.
  - **Bottom-Left:** Graduated Vertical Speed Gauge (`100`, `50`, `0`, `R`).
  - **Top-Center / Top-Left / Top-Right:** Safe-area-aware Hull/Score bar, Course Map radar + `CAM` button below it, and upper-right Compass & Speed HUD.

---

## Playable Boat Classes

Choose your vessel before selecting a course:

| 1. J/24 Keelboat | 2. 470 Olympic Dinghy | 3. Class40 Offshore Racer |
| :---: | :---: | :---: |
| ![J/24 Keelboat](Assets/UI/BoatCards/Card_J24.png) | ![470 Olympic Dinghy](Assets/UI/BoatCards/Card_470.png) | ![Class40 Offshore Racer](Assets/UI/BoatCards/Card_Class40.png) |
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
  - Excess heel (`>= 50°`) drains hull health and points; buoy & obstacle collisions deduct hull HP and score and increment `CrashCount`.
  - When hull health reaches `0`, the boat capsizes and flips upside down (`180°`), flashes a red screen tint, and displays the capsize dialogue with **Restart Course (R)** and **Main Menu** buttons.
  - Awards points for rounding marks (`+500 pts`), clean fast sailing, and course completion bonuses.
- **Supabase Player Registration & Global Scoreboard** (`SupabaseScoreboardClient`)
  - **Startup Callsign Prompt**: Players enter a unique skipper name (checked case-insensitively against `public.players`) or click **SKIP (RANDOM ID)** to receive a random alphanumeric UID (e.g. `SKP9F4A2X8`).
  - **Persistent Telemetry**: Stores `high_score`, `total_points`, `best_time_sec`, `total_crashes`, and `races_completed` in `public.players`, plus per-race records in `public.scoreboard_runs`.
  - **Medal-Row Scoreboard & Post-Race Results**: Top podium rows feature Gold, Silver, and Bronze badges, `(YOU)` highlighting, `POS`, `SKIPPER`, `BOAT CLASS`, `TOTAL TIME`, `GAP`, `CRASHES`, and `SCORE / PTS`. Automatically opens after course completion with **RETRY COURSE** and **EXIT TO MAIN MENU** buttons.
- **Tactical Dark Navy-Slate UI & Multi-Angle Camera** (`SailingHUD`, `SailboatCamera`, `UI_FrostedGlass.shader`)
  - Uses commercially free **Poppins** (`OFL-1.1`) typography and translucent `#0A111C` frosted-glass panels with `1px` cyan-tinted borders and drop shadows.
  - **Pre-Race Flow**: Callsign Prompt → Slanted Boat Selection Cards (with `Card_*.png` renders) → **5 Upright Tactical Radar Course Cards** (*Harbor Triangle*, *Windward Sprint*, *Archipelago Slalom* with island outlines, *Outer Sea Marathon*, *Crosswind Gauntlet*) with difficulty badges, wind/tide arrows, `ESC - Back`, and `NEXT - CONFIRM COURSE >`.
  - **Top-Center Status Bar**: Cyan shield icon, `HULL` readout, 5-segment emerald health bar in a glowing pill outline, `RACE IN PROGRESS` tab, gold trophy + `SCORE`, and `LAP`.
  - **Bottom-Left Course Map**: Auto-zoomed circular radar with coral-red 15° boundary ring, concentric range circles, cyan forward heading cone, dashed white route legs, active amber-gold mark ring + inline label, and `DIST` / `BRG` / `TIME` telemetry.
  - **Bottom-Right Compass & Controls**: Graduated compass rose with coral-red **No-Go Zone** wedges, curved cyan wind airflow arc, `HDG` center hub, `SPEED` / `TIDE` split card, `THROTTLE` / `RUDDER` (`L`/`R` graduated track) card, and amber-bordered status warning pill.
  - **Pause Menu** (`Esc` / `P` or HUD button): Resume, Scoreboard, Restart Course, or Exit to Boat Menu.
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
├── Editor/                 # WebGLBuildExporter
├── Models/
│   ├── Controls/           # Boat_Wheel.fbx, Boat_Throttle.fbx (Blender)
│   ├── Obstacles/          # 8 Blender log & oil barrel FBXs
│   ├── Sailboat.fbx        # Rigged J/24
│   ├── Sailboat_470.fbx    # Rigged 470
│   └── Sailboat_Class40.fbx# Rigged Class40
├── Plugins/
│   └── WebGL/              # MobileDetect.jslib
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
│   ├── Networking/         # SupabaseScoreboardClient
│   └── UI/                 # SailingHUD, MobileControlWidgets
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
- **Supabase** (PostgreSQL + PostgREST API for `players` & `scoreboard_runs`)
- **WebGL Build Support** (`Gzip` + `DecompressionFallback`)
