# Trauma Bay Week 3: Unity run sheet (for Ayesha)

Week 3 finishes the Trauma Bay procedure: throwing the used cotton in the clinical waste, applying the dressing,
recording the session (SessionData) and showing an ending screen. **Nothing here has been opened in Unity yet.**
Sana's laptop can't run the Editor.

Offline compile check: `Assets/Scripts` and `Assets/Editor` both compiled with **0 errors** against real Unity
6000.6 engine DLLs and real **XRI 3.6.1** assemblies, found on Sana's machine from another project. They were
compiled outside Unity, and Unity was never opened. These are newer than the project's **6000.3.24f1 / XRI 3.3.2**,
so a real compile in 6000.3.24f1 is still the first check.

Branch: `feature/sana-trauma-bay` · Unity **6000.3.24f1 exactly** · XRI 3.3.2

## What changed

| Area | Files |
|---|---|
| New runtime scripts, `ERResponder.TraumaBay` | `ClinicalWasteZone`, `BandageDressing`, `WoundDressing`, `TraumaBayProcedure`, `ProcedureEvents` |
| New runtime scripts, `ERResponder.Session` (new folder `Assets/Scripts/Session`) | `SessionSettings`, `SessionRecord`, `SessionData`, `SessionEndScreen` |
| Changed Week 2 scripts (behaviour kept) | `CottonBall` (disposed flag), `ForcepsClamp` (static release event, won't re-clamp disposed cotton), `WoundSite` (cotton must touch the surface) |
| Sana's builders | `Assets/Editor/Sana/*.cs` |
| Not touched | Everything of Ayesha's, Maheen's and Musab's: `Assets/Scripts/Core`, `Instruments`, `UI`, `Feedback`, `Patients`, `Triage`, their editor folders, `ER_Persistent`, `ER_TriageBay`, `ER_Corridor`, the hand prefabs, the patient profiles |

All new `.cs` files and the `Assets/Scripts/Session` folder already have `.meta` files with fixed GUIDs.

## The procedure

```
gloves on -> clamp cotton with the forceps -> soak it in the pyodine bowl -> dab the wound (cleaned)
          -> release the used cotton over the clinical waste bin (disposed) -> apply the dressing (complete)
```

| Step | Component (where) | What makes it happen | Event |
|---|---|---|---|
| Gloves on | `GloveWearable` (Gloves) | Grip on the gloves | `onWorn` |
| Clamp | `ForcepsClamp` (Forceps) | Trigger with the tip on a cotton ball | `onClamped` |
| Soak | `PyodineDipZone` (PyodineBowl/DipZone) | A clamped dry ball held in the bowl for 0.4 s | `onSoaked` |
| Clean | `WoundSite` (Patients/Wound/WoundSite) | A clamped soaked ball **touching** the wound for 0.3 s | `onDabbed`, then `onCleaned` once |
| Dispose | `ClinicalWasteZone` (WasteBin/DisposalZone) | Releasing the trigger with the ball's centre inside the disposal box | `onDisposed` once per ball |
| Dress | `WoundDressing` + Musab's `InstrumentSocket` (WoundSite/DressingSocket) | Letting go of the bandage over the **cleaned** wound | `onApplied` once |
| Complete | `TraumaBayProcedure` (TraumaBay_Root/Procedure) | The dressing applied | `ProcedureEvents.procedureCompleted` once |

**Only "clean before dressing" is enforced.** The dressing socket stays switched off (`socketActive = false`)
until `WoundSite.isCleaned`. `TraumaBayProcedure.Complete()` checks it again.

Gloves and disposal are recorded and shown on the ending screen, but they don't block the dressing. That way a
cotton ball dropped on the floor can't leave the user stuck. The **procedure timer** starts at the first
Trauma Bay action (gloves on or a ball clamped). It uses `Time.time`, so it stops while the pause menu is open.

### Disposal rule (deterministic)

The cotton is disposed of only if the forceps **let go of it** with its centre **inside** the DisposalZone box,
checked once at that moment:

- The box now runs from 5 cm above the bin floor to 12 cm above the rim. Letting go just over the opening counts.
- A ball let go outside the box is never disposed, even if it then rolls or falls into the bin.
- Holding a ball over the bin does nothing until the trigger is released.
- Each ball is disposed of once. It's hidden (`SetActive(false)`) at the end of that frame, never destroyed, and
  the forceps can't pick it up again.
- By default any cotton ball counts. Tick **Only Used Cotton** on ClinicalWasteZone to accept used ones only.

### Dressing

The bandage snaps when the hand lets go of it near the wound, with the same "snap on release" rule as the patient
sockets. It goes on pad side down. The pad is the model's `Contact` empty, and it sits 0.4 mm above the wound
surface, along the wound's long axis. The socket's hover preview shows that pose before you let go.

**Only an intentional application counts.** XRI keeps tracking whatever lies inside the socket's trigger, even
while the socket is off. Without a guard, a bandage dropped on the wound *before* cleaning would snap on by itself
the moment the wound became clean. `WoundDressing` is therefore registered on the socket as an XRI **select and
hover filter**. The Interaction Manager asks it before every hover and selection
(`XRInteractionManager.IsSelectPossible` → `IXRSelectInteractor.CanSelect`), so a resting bandage is never selected
at all. The filter lets a bandage through only:
- while a hand is holding it (for the hover preview and the green outline), or
- within **Release Window Seconds** (1.5 s, real time; 0.5 s was too strict on Quest controllers) after a hand let go of it, recorded by
  `BandageDressing.lastHandReleaseTime`, and only if that release came **after** the socket was switched on.

A bandage the socket already holds always passes. Otherwise XRI, which re-checks the filter every frame, would
drop it before it's fixed in place.

The frame after the snap, the bandage is fixed in that exact pose:
- It's re-parented under the WoundSite.
- Its XRGrabInteractable is turned off, so it can't be grabbed or applied again.

Bringing the bandage to the wound **before** it's clean gives a red outline, a buzz, a double haptic buzz and
`WoundDressing.onWrongStep` (*"Clean the wound first before applying the bandage."*). That message also shows on Musab's
floating step panel (see QUEST2_FIX_HANDOVER.md). Neither it nor Week 2's `WoundSite.onWrongStep` is shown in a bedside
box: that needs Musab's binder.

## SessionData

| Piece | What it is |
|---|---|
| `SessionSettings` (ScriptableObject, `Assets/Data/Session/SessionSettings.asset`) | Static config: scenario name, **Trauma Bay patient** (a `PatientVitalsProfile`), show ending screen, screen distance, log summary. Created by the builder the first time with **Patient_P1** ("deep cut on the forearm"); that's provisional, so change it in the Inspector if another patient is meant. |
| `SessionRecord` (plain C#) | Runtime results only: start/end (`Time.time` and wall clock), patient id and vitals, triage tags (latest per patient, with expected tag and vitals), pupil checks, procedure status/start/end, steps, cotton counts, wrong steps. Created fresh per session, so it can be saved with `JsonUtility.ToJson`. |
| `SessionData` (MonoBehaviour) | Owns the record. Listens to Ayesha's `SessionEvents` (`triageTagged`, `triageCleared`, `pupilsChecked`) and to `ProcedureEvents`. Ends the session once, on procedure completion, then raises `SessionData.sessionEnded`. |
| `SessionEndScreen` | World-space canvas in `TraumaBay_Root/Procedure/EndScreen`, hidden until `sessionEnded`, then shown **once** about 1.1 m in front of the head. Shows the status, procedure time, session time, patient and vitals, gloves, used cotton disposed, wrong steps and triage tags. It uses legacy UI Text like the pause menu. It has no buttons; the footer points to the pause menu (Restart / Quit). |

**Lifecycle**

- There's **one SessionData per play session**. It belongs in `ER_Persistent/Systems`. If no open scene has one,
  `TraumaBayProcedure` creates it in `Start` (in the active scene, so ER_Persistent), and the Console logs
  `[SessionData] None in the open scenes; created one`. So it works without changing ER_Persistent.
- The first SessionData to wake up wins. Any other copy logs a warning and removes itself, so additive loads
  can't create duplicates.
- It's **not** DontDestroyOnLoad. The rooms load additively and the scene never changes. The pause menu's
  Restart reloads ER_Persistent, and that must start a **fresh** session.
- Reading it from anywhere: `SessionData.current` gives the `SessionRecord`; `SessionData.sessionEnded` is the end event.

**Optional, for you (ER_Persistent is your scene):** add an empty `SessionData` GameObject under
`ER_Persistent/Systems`, add the **Session Data** component, and set **Settings** to
`Assets/Data/Session/SessionSettings.asset`. Do this after Build All has created the asset. Nothing breaks if you
don't, but then the README's "ER_Persistent: ... SessionData" is true only at runtime.

## 1. Compile

Open the project and wait for the import to finish. The Console must show **no compile errors**.
If there are errors in `Assets/Scripts/TraumaBay`, `Assets/Scripts/Session` or `Assets/Editor/Sana`, send Sana the
full text. Please don't fix errors in other people's files.

These calls were checked against XRI **3.6.1**, not 3.3.2. A compile or behaviour difference is most likely here:

| API | Used in |
|---|---|
| `XRSocketInteractor.socketActive` (get/set) and its serialized field `m_SocketActive` | `WoundDressing`, `TraumaBayPropsBuilder.AddDressingSocket` |
| `XRBaseInteractor.attachTransform` (set), `hoverEntered`, `hoverExited`, `selectEntered` | `WoundDressing`, builder |
| `IXRSelectFilter` / `IXRHoverFilter` (`UnityEngine.XR.Interaction.Toolkit.Filtering`), `XRBaseInteractor.selectFilters` / `hoverFilters` `.Add` / `.Remove`, `IsSelecting` | `WoundDressing` |
| `SelectExitEventArgs.isCanceled`, `interactorObject` | `BandageDressing` |
| Disabling an `XRGrabInteractable` while a socket holds it ends that selection | `BandageDressing.LockInPlace` |

## 2. Rebuild

Run **Tools > ER Responder > Sana > 0. Build All (Trauma Bay)**. The Console should show
`[Sana] Build All (Trauma Bay): PASS ...`, and `Logs/SanaBuildReport.txt` should start with `Result: PASS`.

New checks in the report:

- `WasteBin: DisposalZone has ClinicalWasteZone using its trigger box`, `WasteBin: disposal area from 0.05 m to 0.54 m ...` (or 0.55, depending on rounding)
- `WoundSite: DressingSocket is an InstrumentSocket for the Bandage on the Wound ...`, `WoundSite: WoundDressing with its WoundSite ...`, `WoundSite: dressing socket has a trigger sphere`
- `Bandage: BandageDressing with its Contact (pad face) assigned`
- Per scene: `has TraumaBay_Root/Procedure`, `has one TraumaBayProcedure`, `TraumaBayProcedure: ... assigned`, `has one SessionEndScreen ...`, `SessionEndScreen: body area 580 x 440 px, 22 px text, not truncated ...`, `Bandage instance has BandageDressing`
- `no SessionData in the room scene` (ER_TraumaBay), and `has one SessionData` (Test_Sana)

New assets:
- `Assets/Data/Session/SessionSettings.asset` (folder created by the builder).
- In both scenes: `TraumaBay_Root/Procedure` (TraumaBayProcedure, EndScreen).
- In `WoundSite.prefab`: `DressingSocket`/`DressingAttach`.
- In Test_Sana: `Systems/SessionData`.

**Validate Only** before Build All fails on the Week 3 checks. That's expected.

## 3. Manual tests in Test_Sana (Play, XR Device Simulator)

The simulator keys are the same as Week 2: **Left Shift** / **Space** select a controller, **G** is grip and
**left mouse** is the trigger. First repeat the Week 2 run sheet's sections A to D (gloves, jaws, clamping,
dipping). They must behave exactly as before.

**E. Wound (changed: real contact)**
- [ ] Hold a **soaked** ball 1–2 cm above the wound, not touching. The ring stays grey and nothing is cleaned.
- [ ] Lower it onto the wound. The ring turns green, and after about 0.3 s you get the click and pulse, the ball turns Used and the wound turns WoundCleaned. Same as Week 2.
- [ ] A **dry** ball hovering above the wound: no warning. Touching it: red flash and buzz, same as Week 2.
- [ ] The Week 2 **Required Dabs = 2** test still passes, with one change: to "lift that used ball off", move it
      **clear of the wound zone**, more than about 3 cm above the wound or off to the side, before touching again.
      Only then do you get the red flash. Lifting it just off the skin and touching again gives **no** warning.
- [ ] **Small movements after a dab** (Required Dabs = 2): dab with a soaked ball, then without moving away, wiggle
      the forceps up and down by about 1 cm so the ball leaves and touches the wound a few times. There must be
      **no** red flash, buzz or "used" message, and the dab still counts once.
- [ ] If touching is too hard to hit, raise **Contact Tolerance** on WoundSite (default 6 mm) and tell Sana the value.

**F. Cotton disposal**
- [ ] Carry the used ball over the yellow bin, inside the opening and up to about 10 cm above the rim, then release the trigger. It disappears, with a click and a short pulse. The Console shows nothing red.
- [ ] Release a ball **beside** the bin, outside the opening. It drops normally and is **not** disposed, even if it bounces in.
- [ ] Put the forceps tip into the bin while still clamping and wait. Nothing happens until you release.
- [ ] Release a second ball in the bin. Each ball is disposed of once.
- [ ] After a disposal, the forceps still clamp other balls normally.
- [ ] A dry ball released in the bin is also disposed of (default). With **Only Used Cotton** ticked on ClinicalWasteZone, it drops into the bin instead.

**G. Dressing**
- [ ] **Before cleaning**, pick up the bandage and bring it over the wound. The bandage flashes red, you hear a buzz and get a double haptic buzz. Let go: it does **not** snap and just falls.
- [ ] **No auto-apply.** Leave that bandage lying on or right next to the wound, then clean the wound by dabbing
      around it. When the wound turns clean, the bandage must **not** snap on: no preview, no green outline, no click,
      and the procedure doesn't complete. Then pick the bandage up and let go of it over the wound: now it snaps on
      (next test).
- [ ] After cleaning, bring the bandage over the wound. A preview of the bandage appears on the wound, pad side down, and the bandage gets a green outline.
- [ ] Let go. It snaps flat onto the wound with the pad down and the long side along the wound, with a click and a pulse. It doesn't drift, fall, or get thrown.
- [ ] Try to grab the applied bandage. You can't.
- [ ] Bring the forceps or the cotton near the wound while cleaning. No bandage warning appears (it only reacts to the bandage).

**H. Completion and ending screen**
- [ ] When the dressing goes on, the Console shows `[TraumaBay] Procedure complete in ...` once and `[SessionData] Session ended` once, with the summary.
- [ ] Ending screen layout: the canvas is 0.64 × 0.62 m, and the body area is 580 × 440 px with 22 px text that is
      never truncated. With four triage tags (in ER_Persistent), the last line, *Triage tags (...)*, is fully
      visible inside the dark panel and above the footer.
- [ ] The ending screen appears about 1.1 m in front of you, facing you and readable. It shows "Procedure complete", the procedure time, session time, Patient 1 (P1) with vitals, gloves, used cotton disposed, wrong steps and triage tags (none recorded in Test_Sana).
- [ ] It appears **once**: moving around or reopening the pause menu doesn't show a second copy.
- [ ] Open the pause menu (M) while doing the procedure, wait 10 s, then close it. The procedure time doesn't include those 10 s.
- [ ] Pause menu **Restart** after completion: the scene reloads, the screen is hidden, and a new session starts (`Session started` in the Console).

**I. Integration (ER_Persistent)**
- [ ] Press Play in `ER_Persistent` (without adding SessionData). The Console logs `[SessionData] None in the open scenes; created one` once, with no errors.
- [ ] Tag two Triage Bay patients, one correctly and one wrongly, then do the whole Trauma Bay procedure. The ending screen lists both tags, with the wrong one marked "(expected ...)".
- [ ] If you added SessionData to ER_Persistent/Systems: no "created one" message, and still only one SessionData.
- [ ] **Window > General > Test Runner > PlayMode > Run All**: `PersistentSceneSmokeTest` and `AyeshaFeaturesTest` still pass.

## 4. Things to send back to Sana

1. `Logs/SanaBuildReport.txt`, and any Console warnings starting with `[WoundSite]`, `[WoundDressing]`, `[BandageDressing]`, `[ClinicalWasteZone]`, `[TraumaBayProcedure]`, `[SessionData]` or `[SessionEndScreen]`.
2. Whether touching the wound is easy, and the **Contact Tolerance** you ended up with.
   Also whether a normal "let go over the wound" always snaps the bandage. If it sometimes doesn't, raise
   **Release Window Seconds** on WoundDressing (default 1.5 s) and tell Sana the value.
3. Whether the bin opening is easy to hit (the box is 22 × 22 cm, up to 12 cm above the rim).
4. A screenshot of the applied dressing. Is the pad side down, flat, and covering the wound?
5. A screenshot of the ending screen. Is the text readable in the headset?
6. Whether you want SessionData placed in ER_Persistent (your scene), or left to be created at runtime.

## 5. Known limits

- **XRI 3.3.2 vs 3.6.1.** The socket and disable behaviour above was read from the 3.6.1 source. For safety,
  `BandageDressing` re-applies its final pose for 3 frames after locking.
- **The patient is a profile, not a body.** There's still no patient model or `PatientVitals` in the Trauma Bay,
  so the patient comes from `SessionSettings.traumaPatient` (provisional: P1). The wound is still on the bed
  sheet (`TraumaBayLayout.WoundPosition`).
- **Wrong-step messages** aren't shown in a bedside box. That needs Musab's `BedsideUIBinder` to listen to
  `WoundSite.onWrongStep` and `WoundDressing.onWrongStep`. They are counted in the session and shown as a total
  on the ending screen.
- **Taking the gloves off** in the game still isn't built.
- **Session results aren't saved to disk.** `SessionRecord` is JSON-ready, but nothing writes it.
- **Instrument readings** (oximeter, BP, stethoscope) aren't recorded as taken. Only the patients' profile vitals
  are recorded, at triage time and for the Trauma Bay patient. Recording the readings would mean listening to
  Musab's instruments.
- The ending screen has no buttons. Restart and Quit are in the pause menu.

## 6. Committing

Sana commits the scripts and their `.meta` files. After the Unity run, commit from the same Sana paths as in Week 2, plus:
- `Assets/Data/Session.meta`, `Assets/Data/Session/SessionSettings.asset` and its `.meta`
- the rebuilt `WasteBin.prefab`, `WoundSite.prefab`, `Bandage.prefab`, `ER_TraumaBay.unity` and `Test_Sana.unity`
