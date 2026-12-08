using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ERResponder.Core;
using ERResponder.Feedback;
using ERResponder.Instruments;
using ERResponder.Patients;
using ERResponder.Triage;
using ERResponder.UI;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ERResponder.Dev
{
    /// <summary>
    /// Automatic check of Ayesha's week 2-3 features in Test_Ayesha: vitals reach the instruments,
    /// the penlight constricts reactive pupils only, triage tags record on the patient and the rack
    /// refills, outlines show and clear, and the pause menu opens and closes.
    /// The SelfTest object is inactive; the PlayMode test turns it on. Logs one line per check and
    /// "[AyeshaSelfTest] PASS" at the end; any failure is a Debug.LogError.
    /// </summary>
    public class AyeshaSelfTest : MonoBehaviour
    {
        int m_Failures;

        IEnumerator Start()
        {
            yield return null;
            yield return null;

            var patients = FindObjectsByType<PatientVitals>(FindObjectsSortMode.None)
                .Where(p => p.profile != null).OrderBy(p => p.patientId).ToList();
            Check("Two patients with vitals profiles in the scene", patients.Count >= 2);
            if (patients.Count < 2) { Finish(); yield break; }

            var reactive = patients.FirstOrDefault(p => p.pupilState == PupilState.Reactive);
            var fixedPupils = patients.FirstOrDefault(p => p.pupilState == PupilState.FixedDilated);
            Check("One reactive and one fixed-pupil patient", reactive != null && fixedPupils != null);
            if (reactive == null || fixedPupils == null) { Finish(); yield break; }

            // ---- Vitals reach the instrument interfaces
            var prof = fixedPupils.profile;
            IOximetrySource ox = fixedPupils;
            IBloodPressureSource bp = fixedPupils;
            IAuscultationSource ausc = fixedPupils;
            Check("Oximeter reads the profile's SpO2 and pulse", ox.spo2Percent == prof.spo2Percent && ox.pulseBpm == prof.pulseBpm);
            Check("BP machine reads the profile's blood pressure", bp.systolicMmHg == prof.systolic && bp.diastolicMmHg == prof.diastolic);
            Check("Stethoscope reads the profile's sounds", ausc.heartClip == prof.heartClip && ausc.lungNote == prof.lungNote);
            var chest = fixedPupils.GetComponentsInChildren<InstrumentSocket>(true).FirstOrDefault(s => s.site == BodySite.Chest);
            Check("Stethoscope lookup from the chest socket finds the vitals",
                chest != null && ReferenceEquals(chest.GetComponentInParent<IAuscultationSource>(), fixedPupils));

            // ---- Penlight and pupils
            var penlight = FindAnyObjectByType<Penlight>();
            Check("Penlight in the scene", penlight != null);
            if (penlight != null)
            {
                var rb = penlight.GetComponent<Rigidbody>();
                if (rb != null) rb.isKinematic = true;
                penlight.SetOn(false);

                int pupilEvents = 0; bool lastReactive = false;
                System.Action<PatientVitals, bool> onPupils = (p, r) => { pupilEvents++; lastReactive = r; };
                SessionEvents.pupilsChecked += onPupils;

                var eyesA = reactive.GetComponentInChildren<PatientEyes>();
                var eyesB = fixedPupils.GetComponentInChildren<PatientEyes>();
                Check("Both patients have eyes", eyesA != null && eyesB != null);

                if (eyesA != null)
                {
                    Check("Reactive pupils start at normal size", Mathf.Abs(eyesA.pupilDiameter - eyesA.normalDiameter) < 0.0005f);
                    AimAt(penlight, eyesA.eyes[0]);
                    yield return new WaitForSeconds(0.6f);
                    Check("Pupils don't change while the penlight is off", Mathf.Abs(eyesA.pupilDiameter - eyesA.normalDiameter) < 0.0005f);

                    penlight.SetOn(true);
                    Check("Trigger toggle turns the penlight on", penlight.isOn && penlight.beamLight != null && penlight.beamLight.enabled);
                    yield return new WaitForSeconds(1.0f);
                    Check($"Reactive pupils constrict under the light ({eyesA.pupilDiameter * 1000f:F1} mm)",
                        eyesA.pupilDiameter < eyesA.normalDiameter * 0.7f);
                    Check("Pupil check recorded as reactive", pupilEvents >= 1 && lastReactive);

                    penlight.transform.position += Vector3.up * 2f; // move the beam away
                    yield return new WaitForSeconds(2.5f);
                    Check($"Reactive pupils relax again in the dark ({eyesA.pupilDiameter * 1000f:F1} mm)",
                        eyesA.pupilDiameter > eyesA.normalDiameter * 0.85f);
                }

                if (eyesB != null)
                {
                    int before = pupilEvents;
                    AimAt(penlight, eyesB.eyes[0]);
                    yield return new WaitForSeconds(1.0f);
                    Check($"Fixed pupils stay dilated under the light ({eyesB.pupilDiameter * 1000f:F1} mm)",
                        eyesB.pupilDiameter > eyesB.dilatedDiameter * 0.95f);
                    Check("Pupil check recorded as non-reactive", pupilEvents > before && !lastReactive);
                }

                penlight.Toggle();
                Check("Second trigger pull turns the penlight off", !penlight.isOn && !penlight.beamLight.enabled);
                SessionEvents.pupilsChecked -= onPupils;
            }

            // ---- Triage tags
            yield return new WaitForSeconds(0.2f);
            var redTag = FindObjectsByType<TriageTag>(FindObjectsSortMode.None).FirstOrDefault(t => t.category == TriageCategory.Red);
            var wrist = fixedPupils.GetComponentsInChildren<InstrumentSocket>(true).FirstOrDefault(s => s.site == BodySite.Wrist);
            var manager = FindAnyObjectByType<XRInteractionManager>();
            Check("Red tag on the rack and a wrist socket on the patient", redTag != null && wrist != null && manager != null);
            if (redTag != null && wrist != null && manager != null)
            {
                TriageCategory tagged = TriageCategory.None;
                System.Action<PatientVitals, TriageCategory> onTag = (p, c) => { if (p == fixedPupils) tagged = c; };
                SessionEvents.triageTagged += onTag;

                var grab = redTag.GetComponent<XRGrabInteractable>();
                Check("Wrist socket accepts a triage tag", wrist.CanSelect((IXRSelectInteractable)grab));
                var penlightGrab = penlight != null ? penlight.GetComponent<XRGrabInteractable>() : null;
                Check("Wrist socket rejects the penlight", penlightGrab == null || !wrist.CanSelect((IXRSelectInteractable)penlightGrab));

                // Drop the tag at the wrist, as if the user let go of it there; the socket snaps it on.
                var tagBody = redTag.GetComponent<Rigidbody>();
                if (tagBody != null) tagBody.isKinematic = true;
                redTag.transform.position = wrist.transform.position;
                yield return new WaitForSeconds(0.3f);
                Check("Tag snapped onto the wrist", wrist.isFilled);
                Check("Patient records the red tag", fixedPupils.assignedTriage == TriageCategory.Red);
                Check("triageTagged event raised for SessionData", tagged == TriageCategory.Red);
                SessionEvents.triageTagged -= onTag;

                yield return new WaitForSeconds(1.2f);
                int redCount = FindObjectsByType<TriageTag>(FindObjectsSortMode.None).Count(t => t.category == TriageCategory.Red);
                Check($"Rack refilled the red slot ({redCount} red tags)", redCount >= 2);

                // Pull it off and carry it away from the wrist.
                // A hand takes the tag off the wrist (the socket lets go), carries it away and drops it.
                var handGo = new GameObject("Test Hand", typeof(SphereCollider));
                handGo.GetComponent<SphereCollider>().isTrigger = true;
                handGo.transform.position = redTag.transform.position;
                var hand = handGo.AddComponent<UnityEngine.XR.Interaction.Toolkit.Interactors.XRDirectInteractor>();
                yield return null;
                manager.SelectEnter((UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor)hand, (IXRSelectInteractable)grab);
                yield return null;
                handGo.transform.position = wrist.transform.position + Vector3.up * 0.5f;
                yield return new WaitForSeconds(0.3f);
                manager.SelectExit((UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor)hand, (IXRSelectInteractable)grab);
                Destroy(handGo);
                yield return new WaitForSeconds(0.1f);
                Check("Removing the tag clears the patient's triage", fixedPupils.assignedTriage == TriageCategory.None);
            }

            // ---- Feedback outlines
            var target = penlight != null ? penlight.gameObject : null;
            if (target != null)
            {
                FeedbackService.ShowValid(target, true);
                var outline = target.GetComponent<OutlineHighlight>();
                Check("Green outline shows in a valid zone", outline != null && outline.showingValid && OutlineMaterialCount(target) > 0);
                FeedbackService.ShowValid(target, false);
                Check("Green outline clears", outline != null && !outline.showingValid && OutlineMaterialCount(target) == 0);
                FeedbackService.WrongStep(target, null);
                Check("Wrong step shows a red outline", outline != null && outline.showingWrong);
                yield return new WaitForSeconds(1.2f);
                Check("Red outline clears by itself", outline != null && !outline.showingWrong && OutlineMaterialCount(target) == 0);
            }
            Check("Feedback service present with sounds and outline materials",
                FeedbackService.instance != null && FeedbackService.instance.correctClip != null &&
                FeedbackService.instance.wrongClip != null && FeedbackService.instance.validOutlineMaterial != null);

            // ---- Pause menu
            var pause = FindAnyObjectByType<PauseMenu>();
            Check("Pause menu in the scene", pause != null);
            if (pause != null)
            {
                Check("Menu and ray hidden at start", !pause.menu.gameObject.activeSelf && !pause.rayPointer.activeSelf);
                pause.Toggle();
                Check("Menu button opens the menu and shows the ray", pause.isOpen && pause.menu.gameObject.activeSelf && pause.rayPointer.activeSelf);
                Check("Session paused while open", Time.timeScale == 0f);
                pause.resumeButton.onClick.Invoke();
                Check("Resume closes the menu and hides the ray", !pause.isOpen && !pause.menu.gameObject.activeSelf && !pause.rayPointer.activeSelf);
                Check("Session resumes", Time.timeScale == 1f);
            }

            Finish();
        }

        static void AimAt(Penlight penlight, Transform eye)
        {
            Vector3 from = eye.position + eye.up * 0.25f;
            penlight.transform.position = from;
            // Point the beam straight down the eye's gaze axis, then shift so the tip is 0.25 m above the eye.
            penlight.transform.rotation = Quaternion.LookRotation(-eye.up, eye.forward);
            penlight.transform.position += from - penlight.tip.position;
        }

        static int OutlineMaterialCount(GameObject go)
        {
            int n = 0;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                n += r.sharedMaterials.Count(m => m != null && m.shader != null && m.shader.name == "ERResponder/Outline");
            return n;
        }

        void Check(string what, bool ok)
        {
            if (ok) Debug.Log($"[AyeshaSelfTest] ok   {what}");
            else { m_Failures++; Debug.LogError($"[AyeshaSelfTest] FAIL {what}"); }
        }

        void Finish()
        {
            if (m_Failures == 0) Debug.Log("[AyeshaSelfTest] PASS");
            else Debug.LogError($"[AyeshaSelfTest] {m_Failures} check(s) failed");
        }
    }
}
