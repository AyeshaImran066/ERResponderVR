# Quest 2 feedback: cross-team fixes

Follows `QUEST2_FIX_HANDOVER.md`. The items it listed for Ayesha, Maheen and Musab are now implemented on
`feature/sana-trauma-bay`, except the points under "Not fixed". **Where the two files differ, this one is current.**

Checked by reading code, parsing the saved scenes and prefabs, and an offline compile. **Not opened in Unity, not tested
on a headset.** The logic of `PatientBodyColliders` was also run in a small simulation outside Unity, which is not a Unity test.
The saved assets already hold the new values: no builder has to be run.

## What changed, by owner

### Ayesha
| File | Change |
|---|---|
| `Assets/Prefabs/Patients/PatientAvatar.prefab` | New child `Colliders`: 11 solid shapes (torso, legs, feet, neck, head, arms, hands). No Rigidbody |
| `Assets/Editor/Ayesha/AyeshaBuilder.cs` | `BuildBodyColliders` builds the same shapes; menu 6 now also applies the rig settings in place |
| `Assets/Editor/Ayesha/VisualUpgrade.cs` | Rebuilds those shapes after the visual upgrade |
| `Assets/Scripts/Patients/PatientBodyColliders.cs` (new) | Keeps the sockets working, see below |
| `Assets/Editor/ERSceneBuilder.cs` | New `ConfigureRig`: 15 degree turn, Device tracking, 1.6 m eye height |
| `Assets/Scenes/ER_Persistent.unity` | The same three values on the rig. Nothing else touched |

**Why the extra script.** XRI makes an instrument a free physics object the moment the hand lets go, before its socket takes
it. The cuff, oximeter and stethoscope sit partly inside the body, so solid shapes would push them away. While a
socket on the patient hovers or holds an instrument, that instrument ignores the body. This includes the wound.

It uses no events. Before every physics step it asks the sockets what they hover and hold, reads each pair's real state
and corrects it. So a pair cannot stay ignored after a missed event, or after an instrument, socket or patient was switched
off and on. It does not rely on Unity resetting pairs. One gap is left: if this component itself is disabled **and** an inactive
instrument is switched on meanwhile, that pair waits until the component is enabled again. Nothing in the project does that.

**Why a separate child.** The visual upgrade deletes the children of `Body`, and breathing scales `Torso`. The shapes do not
breathe with the chest; the difference is a few millimetres.

**Eye height** is unchanged and still needs a headset decision: see "Camera height" below.

**Use menu "Ayesha > 6. Add Systems to ER_Persistent" to re-apply rig settings.** "2. Build Rig And Scenes" starts from an
empty scene and drops the occlusion link and `SessionLogWriter`, as it did before.

### Maheen
| File | Change |
|---|---|
| `Assets/Editor/Maheen/MaheenRoomsBuilder.cs` | Floor is solid only; new `BuildTeleportArea` with the standing areas in `MaheenLayout` |
| `Assets/Scenes/ER_TriageBay.unity`, `ER_Corridor.unity` | `TeleportationArea` moved from `Floor` to a new `TeleportArea` object, on layer 31 "Teleport" |

Every area is at least 0.3 m from every collider and from the sink cabinet, which is visible but has no collider. None overlap.
One exception: the strip beside P2 (x 1.05 to 1.70, z 0.36 to 0.46) is 0.14 m from the cabinet, so that the penlight reaches P2's eyes.
Thin wall fittings (handrails, skirting, hand sanitiser) are 0.2 to 0.28 m away. Walls, lights, bakes and furniture are untouched.

### Musab
| File | Change |
|---|---|
| `Assets/Scripts/Comfort/ComfortRig.cs` | The teleport guard checks the floor under the head, where XRI puts the user, instead of the rig centre |
| `Assets/Scripts/Comfort/StepHud.cs` | No step message once the procedure is complete and the ending screen is on. Warnings still show |

