# DeskBuddy

All project-specific content lives here, kept apart from Unity's template files.

| Folder | Purpose |
|---|---|
| `Models/PerceptBot/` | The PerceptBot robot model (`botproject.fbx`) and its imported meshes. |
| `Models/Props/` | Desk and environment props (desk, objects, obstacles). |
| `Materials/` | Render materials for the robot and the world. |
| `PhysicsMaterials/` | Physics materials (friction and bounciness for wheels, desk and so on). |
| `Prefabs/` | Reusable prefabs (assembled robot, props, sensor rigs). |
| `Scenes/` | DeskBuddy scenes (simulation, test arenas). |
| `Scripts/Robot/` | Robot control: drive, motors, kinematics. |
| `Scripts/Sensors/` | Simulated sensors: camera, distance, IMU and so on. |
| `Scripts/Commands/` | Command parsing and dispatch that tells the robot what to do. |
| `Scripts/World/` | World and environment logic (spawning, desk setup, object state). |
| `Scripts/Testing/` | Test harnesses and automated test scripts. |
| `Scripts/UI/` | On-screen UI, HUD and debug overlays. |
| `RenderTextures/` | Render textures for the robot's camera feeds and monitor views. |
| `Audio/` | Sound effects and audio clips. |
| `ThirdParty/` | Any downloaded assets. Put each in its own subfolder with a credits note (author, source URL, license). |

Outside `Assets/`, at the project root:

- `CAD/`: source CAD files (`botproject.f3d`, `.step`, `.obj`, `.mtl`). Unity does not import these.
- `TestResults/`: output from test runs.
