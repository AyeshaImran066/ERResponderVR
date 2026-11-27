# Trauma Bay Week 2: Unity run sheet (for Ayesha)

Week 2 adds the instrument interactions: gloves, forceps jaws, clamping cotton, dipping it in pyodine,
and cleaning the wound. **Nothing here has been opened in Unity yet.** Sana's laptop can't run the Editor.

The scripts were compile-checked offline against the Unity engine DLLs, with stand-ins for the XR
Interaction Toolkit (XRI) types, because the XRI package source isn't on Sana's machine. A real compile
in 6000.3.24f1 is still the first check.

Branch: `feature/sana-trauma-bay` · Unity **6000.3.24f1 exactly** · XRI 3.3.2

## What changed

| Area | Files |
|---|---|
| New runtime scripts (namespace `ERResponder.TraumaBay`) | `Assets/Scripts/TraumaBay/*.cs` |
| Sana's builders (wire the scripts into the prefabs and scene) | `Assets/Editor/Sana/*.cs` |
| Not touched | `Assets/Scripts/Instruments`, `Assets/Scripts/UI`, `Assets/Scripts/Rig`, `Assets/Editor/Musab`, ER_Persistent, Maheen's scenes, the hand prefabs |

## 1. Compile

Open the project and wait for the import to finish. The Console must have **no compile errors**.
If there are errors in `Assets/Scripts/TraumaBay` or `Assets/Editor/Sana`, send Sana the full text.
Please don't fix errors in other people's files.

These XRI 3.3.2 calls couldn't be checked against the package source, so a compile error is most likely here:

| API | Used in |
|---|---|
| `XRBaseInputInteractor.activateInput` (an `XRInputButtonReader`) and `.ReadValue()` | `ForcepsJaws.ReadSqueeze` |
| `XRGrabInteractable.deactivated` with `DeactivateEventArgs` | `ForcepsJaws.OnEnable` |
| `XRSimpleInteractable` in `UnityEngine.XR.Interaction.Toolkit.Interactables` | `GloveWearable`, `TraumaBayInstrumentBuilder` |
| `XRBaseInteractable.interactionManager` and `XRInteractionManager.SelectExit(IXRSelectInteractor, IXRSelectInteractable)` | `GloveWearable.CancelSelection` |
| `SelectEnterEventArgs.interactorObject.transform` | `GloveWearable.OnSelectEntered` |

## 2. Rebuild

**Tools > ER Responder > Sana > 0. Build All (Trauma Bay)**. This was "(Trauma Bay Week 1)" before Week 2; it's the same builder.

It rebuilds every Sana prefab, ER_TraumaBay (its GUID is checked) and Test_Sana. The Console should
show `[Sana] Build All (Trauma Bay): PASS ...`, and `Logs/SanaBuildReport.txt` should start with
`Result: PASS`.

New checks in the report:

- `Forceps: ForcepsJaws with both arms, Hinge and Tip assigned`, `Forceps: jaw arms are two different parts...`, `Forceps: ForcepsClamp with its ClampPoint`
- `CottonBall: CottonBall component with a soaked material`, `CottonBall: visual child assigned...`, `CottonBall: is not an Instrument`
- `Gloves: XRSimpleInteractable`, `Gloves: GloveWearable with a glove material`
- `PyodineBowl: DipZone has PyodineDipZone using its trigger box`
- `WoundSite: ...` (3 checks), and `has prefab instance WoundSite` in both scenes

The new assets are:
- 5 materials in `Assets/Materials/TraumaBay`: CottonPyodine, CottonUsed, WoundRaw, WoundCleaned, WoundMarker.
- `Assets/Prefabs/Environment/TraumaBay/WoundSite.prefab`.
- In ER_TraumaBay, `TraumaBay_Root/Patients/Wound/WoundSite`, on the bed sheet at room-local (0.22, 0.811, 0.45).

Running **Validate Only** before Build All fails on the Week 2 checks. That's expected for prefabs built in Week 1.

