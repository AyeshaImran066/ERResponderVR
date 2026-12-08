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

You start in the Triage Bay aisle, between the front beds. The instrument trolley is at the far end of the aisle. The door to the corridor and the Trauma Bay is behind you; teleport with the right thumbstick forward.

### Controls (headset and simulator)

| Input | Does |
|---|---|
| Grip | Pick up and hold |
| Trigger | Operate the held tool |
| Right thumbstick left/right | Snap turn in 45° steps |
| Left thumbstick | Move |
| Right thumbstick forward | Teleport |
| Left menu button (**M** in the simulator, **P** on the keyboard) | Pause menu: Resume, Restart, Quit. A pointer ray appears on the right hand while it is open; point and pull the trigger. |

The controller models are replaced by virtual hands (`Assets/Prefabs/Rig/Left Virtual Hand`, `Right Virtual Hand`). The index finger follows the trigger, and the other fingers follow the grip.

## Patients, penlight, triage tags (Ayesha)

Try them in `Assets/Scenes/Test/Test_Ayesha.unity`: two patients on beds, a trolley with the penlight, the triage tag rack, Musab's BP machine and stethoscope, and a bedside box per patient.

| Piece | Where | How it works |
|---|---|---|
| Patient vitals | `Assets/Data/Patients/Patient_P1..P4` (ScriptableObjects) | SpO₂, pulse, BP, pupil state, heart/lung clips and notes, and the correct triage colour. Put `PatientVitals` on a patient root and pick a profile. |
| Patient avatar | `Assets/Prefabs/Patients/PatientAvatar.prefab` | Placeholder patient lying on its back. Root goes on the mattress surface, head toward +Z. Has eyes, and fingertip, upper-arm, chest and wrist sockets. |
| Penlight | `Assets/Prefabs/Instruments/Penlight/` | Grip to hold, trigger to switch the beam on and off. Shine it into the eyes from above. |
| Pupil reaction | `PatientEyes` on the avatar | Reactive pupils shrink under the light and relax after. Patients set to *FixedDilated* stay wide. |
| Triage tags | `Assets/Prefabs/Instruments/TriageTags/` | Take a red/yellow/green/black tag from the rack and let go of it on the patient's **left wrist**. The rack refills itself. |
| Feedback service | `FeedbackService` (in ER_Persistent) | `FeedbackService.CorrectStep(...)`, `WrongStep(...)` and `ShowValid(...)` give the click and pulse, the double buzz with a red outline, and the green outline. Sockets show green and red outlines automatically. |
| Pause menu | `PauseMenu` (in ER_Persistent) | See the controls above. |

**For teammates**
- **Instruments read the patient automatically.** `PatientVitals` implements `IOximetrySource`, `IBloodPressureSource` and `IAuscultationSource`, so the oximeter, BP machine and stethoscope read the right patient's values from the socket they're on. The BP machine is told which patient when its cuff snaps onto an arm. You don't need `PatientOximetry` or `PatientSounds` on these avatars.
- **SessionData (Sana)** can subscribe to `ERResponder.Core.SessionEvents`: `triageTagged`, `triageCleared` and `pupilsChecked`.
- **Triage Bay (Maheen)**: done. `PatientAvatar` is on each of the four beds with its own profile (see below).
- Everything is generated by **Tools → ER Responder → Ayesha → Build All**. Re-run it rather than editing the generated prefabs by hand.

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

**Window → General → Test Runner → PlayMode → Run All.**
- `PersistentSceneSmokeTest`: `ER_Persistent` loads the three rooms, has the rig and both virtual hands, and logs no errors.
- `AyeshaFeaturesTest`: runs 36 checks in `Test_Ayesha`. They cover vitals reaching the instruments, the penlight and pupils, triage tags and rack refill, the outlines, and the pause menu.
- `FullFlowPlayModeTest`: plays a whole session in `ER_Persistent` in about 20 s, with no headset. It covers penlight and pupils on P1/P2, tags on all four patients, the oximeter and stethoscope on P3, and BP on P4. It then walks through the corridor and does the Trauma Bay procedure (gloves, clamp, soak, clean, dispose, dress). Last, it checks the session record and the ending screen. Run it after every merge.

## Triage Bay and corridor (Maheen)

Built by **Tools → ER Responder → Maheen → 7. Build Both Rooms**. Re-run it rather than editing the generated objects by hand. It rebuilds only the groups under `TriageBay_Root` and `Corridor_Root`.

- **ER_TriageBay**: four beds, two against each side wall, with the head against the wall. Each bed has a `PatientAvatar` (root on the mattress at 0.8 m) with its own profile: front-left P1, front-right P2, back-left P3, back-right P4. A bedside box for each patient hangs on the wall above the bed head. The instrument trolley at the far end of the aisle holds the BP machine, triage tag rack, stethoscope, penlight and pulse oximeter.
- **ER_Corridor**: a 1.6 m wide corridor from the Triage Bay door to the Trauma Bay door, with a blue guide line on the floor.
- Floors have a `TeleportationArea`. Lights are baked point lights with light probes, so the rooms only get their own lighting after a lightmap bake.

## Walkable layout

All three rooms share world coordinates (metres). The values live in `MaheenLayout` (`Assets/Editor/Maheen/MaheenRoomsBuilder.cs`).

| Area | X | Z | Doors |
|---|---|---|---|
| Triage Bay (inner 5.4 × 4.6 m) | −2.7 to 2.7 | −3.4 to 1.2 | +Z wall, 1.2 m wide, centred |
| Corridor (1.6 m wide) | −0.8 to 0.8 | 1.3 to 3.9 | open at both ends |
| Trauma Bay (Sana, inner 4 × 4 m) | −2 to 2 | 4 to 8 | −Z wall, matches `TraumaBayLayout.RoomOrigin` (0, 0, 6) |

The rig in `ER_Persistent` starts at the origin, which is in the Triage Bay aisle between the front beds. The rooms total about 5.4 × 11.4 m, so you reach the corridor and Trauma Bay with the teleport (right thumbstick forward) or the left-stick move.
