# ER Responder VR

CS-365 group project. A VR emergency-room trainer: triage patients in the Triage Bay, walk through the corridor, then treat a wound in the Trauma Bay.

**Team:** Ayesha Imran (integrator) · Maheen Kiran (environment and performance) · Muhammad Musab Abdullah (instruments and UI) · Sana Amin (Trauma Bay and data)

## Requirements

| Tool | Version |
|---|---|
| Unity | **6.3 LTS, 6000.3.24f1 exactly**, with Windows Build Support (IL2CPP) |
| Git for Windows | Any recent version (Git LFS is included) |
| Blender | Any recent version, for team-made models |

Run these once per laptop:

```bash
git config --global user.name "Your Name"
git config --global user.email "your-email@example.com"
git lfs install
```

## Clone and open

```bash
git clone https://github.com/<owner>/ERResponderVR.git
cd ERResponderVR
git lfs pull
```

1. In Unity Hub, choose **Add → Add project from disk** and select the `ERResponderVR` folder. Make sure the editor version says 6000.3.24f1.
2. The first open takes 10–20 minutes while Unity imports packages. Close your browser on 8 GB laptops.
3. Open `Assets/Scenes/ER_Persistent.unity`.

## Run without a headset (XR Device Simulator)

Press **Play** in `ER_Persistent`. It loads `ER_TriageBay`, `ER_Corridor` and `ER_TraumaBay` additively, so everything runs in one play session with no loading screen.

The XR Device Simulator panel appears in the bottom-left corner of the Game view. The main controls are:

| Action | Keys |
|---|---|
| Look around | Hold **right mouse button** and move the mouse |
| Move the headset | **W A S D**, with **Q / E** for down/up |
| Move the left / right controller | Hold **Left Shift** (left) or **Space** (right) and move the mouse; **T** / **Y** toggle them on and off; **Tab** cycles headset → controllers |
| Grip (pick up and hold) | **G**, with a controller selected |
| Trigger (use the tool) | **Left mouse button**, with a controller selected |
| Thumbstick (snap turn 45°) | With a controller selected, press **1** so **W A S D** drives the thumbstick instead of moving the controller |
| Reset | **V** |

The simulator panel shows the full key list. Click **?** on it to expand it.

The `DevSandbox` object in `ER_Persistent` has a floor, a table at 0.8 m and two test cubes. Grip picks a cube up, and trigger while holding it changes its colour. It will be deleted once the Triage Bay blockout has a floor.

### Controls (headset and simulator)

| Input | Does |
|---|---|
| Grip | Pick up and hold |
| Trigger | Operate the held tool |
| Right thumbstick left/right | Snap turn in 45° steps |
| Left thumbstick | Move |
| Right thumbstick forward | Teleport |

The controller models are replaced by virtual hands (`Assets/Prefabs/Rig/Left Virtual Hand`, `Right Virtual Hand`). The index finger follows the trigger, and the other fingers follow the grip.

## Project layout

```
Assets/
  Scenes/              ER_Persistent, ER_TriageBay, ER_Corridor, ER_TraumaBay
  Scenes/Test/         private test scenes: Test_<YourName>
  Prefabs/Instruments/ one subfolder per instrument
  Prefabs/Environment/ beds, trolleys, curtains, monitors
  Prefabs/Rig/         XR rig and virtual hands
  Models/              FBX from Blender (1 unit = 1 m)
  Materials/  Scripts/  Audio/  UI/
  Samples/             Unity samples (Starter Assets, Device Simulator, Hands); don't edit
  Tests/PlayMode/      smoke test for ER_Persistent
```

### Scene ownership

| Scene | Owner | Contents |
|---|---|---|
| ER_Persistent | Ayesha | XR rig, virtual hands, input, SessionData, pause menu |
| ER_TriageBay | Maheen | Triage Bay room, beds, lighting, patients |
| ER_Corridor | Maheen | Corridor linking the rooms |
| ER_TraumaBay | Sana | Trauma Bay room, trolley, bin, bandage station |

**Never edit another person's scene.** If a room needs a change, ask its owner. Build instruments as prefabs in your own `Test_<Name>` scene, then hand them over for placement.

## Git workflow

1. Nobody commits to `main` directly. Branch per task: `feature/<name>-<task>`, for example `feature/musab-bp-machine`.
   ```bash
   git checkout main
   git pull
   git checkout -b feature/musab-bp-machine
   ```
2. Commit small and often with clear messages, such as "Add BP cuff snap socket".
3. Pull `main` into your branch every day before starting:
   ```bash
   git fetch origin
   git merge origin/main
   ```
4. When a task works, press Play with the simulator and confirm there are no console errors. Then push and open a pull request to `main`. Ayesha reviews and merges.
   ```bash
   git push -u origin feature/musab-bp-machine
   ```
5. If two people must touch the same prefab, tell the group first so only one edits it at a time.

Large files (`.png .jpg .psd .exr .hdr .fbx .blend .wav .mp3 .ogg` and others) go through Git LFS automatically via `.gitattributes`.

## Conventions

| Area | Rule |
|---|---|
| Scale | 1 unit = 1 m; beds about 0.8 m high |
| Polygons | Small instruments < 2,000 tris; beds and trolleys < 5,000; patients < 15,000 |
| Textures | 1024 px max for props, compressed |
| Lighting | Baked lightmaps, light probes for moving objects, at most one real-time light, no real-time shadows |
| Physics | Fixed timestep 1/90 s (already set) |
| Naming | Prefabs PascalCase, scenes `ER_Name`, script file = class name |
| Testing | Press Play with the simulator before every pull request; no console errors |

## Smoke test

**Window → General → Test Runner → PlayMode → Run All.** It checks that `ER_Persistent` loads the three rooms, has the rig and both virtual hands, and logs no errors.

## Walkable layout

_To be decided by Maheen (for example both rooms and the corridor inside a 3 × 3 m play area)._