## 3. Manual tests in Test_Sana (Play, XR Device Simulator)

Simulator keys:
- **Left Shift** / **Space** select the left / right controller, and the mouse moves it.
- **G** is grip.
- **Left mouse** is trigger.

**A. Gloves**

The gloves are never carried. Gripping them selects them, which puts them on, and the pair disappears while worn.

- [ ] Move a hand onto the gloves on the trolley and press **G**. The gloves disappear, **both** hands turn glove blue (GloveNitrile), and you hear a click and feel a short pulse.
- [ ] Release G and move around. Both hands stay blue, and the fingers still curl with grip and trigger.
- [ ] Out of reach: point at the gloves from more than about 0.5 m with the ray and press G. Nothing happens, and the gloves don't stay selected (no lasting highlight or held ray). Release G, move the hand onto the gloves and press G again: they go on.
- [ ] Removing the gloves. There's no in-game gesture yet (deferred to Week 3).
  1. In Play mode, select the Gloves object in the Hierarchy.
  2. On the **Glove Wearable** component, open the ⋮ menu and choose **Remove Gloves**.
  3. Both hands go back to skin colour, and the pair reappears at its starting place on the trolley.

**B. Forceps jaws**
- [ ] At rest on the trolley, the two arms are open, spread sideways (in the trolley plane) by 5° each, so the tips are about 2.5 cm apart.
- [ ] Grab the forceps with **G**. They're still held at the grip with the tips forward, as in Week 1.
- [ ] Hold the **left mouse button**. The arms close smoothly, hinged at the back, until the tips meet: closed at −0.6° per arm, leaving a gap of about 0.07 mm with no crossing. Release it, and they open smoothly.
- [ ] Release G while the trigger is held. The forceps drop and the jaws spring open.
- [ ] The arms only rotate. Nothing stretches, the arms never cross, and they don't open wider than at rest.

**C. Clamping cotton**
- [ ] Hold the forceps with the tips touching a cotton ball, then pull the trigger. The ball snaps between the jaw ends, there's a light haptic tick, and the arms stop slightly open (1.5°) against the ball.
- [ ] Move the forceps around, slowly and quickly. The ball stays between the jaws, and it doesn't push the forceps or flick the other cotton balls away.
- [ ] Release the trigger with the ball in the air. It drops and lands on the tray or floor without shooting away.
- [ ] **Release while pressing the ball into a surface.** Rest the clamped ball on the mattress or trolley (or press it into the bottom of the bowl), then release the trigger. The ball should settle out gently, moving at most about 2 cm, and never jump.
- [ ] Drop a ball on top of the forceps lying on the trolley. After about 3 s at most, it rests on them instead of falling through.
- [ ] Close the jaws with no cotton nearby, then move to a ball while still closed. Nothing is picked up until you open and close again (one attempt per squeeze).
- [ ] Only one ball can be held at a time.

**D. Pyodine dipping**
- [ ] With a dry ball clamped, lower the tip into the bowl and hold it there for about half a second. The ball turns brown (CottonPyodine).
- [ ] Dip it again or keep it in the bowl. Nothing more happens: no flicker, no repeated haptics.
- [ ] Drop a dry ball into the bowl. It stays white, because only cotton held in the forceps soaks.
- [ ] To change the dipping area, resize the **BoxCollider** on `PyodineBowl/DipZone`. To change the time, use **Soak Seconds** on its PyodineDipZone.

**E. Wound**
- [ ] The wound is a dark red oval with a grey ring on the bed sheet, near the stand point.
- [ ] Touch it with a **dry** clamped ball. The ring flashes red, you hear a buzz and get a double haptic buzz. Nothing else changes.
- [ ] Touch it with a **soaked** ball. The ring turns green. After about 0.3 s there's a click and a haptic pulse, the ball goes darker (CottonUsed), the wound turns lighter (WoundCleaned) and the ring disappears.
- [ ] **Two dabs.** On the WoundSite, set **Required Dabs = 2** (in Play mode, before touching it). This is the test for the fix to an earlier bug, where the wound warned straight after a good dab.
  - [ ] Dab with a soaked ball. You get a click and pulse, and the ball turns Used. There must be **no** red flash or buzz while the ball is still on the wound, and the wound stays red.
  - [ ] Lift that used ball off and touch the wound again. Now you get the red flash and buzz. It doesn't count.
  - [ ] Dab with a second, fresh soaked ball. The wound is cleaned.
