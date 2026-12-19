# Quest 2 feedback: findings and who fixes what

Written by Sana's side from a **static review** of the code, scenes and prefabs, re-checked at `c6d43b6` after Musab's
PR #18 was merged. Nothing here was run in Unity or on a headset.

| # | Issue | Cause found | Permanent fix |
|---|---|---|---|
| 1 | Bandage refused on the red wound | By design until the wound is clean; 0.5 s window too short | Sana, done |
| 2 | No "clean first" message | The event had nowhere to show it | Sana, done (shows on Musab's panel) |
| 3 | Bandage falls through patient and bed | Patient has no solid collider; bed collider ended under the sheet | Bed: Sana, done. **Patient: Ayesha** |
| 4 | Snap turn too sharp | Rig prefab default of 45 degrees | Builder fixed by PR #18; **Ayesha** re-applies it to the saved scene |
| 5 | Patients look too large | Camera height, not patient scale | **Ayesha** |
| 6 | Teleport into or next to walls | Floor cubes run under the walls and beds | **Maheen** |
| 7 | (new) Trauma Bay had no teleport area at all | Missing in Sana's builder | Sana, done |
| 8 | (new) Teleport areas are on the wrong interaction layer | Layer 0 instead of 31 | **Maheen** |

## Ayesha

### A1. Patient has no solid collider (issue 3)
`Assets/Prefabs/Patients/PatientAvatar.prefab` only has the four socket trigger spheres. `AyeshaBuilder.Shape(...)`
deletes colliders unless `solid: true`, and `UpgradePatient()` in `Assets/Editor/Ayesha/VisualUpgrade.cs` creates
the body parts without any. A dropped bandage falls through the patient and stops on the mattress, inside the body.

Add a `Colliders` child under the avatar root (not under `Body`: `UpgradePatient` deletes its children; not on
`Torso`: breathing scales it), after the mesh merge in `UpgradePatient()`. Not triggers, no Rigidbody. Avatar-local
metres, from the numbers in that method:

| Part | Collider | Centre | Size |
|---|---|---|---|
| Torso | Box | (0, 0.105, 0.12) | (0.38, 0.19, 0.62) |
| Legs under the sheet | Box | (0, 0.07, -0.56) | (0.46, 0.13, 0.76) |
| Head | Sphere | (0, 0.11, 0.62) | radius 0.09 |
| Each arm (x = +/-0.25) | Capsule along Z | (+/-0.25, 0.078, 0.13) | radius 0.037, height 0.53 |
| Each hand | Box | (+/-0.25, 0.066, -0.24) | (0.085, 0.035, 0.16) |

Keep the arm radius at 0.037: its top is then 0.115, just under the wound at 0.117. Re-test every patient socket
(oximeter, cuff, stethoscope, tag) afterwards, since those instruments will now touch something solid.

### A2. Snap turn (issue 4)
- `ConfigureTurning` in `Assets/Editor/ERSceneBuilder.cs:193` now sets 15 (PR #18).
- `ER_Persistent.unity` has no override, so it uses the rig prefab's own 45. Changing the builder does not change
  the saved scene. Until the scene is updated, only PR #18's runtime `ComfortRig` gives 15.
- `BuildPersistentScene` starts from an **empty** scene, so re-running it drops the scene's baked occlusion link and
  `SessionLogWriter` (re-run Finish > 1. Room Extras after it). Setting **Turn Amount = 15** on the rig's
  `Locomotion/Turn` in the scene is the smaller change.
- The README still says 45 degrees.

### A3. Patients look about four times too large (issue 5)
**Not a scale problem.** The avatar, its children and the XR Origin are all at scale 1. Head to foot is about 1.70 m, on
a 2.0 x 0.9 m bed with the mattress at 0.80 m. Position is right too.

**It is a camera height problem.** The rig prefab has `Requested Tracking Origin Mode = Not Specified` and
`Camera Y Offset = 1.36144`, and neither is overridden. Depending on what the headset picks, the eye is at 1.36 m or at
the user's real height, about 1.1 to 1.2 m when seated. That is only 0.3 to 0.5 m above the patient, so they fill
the view. "Four times" is an impression; nothing in the project is scaled by 4.

PR #18 forces `Device` mode with a 1.6 m offset. That is a sound choice, not a mask over a wrong patient scale. Make it
permanent: in `CreateRigAndSimulator` (`ERSceneBuilder.cs`) set `RequestedTrackingOriginMode = Device` and
`CameraYOffset = 1.6f` on the `XROrigin`, and the same on the rig in `ER_Persistent.unity`. Limit to know about: the height is
set when tracking starts, so someone who starts seated and then stands up will be too tall until they recentre.

## Maheen

### M1. Teleport areas are on the wrong interaction layer (check this first)
The rig's Teleport Interactor only uses layer **31 "Teleport"** (`m_Bits: 2147483648`). The floors in `ER_TriageBay`
and `ER_Corridor` are on layer **0** (`m_Bits: 1`). XRI needs a shared layer, so by the code the thumbstick teleport
cannot select them. Grip rays cannot teleport either (only an
`XRRayInteractor` passes a landing point in XRI's `BaseTeleportationInteractable`). PR #18 turns walking off, so this
decides whether people can move at all. Read from XRI 3.6.1 source; the project uses 3.3.2, so confirm in Play mode first.
The Trauma Bay area is on layer 31, so until this is fixed the rig may be able to jump into the Trauma Bay and not back.
After each `AddComponent<TeleportationArea>()`
(`MaheenRoomsBuilder.cs:251` and `:288`) set `area.interactionLayers = 1 << 31;`. XRI's own demo area uses 31.

### M2. Floor cubes run under walls and beds (issue 6)
Both floors are one cube with the `TeleportationArea` on it: 5.6 x 4.8 m for a 5.4 x 4.6 m room (`BuildRoomShell`),
and 1.8 x 2.7 m for a 1.6 m wide corridor (`BuildCorridor`). So the area reaches 0.1 m under every wall and fully
under the beds. PR #18 undoes a bad landing at runtime, but the user can still aim there.

Keep the solid floor cube as it is (dropped items need it), take the `TeleportationArea` off it, and add a separate
`TeleportArea` object with thin boxes (2 mm high) only where people may stand. `BuildTeleportArea` in
`Assets/Editor/Sana/TraumaBaySceneBuilder.cs` does exactly this and can be copied. World metres, computed 0.3 m clear of
every solid collider:

| Area | x | z |
|---|---|---|
| Aisle | -0.30 to 0.30 | -2.30 to 0.35 |
| Entrance strip, beside P2 | -0.60 to 2.40 | 0.36 to 0.90 |
| Beside P1 (left of the tutorial stand) | -2.40 to -1.84 | 0.50 to 0.90 |
| Triage Bay door to corridor | -0.30 to 0.30 | 0.90 to 1.60 |
| Corridor | -0.50 to 0.50 | 1.60 to 3.60 |
| Trauma Bay door | -0.30 to 0.30 | 3.60 to 3.95 |

### M3. No room to stand beside P3 and P4
With 0.3 m clearance, which PR #18's guard already enforces:
- P3 and P4, wall side: a strip only 4 cm deep. Curtain side: nowhere.
- P1 and P2, curtain side: nowhere.
- The **left wrist**, where the tag goes, faces the curtain for P1 and P4. From the aisle it is about 1.2 m away.

Shrinking the floor alone will not fix this. One option: make the Triage Bay 0.4 m deeper at the back
(`TriageDepthZ = 5.0f`, `TriageCenter.z = -1.3f`). The door wall and corridor stay where they are, and P3 and P4 get a
0.44 m deep standing strip. P1's and P4's wrists still need the curtain moved or a headset check that they can be
reached. Ayesha would need to re-run Room Extras and the bakes.

## Musab (PR #18)
1. **`ComfortRig.BodyBlocked` checks the rig's position, not the head's.** If the user has physically stepped away from
   the rig centre, it can refuse a good teleport or miss a bad one, because XRI lands the **head** on the target. Computed for
   the strip beside the Trauma Bay patient: 0.2 m off centre refuses about 33% of good landings, 0.3 m about 49%.
   Use the camera's x/z.
2. **The step panel and the ending screen overlap.** On completion the "STEP 6" panel shows for 14 s, 1.3 m ahead and
   following the head. It sits behind Sana's ending screen (1.1 m, fixed in place) and sticks out about 5 degrees on each side.
   If the user steps back, the panel is the nearer one and covers the lower half of the summary. Suggest not showing
   it once `procedureStatus` is `Completed`. The wrist guide is not a problem: it only shows when looked at.
3. `DressingHint` and the 1.5 s override are no longer needed once Sana's branch is merged. They do no harm: both
   messages use the same panel and Sana's text is the one shown.
4. Dropped cotton balls are not brought back by `ItemRespawner` (they are not Instruments). There are three.

## Sana: what changed
- **Release window 1.5 s**: `WoundDressing` default, `TraumaBayPropsBuilder` and the saved `WoundSite.prefab`.
- **"Clean the wound first before applying the bandage."** on Musab's step panel (`StepPanelLink.cs`), when a bandage
  in the hand, or just let go of, reaches the dirty wound, and again if it is let go there. It goes away after 6 s or as
  soon as the wound is clean. English only: the project has no Urdu text or language switch to plug into.
- **Bed**: the solid box now ends at the top of the sheet (0.81 m, was 0.80) and the pillow is solid. The bandage
  is thinner than the sheet, so it used to lie hidden underneath it.
- **Teleport area** in the Trauma Bay: the doorway, in front of the bed and beside the patient's right arm.
- `Test_Sana`: 15 degree snap turn in its builder, same teleport area.

The prefabs and scenes already hold these values, so **no rebuild is needed**. If Sana's builder is run anyway, run
Finish > 1. Room Extras and the bakes after it.

## Headset test list
Merge this branch and Maheen's layer fix (M1) first. Mark each one pass or fail.

- [ ] App starts; the welcome and step panels appear and are readable.
- [ ] Raising the left hand shows the wrist guide; red, yellow and green rules are readable.
- [ ] Snap turn moves about 15 degrees per flick. Pushing a stick forward aims a teleport; there is no walking.
- [ ] Standing and seated: patients look life-size on their beds.
- [ ] Teleport works in the Triage Bay, corridor **and into the Trauma Bay**.
- [ ] Aim at walls, beds, trolley and bin: the landing is refused, and you never see over a wall.
- [ ] From the Trauma Bay work strip you can reach the trolley, the wound and the bin.
- [ ] Pick up and drop each instrument; it comes back.
- [ ] Drop the bandage on the sheet, pillow and (after A1) each part of the patient. It stays visible on top.
- [ ] Hold the bandage to the dirty wound: the clean-first message appears and is readable. Let go: it shows again.
- [ ] Carry other tools near the wound: no clean-first message.
- [ ] Clean the wound while the message is up: it disappears.
- [ ] Leave a bandage on the dirty wound and clean around it: it must **not** apply itself.
- [ ] Pick it up and let go over the clean wound: it snaps on. Try ten times, including slow releases.
- [ ] Hold it 10 cm above the clean wound and let go: it should drop and snap on.
- [ ] Used cotton released over the bin is disposed of once.
- [ ] Completion fires once and the ending screen shows the full summary.