## Not fixed: needs a decision
1. **Room beside the beds.** There is no 0.3 m clear place to stand on the curtain side of any bed, or on the wall side of
   P3 and P4 (a 4 cm strip). The left wrist of P1, P3 and P4 is about 1.2 m from the nearest standing area. Making the room
   0.4 m deeper, as suggested earlier, moves walls and needs new bakes, so it was not done. A smaller option is to
   make the curtains non-solid (`solid: false` for the pleats in `RoomFinishing.cs`): that opens a 0.15 m deep strip beside P1 and
   P2 and 0.1 m beside P3 and P4, 0.1 m off the curtain, without new bakes. Try reaching the wrists on the headset first.
2. **Beside P2's head.** The bed and the sink cabinet are only 0.55 m apart, so 0.3 m clearance on both sides cannot fit. The
   strip there keeps 0.31 m to the bed and 0.14 m to the cabinet. Moving the cabinet would be the clean solution.
3. **README** still describes a 45 degree turn and walking with the left stick.

## Camera height: what we know, and the test that decides it

**Now:** Device tracking with a 1.6 m offset, set in the rig and checked once a second by `ComfortRig` (written only if
something changed it, never added up). Device is OpenXR LOCAL space: heights are measured from where the headset was
when tracking started or was last recentred.

| User | View height | Virtual floor |
|---|---|---|
| Stands, about 1.6 m eye height | about right | about right |
| Sits from the start | 1.6 m, patients look normal | about 0.4 to 0.5 m below the real floor |
| Starts seated, then stands | about 2.1 m, too tall | too low |
| Starts standing, then sits | about 1.1 m, patients look large | right |

**Floor tracking is the only mode that keeps the floor aligned and the scale right through posture changes.** But a seated
user then really looks from about 1.15 m, over a 0.8 m bed. Unity's OpenXR manual says the unspecified mode already
uses the floor (Stage) space where it can, so that is probably what the rig did when testers said patients looked too
large. Switching could bring the complaint back. A raised view and an aligned floor cannot both be had while seated,
so this is a choice for the team, made on the headset. **The code was left as it is.**

**Known risk of Device mode here:** OpenXR 1.17 fixed a wrong tracking origin when the headset is put on after the app starts.
The project uses 1.16.1, so start the app while already wearing the headset, and test the other way once.

**Test A, as it is now.** For each row, look at P2 from the aisle, then touch the real floor with a controller:
- [ ] Start standing. Start seated. Start seated and stand up. Start standing and sit down.
- [ ] After each change, hold the Meta button to recentre. Does the height come back to normal?
- [ ] Put the headset on only after the app has started. Is the height right?
- [ ] Note: does P2 look life-size, and how far is the virtual floor from the real one?

**Test B, floor tracking, on a throwaway local copy.** In `ComfortRig.Apply`, comment out the three lines under
`if (m_Origin != null)` that set `RequestedTrackingOriginMode` and `CameraYOffset`; otherwise they undo the next step within a second. On the rig
in `ER_Persistent` set **Tracking Origin Mode = Floor**. Set the floor level in the Quest boundary first. Repeat test A.
- [ ] If patients look right standing **and** seated: make Floor permanent (the rig, `ERSceneBuilder.ConfigureRig`, and remove
      those `ComfortRig` lines).
- [ ] If only standing looks right: either keep the current setup for seated use, or ask users to stand.

## Version risks
The offline compile used Unity 6000.6, XRI 3.6.1 and OpenXR 1.18; the project uses 6000.3.24f1, XRI 3.3.2 and OpenXR 1.16.1.
XR Core Utils is the same version (2.6.0). From XRI's changelog:
- **Instruments taken off a socket may not fall.** XRI 3.4.0 fixed a fault, present since 3.2.0, where an object first grabbed by
  a socket did not get its physics settings back when dropped. 3.3.2 may have it. It is not caused by these changes. Test it below.
