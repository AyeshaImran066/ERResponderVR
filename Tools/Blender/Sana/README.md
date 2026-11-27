# Trauma Bay assets (Sana Amin), Week 1

How the Trauma Bay models, prefabs and scenes are produced. Every asset is generated from a script,
so it can be rebuilt instead of edited by hand.

```
Tools/Blender/Sana/sana_models.py      Blender  ->  Assets/Models/TraumaBay/*.fbx   (+ Source/*.blend, Source/model_report.json)
Assets/Editor/Sana/*.cs                Unity    ->  materials, prefabs, ER_TraumaBay content, Test_Sana
```

## 1. Models (Blender, no Unity needed)

| Model | Triangles | Size (m) | Notes |
|---|---|---|---|
| Forceps | 140 | 0.140 long | Two arms (`Forceps_ArmL/R`) hinged at `Hinge` so the jaws can close in Week 2; `Grip` = hold point, `Tip` = clamp point |
| CottonBall | 320 | 0.025 dia. | |
| Gloves | 328 | 0.24 x 0.15 | A pair lying flat (`Glove_L`, `Glove_R`) |
| Bandage | 120 | 0.10 x 0.075 | Adhesive dressing: `Bandage_Backing` + `Bandage_Pad`; `Contact` = pad centre |
| PyodineBowl | 502 | 0.128 dia. | `Bowl_Body` + `Bowl_Liquid`; `DipPoint` on the liquid surface |
| WasteBin | 332 | 0.33 dia. x 0.425 | Open clinical-waste pedal bin; `DisposalPoint` inside |

Budgets (README): instruments under 2,000 triangles, furniture under 5,000. The script exits with an
error if a model breaks its budget or is missing a named empty.

Regenerate from the repository root:

```bash
"C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" --background --factory-startup \
    --python-exit-code 1 --python Tools/Blender/Sana/sana_models.py
# only some models:  ... sana_models.py -- --only Forceps Bandage
```

Export settings: metres, FBX unit scale, `-Z` forward / `Y` up with the axis change baked in, no
materials or textures (Unity assigns URP materials), no animation.

## 2. Prefabs and scenes (needs Unity 6000.3.24f1)

Ayesha runs this step for Week 1. The full run sheet, with expected assets, checks and the commit
step, is in [HANDOVER_UNITY.md](HANDOVER_UNITY.md); the Week 2 interaction checks are in
[HANDOVER_UNITY_WEEK2.md](HANDOVER_UNITY_WEEK2.md). Short version: open the project in **6000.3.24f1 exactly**, then:

1. **Tools > ER Responder > Sana > 0. Build All (Trauma Bay)** (called "(Trauma Bay Week 1)" before Week 2).
   It checks the FBX imports, then builds:
   - `Assets/Materials/TraumaBay/*.mat` (URP Lit)
   - `Assets/Prefabs/Environment/TraumaBay/` HospitalBed, MedicalTrolley, WasteBin, PyodineBowl, WoundSite (Week 2)
   - `Assets/Prefabs/Instruments/{Forceps,CottonBall,Gloves,Bandage}/`
   - the contents of `Assets/Scenes/ER_TraumaBay.unity` (the existing file, GUID kept)
   - `Assets/Scenes/Test/Test_Sana.unity`
2. Read the result in the Console or in `Logs/SanaBuildReport.txt`. It must say `PASS`.
3. Open `Test_Sana`, press Play and use the XR Device Simulator: grip (**G**) the forceps and the
   bandage on the trolley, move them and release them.
4. Open `ER_Persistent`, press Play and confirm the Trauma Bay loads with no console errors, then run
   the PlayMode smoke test.
5. Commit the `.meta` files Unity generated for every new file and folder.

The steps can also be run one at a time (menu items 1 to 4), and **Validate Only** re-checks
everything without rebuilding. Command line (Unity closed):

```bash
Unity.exe -batchmode -projectPath . -executeMethod SanaBuildAll.BuildAllBatch -logFile Logs/SanaBatch.log -quit
```

## Provisional values

- **Room origin `(0, 0, 6)`** is temporary until Maheen confirms the shared layout. Change
  `TraumaBayLayout.RoomOrigin` in `Assets/Editor/Sana/SanaPaths.cs` and rerun step 3 of the builder.
- Furniture and trolley positions are also in `TraumaBayLayout`.
- The room has two baked point lights and light probes. Lightmaps are not baked yet.

## What the builders do not touch

They write only to the folders above. `SanaPaths.AssertOwned` refuses any other path. They never
modify ER_Persistent, ER_TriageBay, ER_Corridor, Musab's files, the rig prefabs, Build Settings or
`TraumaBay_Root/Patients`.
