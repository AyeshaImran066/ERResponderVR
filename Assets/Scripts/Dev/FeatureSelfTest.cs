using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using ERResponder.Instruments;
using ERResponder.UI;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ERResponder.Dev
{
    /// <summary>
    /// Automated check of the feedback, bedside box, stethoscope and tutorial in Test_Musab.
    /// It uses one of the rig's real hand interactors to hold and release things, so the
    /// held / released paths run the same way they do for a player.
    /// Started from Tools > ER Responder > Musab > 8. Run Feature Test; results go to the
    /// Console and to Logs/MusabFeatureTest.txt, with pictures in Logs/MusabFeatureShots.
    /// </summary>
    public class FeatureSelfTest : MonoBehaviour
    {
        public static bool finished { get; private set; }
        public static int failures { get; private set; }

        static readonly int k_BaseColor = Shader.PropertyToID("_BaseColor");

        readonly StringBuilder m_Report = new StringBuilder();
        readonly StringBuilder m_Errors = new StringBuilder();
        int m_Passed, m_Failed, m_ErrorCount;
        string m_WrongInstrument;
        int m_ArmSnaps, m_TutorialCompleted;

        void OnEnable() => Application.logMessageReceived += OnLog;
        void OnDisable() => Application.logMessageReceived -= OnLog;

        void OnLog(string message, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            if (message.StartsWith("[SelfTest]")) return;
            m_ErrorCount++;
            if (m_ErrorCount <= 5) m_Errors.Append(message.Split('\n')[0]).Append(" | ");
        }

        IEnumerator Start()
        {
            finished = false;
            failures = 0;
            yield return new WaitForSeconds(1.5f);

            var machine = FindAnyObjectByType<BPMachine>();
            var machineFeedback = FindAnyObjectByType<BPMachineFeedback>();
            var bulb = FindAnyObjectByType<BPBulb>();
            var box = FindAnyObjectByType<BedsideUIBox>();
            var binder = FindAnyObjectByType<BedsideUIBinder>();
            var stethoscope = FindAnyObjectByType<Stethoscope>();
            var sounds = FindAnyObjectByType<PatientSounds>();
            var tutorial = FindAnyObjectByType<TutorialStation>();
            var sockets = FindObjectsByType<InstrumentSocket>(FindObjectsSortMode.None);
            var instruments = FindObjectsByType<Instrument>(FindObjectsSortMode.None);
            var arm = sockets.FirstOrDefault(s => s.site == BodySite.UpperArm);
            var finger = sockets.FirstOrDefault(s => s.site == BodySite.Fingertip);
            var chest = sockets.FirstOrDefault(s => s.site == BodySite.Chest);
            var cuff = instruments.FirstOrDefault(i => i.kind == InstrumentKind.BloodPressureCuff);
            var oximeter = instruments.FirstOrDefault(i => i.kind == InstrumentKind.PulseOximeter);
            var penlight = instruments.FirstOrDefault(i => i.kind == InstrumentKind.Penlight);

            Check("Scene has the BP machine, its feedback, the bulb and three sockets",
                  machine != null && machineFeedback != null && bulb != null && arm != null && finger != null && chest != null);
            Check("Scene has the bedside box and its binder", box != null && binder != null);
            Check("Scene has the stethoscope and the patient's sounds", stethoscope != null && sounds != null);
            Check("Scene has the tutorial station", tutorial != null);
            Check("Scene has the cuff, oximeter and penlight", cuff != null && oximeter != null && penlight != null);
            if (m_Failed > 0) { Finish(); yield break; }

            var armInd = arm.GetComponent<SocketIndicator>();
            var fingerInd = finger.GetComponent<SocketIndicator>();
            var chestInd = chest.GetComponent<SocketIndicator>();
            Check("Every socket has an indicator with a marker", armInd != null && fingerInd != null && chestInd != null &&
                  armInd.marker != null && fingerInd.marker != null && chestInd.marker != null);
            if (m_Failed > 0) { Finish(); yield break; }
            Check("Socket indicators have their snap and wrong sounds",
                  new[] { armInd, fingerInd, chestInd }.All(i => i.audioSource != null && i.snapClip != null && i.wrongClip != null));
            Check("BP machine has its pump and reading sounds", machine.audioSource != null && machine.pumpClip != null && machine.readingClip != null);
            Check("BP machine feedback has its wrong-step sound", machineFeedback.audioSource != null && machineFeedback.wrongClip != null);

            var bulbGrab = bulb.GetComponent<XRGrabInteractable>();
            var hand = FindHand(cuff.grabInteractable);
            Check("The rig has a hand interactor that can hold instruments", hand != null, hand != null ? hand.name + " (" + hand.GetType().Name + ")" : "none found");

            armInd.onWrongInstrument.AddListener(msg => m_WrongInstrument = msg);
            armInd.onSnapped.AddListener(() => m_ArmSnaps++);
            tutorial.onCompleted.AddListener(() => m_TutorialCompleted++);

            // ---------- bedside box: starting state ----------
            Check("Box title is the patient name", box.titleText != null && box.titleText.text == binder.patientName, box.titleText != null ? box.titleText.text : "no title text");
            Check("Box starts by asking for the pulse oximeter", Has(box.promptText, "pulse oximeter"), TextOf(box.promptText));
            Check("Box starts with no readings", box.readingCount == 0 && Has(box.readingsText, "No readings"), TextOf(box.readingsText));
            Check("Warning line is hidden at the start", box.warningPanel != null && !box.warningPanel.activeSelf);
            Shot("1_box_start", box.transform, 0.75f);

            // ---------- wrong step: pump with the cuff off ----------
            Squeeze(bulbGrab);
            yield return null;
            Check("Pumping with the cuff off shows a warning on the box", box.warningPanel.activeSelf && !string.IsNullOrEmpty(TextOf(box.warningText)), TextOf(box.warningText));
            Check("Pumping with the cuff off plays the wrong-step sound", machineFeedback.audioSource.isPlaying);
            yield return new WaitForSeconds(0.3f);

            // ---------- wrong instrument at a socket ----------
            Vector3 penlightHome = penlight.transform.position;
            m_WrongInstrument = null;
            Place(penlight, arm.transform.position);
            yield return WaitUntilOrTimeout(() => m_WrongInstrument != null, 1.5f);
            Check("Wrong instrument raises the wrong-instrument event", m_WrongInstrument != null, m_WrongInstrument);
            Check("Wrong-instrument message names the tool and the site", m_WrongInstrument != null && m_WrongInstrument.Contains("upper arm"), m_WrongInstrument);
            Check("Marker turns red for the wrong instrument", IsColor(armInd.marker, Color.red), ColorText(armInd.marker));
            Check("Wrong instrument plays the buzz", armInd.audioSource.isPlaying);
            Check("Box shows the wrong-instrument warning", box.warningPanel.activeSelf && TextOf(box.warningText) == m_WrongInstrument, TextOf(box.warningText));
            Check("Wrong instrument is still refused", !arm.isFilled);
            Shot("2_box_warning", box.transform, 0.75f);
            Place(penlight, penlightHome);
            yield return new WaitForSeconds(1.2f);
            Check("Marker goes back to grey after the flash", IsGrey(armInd.marker), ColorText(armInd.marker));
            yield return new WaitForSeconds(3.5f);
            Check("Warning line hides again after a few seconds", !box.warningPanel.activeSelf);

            // ---------- oximeter ----------
            Place(oximeter, finger.transform.position);
            yield return WaitUntilOrTimeout(() => finger.isFilled, 3f);
            yield return null;
            Check("Oximeter snaps on and its marker hides", finger.isFilled && !fingerInd.marker.enabled);
            Check("Box waits until the oximeter has measured", !box.TryGetReading("SpO2 / pulse", out _));
            yield return WaitUntilOrTimeout(() => box.TryGetReading("SpO2 / pulse", out _), 5f);
            Check("Box shows the SpO2 / pulse reading", box.TryGetReading("SpO2 / pulse", out string spo2) && spo2.Contains("98") && spo2.Contains("76"), spo2);
            Check("Box then asks for the BP cuff", Has(box.promptText, "BP cuff"), TextOf(box.promptText));

            // ---------- cuff, carried in the hand and then released ----------
            if (hand != null)
            {
                var grab = cuff.grabInteractable;
                bool trackP = grab.trackPosition, trackR = grab.trackRotation;
                grab.trackPosition = false; grab.trackRotation = false; // the test moves it, not the hand
                hand.StartManualInteraction((IXRSelectInteractable)grab);
                yield return null;
                Check("Cuff reports it is held, and remembers the hand", cuff.isHeld && cuff.lastHand == hand);
                Place(cuff, arm.transform.position);
                yield return new WaitForSeconds(0.6f);
                Check("Socket does not pull the cuff out of the hand", !arm.isFilled && cuff.isHeld);
                Check("Marker turns green while the right instrument is held at the socket", IsColor(armInd.marker, Color.green), ColorText(armInd.marker));
                Shot("3_marker_green", arm.transform, 0.6f, new Vector3(0f, 0.35f, -0.5f));
                int snapsBefore = m_ArmSnaps;
                hand.EndManualInteraction();
                yield return WaitUntilOrTimeout(() => arm.isFilled, 3f);
                Check("Cuff snaps on when the grip is released", arm.isFilled && arm.occupant == cuff);
                Check("Snap raises the snapped event and plays the click", m_ArmSnaps == snapsBefore + 1 && armInd.audioSource.isPlaying, $"snaps = {m_ArmSnaps - snapsBefore}");
                yield return null;
                Check("Marker hides once the socket is filled", !armInd.marker.enabled);
                grab.trackPosition = trackP; grab.trackRotation = trackR;
            }
            else
            {
                Place(cuff, arm.transform.position);
                yield return WaitUntilOrTimeout(() => arm.isFilled, 3f);
                Check("Cuff snaps on", arm.isFilled);
            }
            Check("Box then asks to squeeze the bulb", Has(box.promptText, "squeeze"), TextOf(box.promptText));

            // ---------- BP reading with the bulb in the hand ----------
            if (hand != null) { hand.StartManualInteraction((IXRSelectInteractable)bulbGrab); yield return null; }
            for (int i = 0; i < 8; i++) { Squeeze(bulbGrab); yield return new WaitForSeconds(0.15f); }
            Check("Pumping plays the pump sound", machine.audioSource.isPlaying);
            Check("Box shows the cuff pressure while pumping", box.TryGetReading("Cuff pressure", out string cuffP) && cuffP.Contains("mmHg"), cuffP);
            Shot("4_box_pumping", box.transform, 0.75f);
            Time.timeScale = 8f;
            yield return WaitUntilOrTimeout(() => machine.phase == BPMachine.Phase.Deflating || machine.phase == BPMachine.Phase.Complete, 30f);
            if (machine.phase == BPMachine.Phase.Deflating)
                Check("Box says to wait while the cuff deflates", Has(box.promptText, "wait for the reading"), TextOf(box.promptText));
            yield return WaitUntilOrTimeout(() => machine.phase == BPMachine.Phase.Complete, 60f);
            Time.timeScale = 1f;
            yield return null;
            Check("Box shows the blood pressure reading 122 / 78", box.TryGetReading("Blood pressure", out string bp) && bp == "122 / 78 mmHg", bp);
            Check("Cuff pressure line is removed after the reading", !box.TryGetReading("Cuff pressure", out _));
            Check("Box then asks for the stethoscope", Has(box.promptText, "stethoscope"), TextOf(box.promptText));
            if (hand != null) { hand.EndManualInteraction(); yield return null; }

            // ---------- stethoscope ----------
            Check("Stethoscope is silent before it is placed", !stethoscope.isListening && !stethoscope.heartSource.isPlaying && !stethoscope.lungSource.isPlaying);
            var stethInstrument = stethoscope.GetComponent<Instrument>();
            Place(stethInstrument, chest.transform.position);
            yield return WaitUntilOrTimeout(() => chest.isFilled, 3f);
            Check("Stethoscope snaps onto the chest", chest.isFilled && chest.occupant == stethInstrument);
            yield return new WaitForSeconds(0.8f);
            Check("Stethoscope is listening", stethoscope.isListening);
            var headset = FindAnyObjectByType<StethoscopeHeadset>();
            float neckDist = headset != null && Camera.main != null ? Vector3.Distance(headset.transform.position, Camera.main.transform.position) : -1f;
            Check("Ear tubes detach from the chest piece and hang at the user's neck while listening",
                  headset != null && !headset.transform.IsChildOf(stethInstrument.transform) && headset.isWorn && neckDist > 0f && neckDist < 0.6f,
                  $"{neckDist:F2} m from the head");
            Check("Heart sound is this patient's clip and is playing", stethoscope.heartSource.isPlaying && stethoscope.heartSource.clip == sounds.heartClip,
                  stethoscope.heartSource.clip != null ? stethoscope.heartSource.clip.name : "no clip");
            Check("Lung sound is this patient's clip and is playing", stethoscope.lungSource.isPlaying && stethoscope.lungSource.clip == sounds.lungClip,
                  stethoscope.lungSource.clip != null ? stethoscope.lungSource.clip.name : "no clip");
            Check("Sounds have faded in", stethoscope.heartSource.volume > 0.8f && stethoscope.lungSource.volume > 0.5f,
                  $"heart {stethoscope.heartSource.volume:F2}, lungs {stethoscope.lungSource.volume:F2}");
            Check("Sounds play in both ears (2D), looping", stethoscope.heartSource.spatialBlend == 0f && stethoscope.lungSource.spatialBlend == 0f &&
                  stethoscope.heartSource.loop && stethoscope.lungSource.loop);
            Check("Box shows what was heard for this patient", box.TryGetReading("Heart and lungs", out string heard) && heard.Contains(sounds.heartNote) && heard.Contains(sounds.lungNote), heard);
            Check("Box says the readings are complete", Has(box.promptText, "Readings complete"), TextOf(box.promptText));
            Shot("5_box_complete", box.transform, 0.75f);
            Shot("6_overview", box.transform, 2.0f, new Vector3(0f, 0.5f, 0f));

            if (hand != null)
            {
                hand.StartManualInteraction((IXRSelectInteractable)stethInstrument.grabInteractable);
                yield return new WaitForSeconds(1.2f);
                Check("Lifting the stethoscope off stops the listening", !stethoscope.isListening && !chest.isFilled);
                Check("Sounds fade out and stop", !stethoscope.heartSource.isPlaying && !stethoscope.lungSource.isPlaying,
                      $"heart {stethoscope.heartSource.volume:F2}, lungs {stethoscope.lungSource.volume:F2}");
                hand.EndManualInteraction();
                yield return new WaitForSeconds(1.5f);
                var hs = FindAnyObjectByType<StethoscopeHeadset>();
                float restDist = hs != null ? Vector3.Distance(hs.transform.position, stethInstrument.transform.position) : -1f;
                Check("Ear tubes go back beside the chest piece once it is put down",
                      hs != null && !hs.isWorn && restDist >= 0f && restDist < 0.3f, $"{restDist:F2} m away");
            }

            // ---------- tutorial ----------
            var canvas = tutorial.GetComponentInChildren<Canvas>();
            Check("Tutorial starts on the grip step", tutorial.step == TutorialStation.Step.Grip && Has(tutorial.stepText, "GRIP") && Has(tutorial.progressText, "Step 1 of 3"),
                  TextOf(tutorial.progressText));
            if (canvas != null) Shot("7_tutorial_start", canvas.transform, 0.9f);
            if (hand != null && tutorial.practiceObject != null)
            {
                var block = tutorial.practiceObject;
                block.activated.Invoke(new ActivateEventArgs { interactableObject = block });
                Check("Trigger before grip does not skip a step", tutorial.step == TutorialStation.Step.Grip);
                hand.StartManualInteraction((IXRSelectInteractable)block);
                yield return null;
                Check("Grabbing the block moves to the trigger step", tutorial.step == TutorialStation.Step.Trigger && Has(tutorial.progressText, "Step 2 of 3"), tutorial.step.ToString());
                block.activated.Invoke(new ActivateEventArgs { interactableObject = block });
                yield return null;
                Check("Trigger moves to the release step and turns the block green", tutorial.step == TutorialStation.Step.Release &&
                      tutorial.practiceRenderer != null && IsColor(tutorial.practiceRenderer, Color.green), tutorial.step.ToString());
                hand.EndManualInteraction();
                yield return null;
                yield return null;
                Check("Releasing finishes the tutorial", tutorial.isComplete && Has(tutorial.progressText, "Tutorial complete"), tutorial.step.ToString());
                Check("Completion event fires exactly once", m_TutorialCompleted == 1, $"fired {m_TutorialCompleted} time(s)");
                if (canvas != null) Shot("8_tutorial_done", canvas.transform, 0.9f);
                tutorial.Restart();
                Check("Restart goes back to the first step", tutorial.step == TutorialStation.Step.Grip && Has(tutorial.progressText, "Step 1 of 3"));
            }

            Check("No errors or exceptions were logged during the test", m_ErrorCount == 0, m_ErrorCount == 0 ? null : $"{m_ErrorCount}: {m_Errors}");
            Finish();
        }

        // ---------- helpers ----------

        static XRBaseInputInteractor FindHand(XRGrabInteractable sample)
        {
            return FindObjectsByType<XRBaseInputInteractor>(FindObjectsSortMode.None)
                .Where(i => i.isActiveAndEnabled && (i.interactionLayers & sample.interactionLayers) != 0)
                .OrderByDescending(i => i is NearFarInteractor)
                .ThenByDescending(i => i is XRDirectInteractor)
                .FirstOrDefault();
        }

        static void Squeeze(XRGrabInteractable bulb) => bulb.activated.Invoke(new ActivateEventArgs { interactableObject = bulb });

        static void Place(Instrument instrument, Vector3 position)
        {
            var rb = instrument.GetComponent<Rigidbody>();
            if (rb != null)
            {
                if (!rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
                rb.position = position;
            }
            instrument.transform.position = position;
            Physics.SyncTransforms();
        }

        static IEnumerator WaitUntilOrTimeout(Func<bool> condition, float seconds)
        {
            float end = Time.time + seconds;
            while (!condition() && Time.time < end) yield return null;
        }

        static string TextOf(UnityEngine.UI.Text t) => t != null ? t.text : null;
        static bool Has(UnityEngine.UI.Text t, string part) => t != null && t.text != null && t.text.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;

        static Color MarkerColor(Renderer r)
        {
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            return block.HasColor(k_BaseColor) ? block.GetColor(k_BaseColor) : r.sharedMaterial.GetColor(k_BaseColor);
        }

        static string ColorText(Renderer r) { var c = MarkerColor(r); return $"rgb {c.r:F2} {c.g:F2} {c.b:F2}"; }

        // "red" = red clearly the largest channel, "green" likewise
        static bool IsColor(Renderer r, Color target)
        {
            var c = MarkerColor(r);
            if (target == Color.red) return c.r > 0.6f && c.g < 0.4f && c.b < 0.4f;
            return c.g > 0.6f && c.r < 0.4f && c.b < 0.5f;
        }

        static bool IsGrey(Renderer r)
        {
            var c = MarkerColor(r);
            return Mathf.Abs(c.r - c.g) < 0.1f && Mathf.Abs(c.g - c.b) < 0.1f;
        }

        /// <summary>Saves a picture of a target from in front of it (the side its UI faces).</summary>
        void Shot(string name, Transform target, float distance, Vector3 offset = default)
        {
            try
            {
                var go = new GameObject("SelfTest Camera");
                var cam = go.AddComponent<Camera>();
                cam.enabled = false;
                cam.fieldOfView = 50f;
                cam.nearClipPlane = 0.05f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.1f, 0.1f, 0.12f);
                go.transform.position = target.position - target.forward * distance + offset;
                go.transform.LookAt(target.position);
                var rt = new RenderTexture(1280, 720, 24);
                cam.targetTexture = rt;
                cam.Render();
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                string dir = Path.Combine(Application.dataPath, "..", "Logs", "MusabFeatureShots");
                Directory.CreateDirectory(dir);
                File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
                cam.targetTexture = null;
                Destroy(rt); Destroy(tex); Destroy(go);
            }
            catch (Exception e) { Debug.LogWarning("[SelfTest] Could not save picture " + name + ": " + e.Message); }
        }

        void Check(string what, bool ok, string detail = null)
        {
            if (ok) m_Passed++; else m_Failed++;
            string line = (ok ? "PASS  " : "FAIL  ") + what + (string.IsNullOrEmpty(detail) ? "" : "  [" + detail + "]");
            m_Report.AppendLine(line);
            if (ok) Debug.Log("[SelfTest] " + line); else Debug.LogError("[SelfTest] " + line);
        }

        void Finish()
        {
            Time.timeScale = 1f;
            string summary = $"RESULT: {m_Passed} passed, {m_Failed} failed";
            m_Report.AppendLine(summary);
            Debug.Log("[SelfTest] " + summary);
            try
            {
                string dir = Path.Combine(Application.dataPath, "..", "Logs");
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "MusabFeatureTest.txt"), m_Report.ToString());
            }
            catch (Exception e) { Debug.LogWarning("[SelfTest] Could not write the report file: " + e.Message); }
            failures = m_Failed;
            finished = true;
        }
    }
}