- In 3.3.x, destroying the Interaction Manager does not end hovers and selections. `PatientBodyColliders` does not
  depend on that.
- Nothing in the changelog after 3.3.0 changes teleport areas, interaction layers, or the socket calls used here.

## Unity checks (Ayesha)
- [ ] Open in 6000.3.24f1: no compile errors, no missing scripts.
- [ ] `PatientAvatar`: the `Colliders` outlines match the body. `PatientBodyColliders` is on the same object.
- [ ] `TeleportArea` in all three rooms: interaction layer is **Teleport**; boxes lie on free floor. Floors have only a collider.
- [ ] `ER_Persistent`: Turn Amount 15, tracking mode Device, Camera Y Offset 1.6.
- [ ] Sana > Validate Only, then the PlayMode tests (`PersistentSceneSmokeTest`, `AyeshaFeaturesTest`, `FullFlowTest`).
- [ ] **Collisions after switching off and on** (Play mode; cannot be done in the headset): put the oximeter on P1's finger and
      switch its GameObject off in the Inspector. Move it above P1's chest and switch it on. It must rest on the chest, not
      fall through. Put it back on the finger: it still snaps on. Repeat with the patient's `Colliders` object switched off and on.
- [ ] Do not run any Build All.

## Headset sequence
**Moving**
- [ ] Welcome and step panels are readable. One flick turns about 15 degrees. No walking.
- [ ] Teleport along the aisle, to the door side of P1 and P2, through the corridor, into the Trauma Bay and back.
- [ ] Aim at walls, beds, trolleys, curtains, the sink cabinets and the bin: refused.
- [ ] Take a real step sideways, then teleport next to a bed several times: good spots are accepted.
- [ ] Do camera height tests A and B (above).

**Patients**
- [ ] On each patient: oximeter, cuff, stethoscope and tag snap on when let go, stay, and come off again.
- [ ] The same when letting go with the instrument pushed into the body.
- [ ] Can you reach the left wrist of P1, P3 and P4?
- [ ] **P2 left wrist:** teleport to the narrow strip between P2's bed and the sink cabinet and put the tag on P2's left
      wrist. It is about 0.5 m away. Note whether the strip (0.65 x 0.10 m) is easy to aim at.
- [ ] **P2 eyes:** from the right end of that strip, hold the penlight above P2's eyes until the pupil check counts. P2's pupils
      stay wide. The penlight works within 0.6 m, so the hand reaches out about 0.3 m. Try it seated too. Does the cabinet
      behind you get in the way?
- [ ] Penlight on P1 from beside the head: the pupils shrink.
- [ ] **Re-grab:** take each instrument off its socket, let go, pick it up again and put it back. It snaps on each time.
- [ ] Take each instrument off its socket and drop it: it must **fall**, not float.
- [ ] Pull an instrument off and let go again within a second, close to the body: it must not be flung away.
- [ ] Drop a tool on the chest, legs, arm and head: it rests there and can be picked up.

**Trauma Bay**
- [ ] Bandage dropped on patient, sheet and pillow stays visible.
- [ ] Bandage to the dirty wound: "Clean the wound first before applying the bandage." appears. Let go: it shows again and
      the bandage rests on the arm without being flung away.
- [ ] Clean the wound with the bandage lying beside it: the message goes and the bandage does **not** apply itself.
- [ ] Pick it up and let go over the clean wound, ten times, some slowly: it snaps flat and stays.
- [ ] Used cotton over the bin disappears once.
- [ ] On completion only the ending screen shows; step back and nothing covers it. Restart begins a fresh session with
      step messages again.

**Full run, one session, no restart**
- [ ] 1 practice block; 2 pupils of P1 and P2; 3 readings and tags on all four patients; 4 walk to the Trauma Bay;
      5 gloves, clean, dispose and dress; 6 ending screen. The step panel and wrist guide follow each step, and the summary
      matches what was done.
