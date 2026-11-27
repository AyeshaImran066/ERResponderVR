# Trauma Bay Week 1: Unity run sheet (for Ayesha)

Sana cannot run Unity on her laptop. This branch contains the **sources only**: the Blender FBX
models and the editor builder scripts. The prefabs, materials and scene content do not exist until
the builders are run once in the Unity Editor. Nothing here has been opened in Unity yet.

Branch: `feature/sana-trauma-bay` · Unity **6000.3.24f1 exactly** · XRI 3.3.2 · about 15 minutes after the project has imported

---

## 0. Before you start

```bash
git fetch origin
git checkout feature/sana-trauma-bay
git pull
git lfs pull                      # the six .fbx files are in LFS
git status                        # should be clean
```

Check that the FBX files are real models, not LFS pointer files. Each should be about 16–25 KB, not about 130 bytes:

```bash
ls -l Assets/Models/TraumaBay/*.fbx
```

Then open the project in Unity **6000.3.24f1**. Don't use another version, because it would upgrade the project.

## 1. Check it compiles

After the import finishes, the Console must have **no compile errors**, and the menu
**Tools > ER Responder > Sana** must exist.

If there's a compile error in `Assets/Editor/Sana/*.cs`, stop and send Sana the full error text.
Please don't fix it in anyone else's files.

## 2. Run the builder

**Tools > ER Responder > Sana > 0. Build All (Trauma Bay)**

(Before Week 2 this item was called "0. Build All (Trauma Bay Week 1)". It's the same builder. It now
also adds the Week 2 interactions; see [HANDOVER_UNITY_WEEK2.md](HANDOVER_UNITY_WEEK2.md).)

It runs these steps in order and stops at the first one that fails:

| Step | Menu item (to run it alone) | Does |
|---|---|---|
| a | (part of Build All / Validate Only) | Checks the six FBX imports: scale, size, named parts, triangle budgets |
| b | 1. Build Environment Prefabs | Materials, HospitalBed, MedicalTrolley, WasteBin, PyodineBowl |
| c | 2. Build Instrument Prefabs | Forceps, Bandage, CottonBall, Gloves |
| d | 3. Build ER_TraumaBay Scene | Fills the existing `ER_TraumaBay.unity` (its GUID is checked before and after) |
| e | 4. Build Test_Sana Scene | Creates `Test_Sana.unity` with a rig and simulator |

If Unity asks to save open scenes, save or discard your own changes. The builder never edits
ER_Persistent, ER_TriageBay or ER_Corridor.

**Result:** the Console shows `[Sana] Build All (Trauma Bay): PASS ...`, and
`Logs/SanaBuildReport.txt` starts with `Result: PASS`. Every line in it is a single check.

Command-line alternative (Unity closed): `Unity.exe -batchmode -projectPath . -executeMethod SanaBuildAll.BuildAllBatch -logFile Logs/SanaBatch.log -quit`.
Exit code 0 means PASS.

### If it fails

| Report says | Do |
|---|---|
| `Assets/Models/TraumaBay/<Name>.fbx imported` failed, `Model missing`, FBX import errors in the Console, or FBX files of about 130 bytes | They are LFS pointer files: `git lfs pull`, wait for the reimport, then run Build All again |
| Model size about 100x too big or small, or `scale factor` / `FBX materials` failed | **Tools > ER Responder > Sana > Reapply Model Import Settings**, then run Build All again |
| `GUID` check on ER_TraumaBay failed | **Stop.** Don't save the scene. Tell Sana. |
| `URP Lit shader not found` | Check the URP asset is active in Graphics settings, then run again |
| Anything else | Send Sana `Logs/SanaBuildReport.txt` and the Console text |

## 3. Assets you should now have

Unity creates a `.meta` file next to every file and folder below.

| Path | Count |
|---|---|
| `Assets/Materials/TraumaBay/` | 15 materials: InstrumentSteel, TrolleySteel, BedFrame, BedMattress, BedLinen, WheelRubber, FloorVinyl, WallPaint, CottonWhite, GloveNitrile, BandageBacking, BandagePad, PyodineLiquid, ClinicalWasteYellow, BinPedalGrey |
| `Assets/Prefabs/Environment/TraumaBay/` | HospitalBed, MedicalTrolley, WasteBin, PyodineBowl |
| `Assets/Prefabs/Instruments/Forceps/` | Forceps.prefab |
| `Assets/Prefabs/Instruments/Bandage/` | Bandage.prefab |
| `Assets/Prefabs/Instruments/CottonBall/` | CottonBall.prefab |
| `Assets/Prefabs/Instruments/Gloves/` | Gloves.prefab |
| `Assets/Scenes/Test/Test_Sana.unity` | new |
| `Assets/Scenes/ER_TraumaBay.unity` | modified (same GUID `df686bff5609be84081b8185ac24888d`) |
| `.meta` only | `Assets/Editor/Sana/` (8 scripts + folder), `Assets/Models/TraumaBay/` (6 FBX + folder), plus the new folders above |