- [ ] No console errors at any point.

**F. Integration**
- [ ] Open `ER_Persistent` and press Play. The Trauma Bay loads, and tests A to E work with the persistent rig's hands.
- [ ] **Window > General > Test Runner > PlayMode > Run All**. The smoke test passes.

**G. Does the cotton lag behind the tip? (needs the headset)**

`ForcepsClamp` moves the ball's visual in `LateUpdate` and in `Application.onBeforeRender`. XRI also moves held
objects just before rendering. Whether XRI's update runs before or after Sana's isn't known: the XRI source
isn't available to check, so nothing was changed based on a guess.

- [ ] On a headset, clamp a ball and move the forceps quickly side to side. If the ball visibly trails or
      wobbles relative to the jaw tips (a lag of about one frame, a few mm at speed), tell Sana. If it
      stays locked to the tips, no change is needed.
- [ ] In the simulator this usually won't show, so only the headset result counts.

## 4. Things to send back to Sana

1. Which way the arms open: they should open sideways (apart), not up and down. If not, say which way.
2. Where the ball sits: between the jaw ends, or too far forward or back. This is `ClampPointBehindTip` (6 mm) in `TraumaBayInstrumentBuilder.cs`.
3. How the clamped ball looks. At 1.5° the arms sink about 7 mm into each side of the 2.5 cm ball, which reads as "squeezed". If it looks wrong, try these together in Play mode: **Clamped Arm Angle 2.5** and **Clamp At 0.45** on ForcepsClamp. 2.5° sinks about 4.5 mm, and clamping at 0.45 (where the arms are already at about 2.5°) stops the arms jumping open when the ball is caught.
4. Whether the dip is easy to hit, or the DipZone needs to be taller.
5. The wound position on the bed. It's provisional until there's a patient model, and lives in `TraumaBayLayout.WoundPosition`.
6. The result of test G.
7. `Logs/SanaBuildReport.txt`, and any Console warnings that start with `[ForcepsJaws]`, `[GloveWearable]` or `[WoundSite]`.

## 5. Known limits, deferred to Week 3 or needing agreement

- **Taking gloves off in the game** (for example by putting a gloved hand into the bin's `DisposalZone`, without the pair coming back) isn't built yet.
- **Throwing away used cotton** in the bin isn't built yet; the `DisposalZone` still has no script.
- **Wrong-step messages** (`WoundSite.onWrongStep`) aren't shown anywhere yet. Showing them in the bedside box needs Musab's `BedsideUIBinder` to listen to them, which is his file and needs his agreement.
- Session data, scoring and the ending screen are Week 3.
- The open arm tips reach about 7.6 mm past the forceps' box collider on each side.
  - The collider is sized to the closed model and wasn't widened, because a wider box would change how the forceps rest, are grabbed, and push cotton.
  - On the trolley as laid out, the open tips touch nothing: the nearest item, a cotton ball, is about 2.5 cm away.
  - If the forceps are rolled onto their side against a surface, the open tips can clip into it visually.

## 6. Committing

Sana commits the scripts. After the Unity run, commit the generated assets from the same Sana paths as in Week 1, plus:
- `Assets/Scripts/TraumaBay.meta` and `Assets/Scripts/TraumaBay/*.meta`
- the 5 new `.mat` files and their `.meta` files
- `Assets/Prefabs/Environment/TraumaBay/WoundSite.prefab` and its `.meta`
- the rebuilt prefabs and scenes
