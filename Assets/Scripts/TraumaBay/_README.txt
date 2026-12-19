Trauma Bay runtime scripts (Sana). Namespace ERResponder.TraumaBay.

GloveWearable / GlovedHands  grab the gloves to put them on; both virtual hands change to the glove material
ForcepsJaws                  the two forceps arms open and close around the Hinge with the held hand's trigger
ForcepsClamp                 closing the jaws on a cotton ball clamps it at the tip; opening them drops it
CottonBall                   cotton state: Dry -> Soaked (pyodine) -> Used (on the wound); swaps its material;
                             Week 3: can be marked disposed once (then never clamped again)
PyodineDipZone               on the bowl's DipZone: a clamped dry cotton ball held in it becomes Soaked
WoundSite                    the wound: soaked cotton touching it cleans it, dry or used cotton gives a wrong-step warning
Week 3:
ClinicalWasteZone            on the bin's DisposalZone: a cotton ball the forceps let go of inside it is disposed (hidden)
BandageDressing              on the Bandage: its pad (Contact) goes on the wound; fixed in place once applied
WoundDressing                on WoundSite/DressingSocket, next to an InstrumentSocket (Bandage): off until the wound is
                             clean, then snaps the bandage pad-down onto it and raises onApplied once
StepPanelLink                shows a message on Musab's floating step panel (StepHud) if it is in the project
TraumaBayProcedure           the whole procedure: listens to the components above, raises ProcedureEvents, completes once
ProcedureEvents              static events for SessionData (started, step, wrong step, cotton disposed, completed)

Session scripts (Sana) are in Assets/Scripts/Session (namespace ERResponder.Session):
SessionSettings (ScriptableObject config), SessionRecord (plain runtime data), SessionData (records one session),
SessionEndScreen (completion screen).

They use the team's existing pieces and do not change them:
  XRI 3.3.2       XRGrabInteractable, XRSimpleInteractable, XRSocketInteractor.socketActive, XRBaseInputInteractor.activateInput,
                  XRInteractionManager
  Musab           Instrument (lastHand), InstrumentSocket (dressing socket), InstrumentFeedback (haptics), BodySite,
                  SocketIndicator.MessageEvent / SiteName, Assets/Audio/Instruments/Snap.wav and WrongBuzz.wav
  Ayesha          ControllerHandPose (only to find both virtual hands), SessionEvents (triage, pupils), PatientVitals /
                  PatientVitalsProfile (patient id and vitals), FeedbackService (outlines and buzz)
The prefabs are wired by the builders in Assets/Editor/Sana; see Tools/Blender/Sana/HANDOVER_UNITY_WEEK3.md.