**ER_TraumaBay hierarchy** (root at the **provisional** position `(0, 0, 6)`):

```
TraumaBay_Root
  Environment/Blockout     floor, 3 walls, south wall with a 1.2 m door (towards -Z), lintel
  Props/Furniture          HospitalBed, WasteBin, MedicalTrolley
  Props/TrolleyItems       PyodineBowl, Forceps, Bandage, Gloves, CottonBall_1..3
  Lighting/RoomLights      2 baked point lights (not baked yet)
  Lighting/LightProbes     27 probes
  Patients                 empty (Week 2)
```

There's no rig, camera, Interaction Manager or EventSystem in ER_TraumaBay. That's intentional, because
ER_Persistent provides them.

## 4. Manual checks

**A. Prefabs** (open each in Prefab Mode)
- [ ] The bed is about 2 m long and its mattress top is at about 0.8 m. The trolley top is at 0.85 m. Scale looks right next to the bed.
- [ ] Forceps (14 cm), bandage (10 cm) and cotton ball (2.5 cm) are real-world size, not 100x.
- [ ] Forceps and Bandage roots have **XR Grab Interactable**, **Rigidbody**, **Box Collider** and **Instrument** (Kind = Forceps / Bandage).
- [ ] The forceps' **Attach Transform** is its `AttachPoint` child, which sits at the finger grip with its blue Z axis pointing to the tips.
- [ ] No pink materials and no "Missing script" warnings.

**B. Test_Sana, Play mode with the XR Device Simulator**
- [ ] The rig starts beside the bed, facing it, with the trolley on the left and the bin on the right.
- [ ] Nothing falls through the trolley or rolls off it in the first few seconds.
- [ ] Select a controller (**Left Shift** / **Space**), move it to the forceps, press **G**. The forceps are picked up and held at the grip with the tips forward.
- [ ] Release **G**: the forceps drop or throw and land on the floor or trolley without falling through.
- [ ] Same for the bandage. It's held where the hand touched it.
- [ ] The cotton balls and gloves can't be picked up and carried by hand. That's by design.
  - Week 1 builds: nothing happens when you grip them.
  - From Week 2: gripping the **gloves** selects them, which puts them on both hands, and the pair then disappears from the trolley while worn. Cotton balls are picked up only with the forceps. See [HANDOVER_UNITY_WEEK2.md](HANDOVER_UNITY_WEEK2.md).
- [ ] No console errors.

**C. Integration**
- [ ] Open `ER_Persistent`, press Play. The Trauma Bay loads additively at z = 4 to 8 m (check in the Scene view), with no console errors.
- [ ] **Window > General > Test Runner > PlayMode > Run All**: the smoke test passes.

Notes:
- ER_TraumaBay opened on its own looks dim, because its lights are baked-only and nothing is baked yet. Don't bake unless the team has agreed who owns the lighting bake.
- The room position `(0, 0, 6)`, the door side and the furniture positions are placeholders until
  Maheen confirms the layout. They live in `TraumaBayLayout` (`Assets/Editor/Sana/SanaPaths.cs`).

## 5. Committing the generated assets

Commit **only** Sana's paths. Unity may also touch other files on first open, such as
`ProjectSettings/*` or `Packages/packages-lock.json`. Leave those out unless you meant to change them.

```bash
git add Assets/Editor/Sana.meta Assets/Editor/Sana \
        Assets/Models/TraumaBay.meta Assets/Models/TraumaBay \
        Assets/Materials/TraumaBay.meta Assets/Materials/TraumaBay \
        Assets/Prefabs/Environment/TraumaBay.meta Assets/Prefabs/Environment/TraumaBay \
        Assets/Prefabs/Instruments/Forceps.meta Assets/Prefabs/Instruments/Forceps \
        Assets/Prefabs/Instruments/Bandage.meta Assets/Prefabs/Instruments/Bandage \
        Assets/Prefabs/Instruments/CottonBall.meta Assets/Prefabs/Instruments/CottonBall \
        Assets/Prefabs/Instruments/Gloves.meta Assets/Prefabs/Instruments/Gloves \
        Assets/Scenes/ER_TraumaBay.unity Assets/Scenes/Test/Test_Sana.unity Assets/Scenes/Test/Test_Sana.unity.meta
git status        # check nothing outside these paths is staged
git commit -m "Generate Trauma Bay prefabs, materials and scenes in Unity 6000.3.24f1"
```

Only this one run should create the FBX `.meta` files, so their GUIDs stay the same for everyone.
If anyone else opened the branch in Unity before this commit, discard their `.meta` files for these paths.

## 6. Send back to Sana

1. `Logs/SanaBuildReport.txt` (PASS/FAIL, all checks)
2. The results of the section 4 checklist, with a screenshot of Test_Sana showing the trolley
3. How the forceps sit in the hand: if the hold angle is wrong, say which way it needs to turn
4. Any console warnings or errors
