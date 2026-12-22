using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ERResponder.Core;
using ERResponder.Instruments;
using ERResponder.Patients;
using ERResponder.Session;
using ERResponder.TraumaBay;
using ERResponder.Triage;
using ERResponder.UI;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ERResponder.Dev
{
    /// <summary>
    /// Plays the whole session in ER_Persistent without a headset: Triage Bay (penlight, four triage
    /// tags, oximeter, stethoscope, BP), the walk through the corridor, the Trauma Bay procedure
    /// (gloves, clamp, soak, clean, dispose, dress) and the ending screen. Each step is checked;
    /// failures are Debug.LogError, success ends with "[FullFlowTest] PASS".
    /// Added at runtime by the FullFlow PlayMode test; it is not in any scene.
    /// </summary>
    public class FullFlowTest : MonoBehaviour
    {
        int m_Failures;
        XRInteractionManager m_Manager;
        readonly List<string> m_Log = new List<string>();

        IEnumerator Start()
        {
            yield return new WaitForSeconds(1.0f);
            ERResponder.Comfort.StartMenu.Begin();   // as if the user pressed START
            m_Manager = FindAnyObjectByType<XRInteractionManager>();

            // ---------------------------------------------------------------- scenes and layout
            foreach (var s in new[] { "ER_Persistent", "ER_TriageBay", "ER_Corridor", "ER_TraumaBay" })
                Check($"{s} loaded", SceneManager.GetSceneByName(s).isLoaded);
            Check("One SessionData, recording", SessionData.instance != null && SessionData.instance.isRecording &&
                  FindObjectsByType<SessionData>(FindObjectsSortMode.None).Length == 1);

            var patients = FindObjectsByType<PatientVitals>(FindObjectsSortMode.None)
                .Where(p => p.gameObject.scene.name == "ER_TriageBay").ToDictionary(p => p.patientId);
            Check($"Triage Bay has patients P1-P4 ({string.Join(",", patients.Keys.OrderBy(k => k))})",
                new[] { "P1", "P2", "P3", "P4" }.All(patients.ContainsKey));
            if (!new[] { "P1", "P2", "P3", "P4" }.All(patients.ContainsKey)) { Finish(); yield break; }

            CheckWalkable();

            // ---------------------------------------------------------------- Triage Bay
            var penlight = InScene<Penlight>("ER_TriageBay");
            Check("Penlight on the Triage Bay trolley", penlight != null);
            if (penlight != null)
            {
                Kinematic(penlight.gameObject);
                penlight.SetOn(true);
                foreach (var id in new[] { "P1", "P2" })
                {
                    var eyes = patients[id].GetComponentInChildren<PatientEyes>();
                    int before = SessionData.current.pupilChecks.Count;
                    AimPenlight(penlight, eyes.eyes[0]);
                    yield return new WaitForSeconds(1.0f);
                    bool reactive = patients[id].pupilState == PupilState.Reactive;
                    Check($"{id} pupils {(reactive ? "constrict" : "stay dilated")} ({eyes.pupilDiameter * 1000f:F1} mm)",
                        reactive ? eyes.pupilDiameter < eyes.normalDiameter * 0.7f : eyes.pupilDiameter > eyes.dilatedDiameter * 0.95f);
                    Check($"{id} pupil check recorded in SessionData", SessionData.current.pupilChecks.Count > before);
                }
                penlight.SetOn(false);
            }

            // Tag every patient with its expected colour, taking tags from the rack.
            foreach (var id in new[] { "P1", "P2", "P3", "P4" })
            {
                var p = patients[id];
                var colour = p.expectedTriage;
                TriageTag tag = null;
                for (float t = 0; t < 2f && tag == null; t += 0.1f)
                {
                    tag = FindObjectsByType<TriageTag>(FindObjectsSortMode.None)
                        .FirstOrDefault(x => x.category == colour && x.taggedPatient == null && !x.GetComponent<XRGrabInteractable>().isSelected);
                    if (tag == null) yield return new WaitForSeconds(0.1f);
                }
                var wrist = Socket(p, BodySite.Wrist);
                Check($"{colour} tag available for {id}", tag != null && wrist != null);
                if (tag == null || wrist == null) continue;
                yield return DropInto(tag.gameObject, wrist);
                Check($"{id} tagged {colour}", p.assignedTriage == colour);
                yield return new WaitForSeconds(0.8f); // let the rack refill
            }
            var triage = SessionData.current.triage;
            Check($"SessionData has 4 triage tags, all correct ({triage.Count(e => e.isCorrect)}/{triage.Count})",
                triage.Count == 4 && triage.All(e => e.isCorrect));

            // Oximeter and stethoscope on P3 (breathing problem).
            var p3 = patients["P3"];
            var oxi = InScene<PulseOximeter>("ER_TriageBay");
            Check("Pulse oximeter on the trolley", oxi != null);
            if (oxi != null)
            {
                yield return DropInto(oxi.gameObject, Socket(p3, BodySite.Fingertip));
                yield return new WaitForSeconds(2.5f);
                Check($"Oximeter on P3 reads its SpO2 ({oxi.readingValue})", oxi.isOnFinger && oxi.spo2Percent == p3.spo2Percent);
            }
            var scope = InScene<Stethoscope>("ER_TriageBay");
            Check("Stethoscope on the trolley", scope != null);
            if (scope != null)
            {
                yield return DropInto(scope.gameObject, Socket(p3, BodySite.Chest));
                yield return new WaitForSeconds(0.5f);
                Check($"Stethoscope on P3 hears its chest ({scope.readingValue})", scope.isListening && scope.readingValue.Contains(p3.lungNote));
            }
            var box = FindObjectsByType<BedsideUIBinder>(FindObjectsSortMode.None).FirstOrDefault(b => b.patientRoot == p3.transform);
            Check($"P3's bedside box shows the readings ({(box != null ? box.box.readingCount : 0)})", box != null && box.box.readingCount >= 2);

            // Blood pressure on P4.
            var p4 = patients["P4"];
            var bp = InScene<BPMachine>("ER_TriageBay");
            var cuff = bp != null ? bp.GetComponentsInChildren<Instrument>(true).FirstOrDefault(i => i.kind == InstrumentKind.BloodPressureCuff) : null;
            Check("BP machine with cuff on the trolley", bp != null && cuff != null);
            if (bp != null && cuff != null)
            {
                int sys = -1, dia = -1;
                bp.onReadingComplete.AddListener((s, d) => { sys = s; dia = d; });
                yield return DropInto(cuff.gameObject, Socket(p4, BodySite.UpperArm));
                for (int i = 0; i < 9; i++) { bp.Pump(); yield return new WaitForSeconds(0.15f); }
                Time.timeScale = 6f;
                for (float t = 0; t < 60f && sys < 0; t += Time.unscaledDeltaTime) yield return null;
                Time.timeScale = 1f;
                Check($"BP on P4 reads {sys}/{dia} (profile {p4.systolicMmHg}/{p4.diastolicMmHg})",
                    Mathf.Abs(sys - p4.systolicMmHg) <= 6 && Mathf.Abs(dia - p4.diastolicMmHg) <= 6);
            }

            // ---------------------------------------------------------------- corridor to Trauma Bay
            var rig = FindAnyObjectByType<XROrigin>();
            var procedure = InScene<TraumaBayProcedure>("ER_TraumaBay");
            Check("Trauma Bay procedure present", procedure != null);
            if (rig == null || procedure == null) { Finish(); yield break; }
            var bed = procedure.transform.root;
            rig.transform.SetPositionAndRotation(new Vector3(0f, 0f, 5.0f), Quaternion.identity);
            yield return new WaitForSeconds(0.3f);

            // ---------------------------------------------------------------- Trauma Bay procedure
            var gloves = InScene<GloveWearable>("ER_TraumaBay");
            var forceps = InScene<ForcepsClamp>("ER_TraumaBay");
            var dip = InScene<PyodineDipZone>("ER_TraumaBay");
            var wound = InScene<WoundSite>("ER_TraumaBay");
            var waste = InScene<ClinicalWasteZone>("ER_TraumaBay");
            var dressing = InScene<WoundDressing>("ER_TraumaBay");
            var bandage = InScene<BandageDressing>("ER_TraumaBay");
            var cotton = FindObjectsByType<CottonBall>(FindObjectsSortMode.None).FirstOrDefault(c => c.gameObject.scene.name == "ER_TraumaBay");
            Check("Trauma Bay has gloves, forceps, bowl, wound, bin, dressing socket, bandage and cotton",
                gloves && forceps && dip && wound && waste && dressing && bandage && cotton);
            if (!(gloves && forceps && dip && wound && waste && dressing && bandage && cotton)) { Finish(); yield break; }

            gloves.Wear();
            yield return null;
            Check("Gloves on", gloves.isWorn);

            // A hand picks up the forceps; the trigger closes the jaws (clamp) and opening them releases.
            var forcepsHandGo = new GameObject("Test Forceps Hand", typeof(SphereCollider));
            forcepsHandGo.GetComponent<SphereCollider>().isTrigger = true;
            var forcepsGrab = forceps.GetComponentInParent<XRGrabInteractable>();
            forcepsHandGo.transform.SetPositionAndRotation(forcepsGrab.transform.position, forcepsGrab.transform.rotation);
            var forcepsHand = forcepsHandGo.AddComponent<XRDirectInteractor>();
            forcepsHand.activateInput.inputSourceMode = UnityEngine.XR.Interaction.Toolkit.Inputs.Readers.XRInputButtonReader.InputSourceMode.ManualValue;
            yield return null;
            m_Manager.SelectEnter((IXRSelectInteractor)forcepsHand, (IXRSelectInteractable)forcepsGrab);
            yield return new WaitForSeconds(0.3f);
            Check("Hand holds the forceps", forcepsGrab.isSelected);

            MoveHandSoClampIsAt(forcepsHand.transform, forceps, cotton.centre);
            yield return new WaitForSeconds(0.3f);
            Squeeze(forcepsHand, true);
            for (float t = 0; t < 1.5f && forceps.held != cotton; t += Time.deltaTime) yield return null;
            Check("Trigger closes the forceps on a cotton ball", forceps.held == cotton);

            MoveHandSoClampIsAt(forcepsHand.transform, forceps, dip.GetComponent<Collider>().bounds.center);
            for (float t = 0; t < 2f && !cotton.isSoaked; t += Time.deltaTime) yield return null;
            Check("Cotton soaked in the pyodine bowl", cotton.isSoaked);

            Vector3 woundTouch = wound.surfacePoint + wound.transform.up * (cotton.radius + 0.001f);
            MoveHandSoClampIsAt(forcepsHand.transform, forceps, woundTouch);
            for (float t = 0; t < 3f && !wound.isCleaned; t += Time.deltaTime) yield return null;
            Check($"Wound cleaned ({wound.dabs} dab(s))", wound.isCleaned);

            var binCentre = waste.GetComponent<Collider>().bounds.center;
            MoveHandSoClampIsAt(forcepsHand.transform, forceps, wound.surfacePoint + Vector3.up * 0.15f); // lift off the wound first
            yield return new WaitForSeconds(0.2f);
            MoveHandSoClampIsAt(forcepsHand.transform, forceps, binCentre);
            yield return new WaitForSeconds(0.3f);
            Squeeze(forcepsHand, false);
            for (float t = 0; t < 1.5f && !cotton.isDisposed; t += Time.deltaTime) yield return null;
            Check("Releasing the trigger over the bin disposes of the used cotton", cotton.isDisposed && waste.disposedCount >= 1);

            m_Manager.SelectExit((IXRSelectInteractor)forcepsHand, (IXRSelectInteractable)forcepsGrab);
            Destroy(forcepsHandGo);
            yield return null;

            // Dressing: a hand picks the bandage up, holds it over the wound and lets go.
            var hand = new GameObject("Test Hand", typeof(SphereCollider));
            hand.GetComponent<SphereCollider>().isTrigger = true;
            hand.transform.position = dressing.transform.position + dressing.transform.up * 0.01f;
            var direct = hand.AddComponent<XRDirectInteractor>();
            yield return null;
            var bandageGrab = bandage.GetComponent<XRGrabInteractable>();
            m_Manager.SelectEnter((IXRSelectInteractor)direct, (IXRSelectInteractable)bandageGrab);
            yield return new WaitForSeconds(0.4f);
            m_Manager.SelectExit((IXRSelectInteractor)direct, (IXRSelectInteractable)bandageGrab);
            Destroy(hand);
            for (float t = 0; t < 2f && !bandage.isApplied; t += Time.deltaTime) yield return null;
            Check("Bandage applied to the cleaned wound", bandage.isApplied);
            yield return new WaitForSeconds(0.3f);
            Check("Procedure complete", procedure.isComplete);

            // ---------------------------------------------------------------- end of session
            var record = SessionData.current;
            Check("Session ended", record != null && record.endTime >= 0f);
            var end = InScene<SessionEndScreen>("ER_TraumaBay");
            Check("Ending screen shown", end != null && end.isShown);
            if (end != null && end.isShown && Camera.main != null)
            {
                float d = Vector3.Distance(end.transform.position, Camera.main.transform.position);
                Check($"Ending screen in front of the user ({d:F2} m)", d > 0.5f && d < 2.0f);
            }
            string snapDir = System.Environment.GetEnvironmentVariable("ER_SNAP_DIR");
            if (!string.IsNullOrEmpty(snapDir) && end != null && end.isShown) Snapshot(end.transform, snapDir + "/endscreen.png");
            if (record != null)
                Debug.Log($"[FullFlowTest] Record: triage {record.triage.Count}, pupils {record.pupilChecks.Count}, " +
                          $"gloves {record.glovesWorn}, procedure {record.procedureStatus}, " +
                          $"time {record.procedureEndTime - record.procedureStartTime:F1} s");

            Finish();
        }

        // ---------------------------------------------------------------- helpers

        void CheckWalkable()
        {
            // Floor under every step from the Triage Bay aisle to the Trauma Bay, and nothing blocking at chest height.
            var gaps = new List<string>();
            for (float z = -1.5f; z <= 4.6f; z += 0.05f) // aisle, corridor and Trauma Bay doorway (beyond is the bed)
                if (!Physics.Raycast(new Vector3(0, 1.0f, z), Vector3.down, out var hit, 1.5f, ~0, QueryTriggerInteraction.Ignore) || hit.point.y > 0.1f)
                    gaps.Add(z.ToString("0.00"));
            Check($"Floor all the way from the Triage Bay to the Trauma Bay (no floor at z = {(gaps.Count == 0 ? "none" : string.Join(", ", gaps))})", gaps.Count == 0);
            var blockers = Physics.RaycastAll(new Vector3(0, 1.2f, -1.0f), Vector3.forward, 7.0f, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => h.collider.GetComponentInParent<XROrigin>() == null).Select(h => h.collider.name).ToArray();
            Check($"Clear path through both doors ({(blockers.Length == 0 ? "clear" : string.Join(", ", blockers))})", blockers.Length == 0);
        }

        IEnumerator DropInto(GameObject item, InstrumentSocket socket)
        {
            if (socket == null) { Check($"Socket for {item.name}", false); yield break; }
            Kinematic(item);
            item.transform.position = socket.transform.position;
            for (float t = 0; t < 1f && !socket.isFilled; t += Time.deltaTime) yield return null;
            Check($"{item.name} snapped onto {socket.name}", socket.isFilled);
        }

        static InstrumentSocket Socket(PatientVitals p, BodySite site) =>
            p.GetComponentsInChildren<InstrumentSocket>(true).FirstOrDefault(s => s.site == site);

        static T InScene<T>(string scene) where T : Component =>
            FindObjectsByType<T>(FindObjectsSortMode.None).FirstOrDefault(c => c.gameObject.scene.name == scene);

        static void Kinematic(GameObject go)
        {
            var rb = go.GetComponentInParent<Rigidbody>();
            if (rb != null) rb.isKinematic = true;
        }

        // Moves the holding hand so the forceps' clamp point ends up at the target (the forceps follow the hand).
        static void MoveHandSoClampIsAt(Transform hand, ForcepsClamp forceps, Vector3 target)
        {
            var point = forceps.clampPoint != null ? forceps.clampPoint : forceps.transform;
            hand.position += target - point.position;
        }

        static void Squeeze(XRDirectInteractor hand, bool pressed)
        {
            hand.activateInput.manualValue = pressed ? 1f : 0f;
            hand.activateInput.manualPerformed = pressed;
        }

        static void AimPenlight(Penlight penlight, Transform eye)
        {
            Vector3 from = eye.position + eye.up * 0.25f;
            penlight.transform.rotation = Quaternion.LookRotation(-eye.up, eye.forward);
            penlight.transform.position += from - penlight.tip.position;
        }

        // Optional: renders the ending screen head-on, for checking its layout by eye.
        static void Snapshot(Transform screen, string path)
        {
            var cam = new GameObject("Snap", typeof(Camera)).GetComponent<Camera>();
            // From the user's eye, looking at the middle of the canvas.
            var canvas = screen.GetComponentInChildren<Canvas>(true);
            var rect = (RectTransform)canvas.transform;
            Vector3 centre = rect.TransformPoint(rect.rect.center);
            var eye = Camera.main != null ? Camera.main.transform.position : centre - rect.forward * 1.1f;
            cam.transform.position = eye;
            cam.transform.LookAt(centre, Vector3.up);
            cam.fieldOfView = 45; cam.nearClipPlane = 0.05f;
            var rt = new RenderTexture(1000, 1000, 24);
            cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1000, 1000, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1000, 1000), 0, 0); tex.Apply();
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            RenderTexture.active = null;
            Destroy(cam.gameObject);
        }

        void Check(string what, bool ok)
        {
            if (ok) Debug.Log($"[FullFlowTest] ok   {what}");
            else { m_Failures++; Debug.LogWarning($"[FullFlowTest] FAIL {what}"); } // reported together in Finish()
        }

        void Finish()
        {
            Time.timeScale = 1f;
            if (m_Failures == 0) Debug.Log("[FullFlowTest] PASS");
            else Debug.LogError($"[FullFlowTest] {m_Failures} check(s) failed");
        }
    }
}
