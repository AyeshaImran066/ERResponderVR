Trauma Bay runtime scripts (Sana). Namespace ERResponder.TraumaBay.

GloveWearable / GlovedHands  grab the gloves to put them on; both virtual hands change to the glove material
ForcepsJaws                  the two forceps arms open and close around the Hinge with the held hand's trigger
ForcepsClamp                 closing the jaws on a cotton ball clamps it at the tip; opening them drops it
CottonBall                   cotton state: Dry -> Soaked (pyodine) -> Used (on the wound); swaps its material
PyodineDipZone               on the bowl's DipZone: a clamped dry cotton ball held in it becomes Soaked
WoundSite                    the wound: soaked cotton cleans it, dry or used cotton gives a wrong-step warning

They use the team's existing pieces and do not change them:
  XRI 3.3.2       XRGrabInteractable, XRSimpleInteractable, XRBaseInputInteractor.activateInput, XRInteractionManager
  Musab           Instrument (lastHand), InstrumentFeedback (haptics), BodySite, SocketIndicator.MessageEvent / SiteName,
                  Assets/Audio/Instruments/Snap.wav and WrongBuzz.wav (assigned by the builders)
  Ayesha          ControllerHandPose (only to find both virtual hands; the hand prefabs are never changed) The prefabs are wired by the builders in
Assets/Editor/Sana; see Tools/Blender/Sana/HANDOVER_UNITY_WEEK2.md.
