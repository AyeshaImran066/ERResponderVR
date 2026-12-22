using System.Collections;
using System.Linq;
using ERResponder.Environment;
using ERResponder.Instruments;
using ERResponder.Patients;
using ERResponder.Rig;
using ERResponder.Triage;
using ERResponder.UI;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using XRController = UnityEngine.InputSystem.XR.XRController;

namespace ERResponder.Dev
{
    /// <summary>
    /// Checks in ER_Persistent, without a headset: where the user starts, the patient model, the wrong-tag feedback
    /// and retry, the monitors that hide values until they are measured, the black view inside solid things, and the
    /// hands after Pause > Restart. Success ends with "[ReviewFixesTest] PASS".
    /// Added at runtime by the ReviewFixes PlayMode test; it is not in any scene.
    /// </summary>
    public class ReviewFixesTest : MonoBehaviour
    {
        int m_Failures;

        IEnumerator Start()
        {
            DontDestroyOnLoad(gameObject);   // survives the Restart
            yield return new WaitForSeconds(1.0f);
            ERResponder.Comfort.StartMenu.Begin();   // as if the user pressed START
            yield return null;
            var patients = Object.FindObjectsByType<PatientVitals>(FindObjectsSortMode.None)
                .Where(p => p.gameObject.scene.name == "ER_TriageBay").ToDictionary(p => p.patientId);

            CheckStart(patients["P1"].transform);
            CheckModel(patients["P1"]);
            yield return CheckTags(patients["P1"]);
            yield return CheckMonitors(patients["P1"], patients["P3"], patients["P4"]);
            yield return CheckHeadFade();
            yield return CheckRestart();

            if (m_Failures == 0) Debug.Log("[ReviewFixesTest] PASS");
            else Debug.LogError($"[ReviewFixesTest] {m_Failures} check(s) failed");
            Destroy(gameObject);
        }

        // ---------------------------------------------------------------- start position

        void CheckStart(Transform p1)
        {
            var rig = FindAnyObjectByType<XROrigin>().transform;
            var tutorial = FindAnyObjectByType<TutorialStation>();
            float block = Angle(rig, tutorial.transform.position), patient = Angle(rig, p1.position);
            Check($"Practice block in front of the start position ({block:F0} deg)", Mathf.Abs(block) < 25f);
            Check($"Patient P1 in view from the start position ({patient:F0} deg)", Mathf.Abs(patient) < 35f);
            Check("Nothing solid where the user starts", !Physics.OverlapCapsule(rig.position + Vector3.up * 0.35f, rig.position + Vector3.up * 1.5f, 0.3f, ~0, QueryTriggerInteraction.Ignore)
                .Any(c => !c.transform.IsChildOf(rig) && c.GetComponentInParent<XRGrabInteractable>() == null));
        }

        static float Angle(Transform from, Vector3 to)
        {
            var d = Vector3.ProjectOnPlane(to - from.position, Vector3.up);
            return Vector3.SignedAngle(from.forward, d, Vector3.up);
        }

        // ---------------------------------------------------------------- patient model

        void CheckModel(PatientVitals p)
        {
            long all = p.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null)
                .Sum(f => Enumerable.Range(0, f.sharedMesh.subMeshCount).Sum(i => (long)f.sharedMesh.GetIndexCount(i) / 3));
            Check($"Patient within its budget ({all} of 15000 triangles)", all < 15000);

            void At(string what, Transform t, Vector3 expected) =>
                Check($"{what} where it was ({(t != null ? p.transform.InverseTransformPoint(t.position).ToString("F3") : "missing")})",
                    t != null && Vector3.Distance(p.transform.InverseTransformPoint(t.position), expected) < 0.002f);
            At("Finger socket", Site(p, BodySite.Fingertip).transform, new Vector3(0.23f, 0.09f, -0.31f));
            At("Arm socket", Site(p, BodySite.UpperArm).transform, new Vector3(0.25f, 0.13f, 0.27f));
            At("Chest socket", Site(p, BodySite.Chest).transform, new Vector3(0f, 0.23f, 0.24f));
            At("Wrist socket", Site(p, BodySite.Wrist).transform, new Vector3(-0.25f, 0.12f, -0.12f));

            var body = p.transform.Find("Body");
            Bounds Local(string part)
            {
                var f = body.Find(part).GetComponent<MeshFilter>();
                return f.sharedMesh.bounds;
            }
            var arms = Local("Arms");
            Check($"Arms lie along the body ({arms.min:F2} to {arms.max:F2})", arms.min.y > -0.01f && arms.max.y < 0.15f && arms.min.z < -0.29f && arms.min.z > -0.36f);
            var head = Local("Head (man)");
            Check($"Head at the head end, face up ({head.min:F2} to {head.max:F2})", head.max.z > 0.70f && head.max.y > 0.20f && head.max.y < 0.28f);
        }

        // ---------------------------------------------------------------- triage tags

        IEnumerator CheckTags(PatientVitals p)
        {
            var wrist = Site(p, BodySite.Wrist);
            var wrong = Tag(TriageCategory.Red);
            yield return DropInto(wrong.gameObject, wrist);
            yield return null;
            Check("Wrong tag is noticed", wrong.isWrong && p.assignedTriage == TriageCategory.Red);
            Check("Wrong tag shows a message", FindObjectsByType<Text>(FindObjectsSortMode.None).Any(t => t.text == TriageTag.wrongTagMessage && t.canvas.enabled));
            Check("Wrong tag gets the red outline", wrong.GetComponent<ERResponder.Feedback.OutlineHighlight>() != null);

            yield return TakeOff(wrong.gameObject, wrist);
            Check("Wrong tag can be taken off again", !wrist.isFilled && p.assignedTriage == TriageCategory.None);

            var right = Tag(p.expectedTriage);
            yield return DropInto(right.gameObject, wrist);
            Check("Right tag is accepted after a wrong one", !right.isWrong && p.assignedTriage == p.expectedTriage);
        }

        static TriageTag Tag(TriageCategory c) => FindObjectsByType<TriageTag>(FindObjectsSortMode.None)
            .First(t => t.category == c && t.taggedPatient == null);

        // ---------------------------------------------------------------- monitors

        IEnumerator CheckMonitors(PatientVitals p1, PatientVitals p3, PatientVitals p4)
        {
            var monitors = FindObjectsByType<PatientMonitor>(FindObjectsSortMode.None).ToDictionary(m => m.patient.gameObject.scene.name == "ER_TraumaBay" ? "P5" : m.patient.patientId);
            foreach (var id in new[] { "P1", "P2", "P3", "P4" })
            {
                var m = monitors[id];
                Check($"{id} monitor hides everything but breathing at the start ({Read(m)}, {m.beats} beeps)",
                    Read(m) == $"--|--|--|{m.patient.respiratoryRate}" && m.beats == 0);
            }
            var m5 = monitors["P5"];
            Check($"P5 monitor (Trauma Bay, no instruments) shows its values ({Read(m5)})", !Read(m5).Contains("--"));

            var oxi = InTriage<PulseOximeter>();
            yield return DropInto(oxi.gameObject, Site(p3, BodySite.Fingertip));
            Check("Oximeter values stay hidden while it is measuring", Read(monitors["P3"]).StartsWith("--|--|"));
            yield return new WaitForSeconds(4f);
            Check($"Oximeter reveals pulse and SpO2 ({Read(monitors["P3"])}, {monitors["P3"].beats} beeps)",
                Read(monitors["P3"]) == $"{p3.pulseBpm}|{p3.spo2Percent}|--|{p3.respiratoryRate}" && monitors["P3"].beats > 0);

            yield return DropInto(InTriage<Stethoscope>().gameObject, Site(p1, BodySite.Chest));
            Check($"Stethoscope reveals the pulse only ({Read(monitors["P1"])})", Read(monitors["P1"]) == $"{p1.pulseBpm}|--|--|{p1.respiratoryRate}");

            var bp = InTriage<BPMachine>();
            yield return DropInto(bp.cuff.gameObject, Site(p4, BodySite.UpperArm));
            for (int i = 0; i < 9; i++) { bp.Pump(); yield return new WaitForSeconds(0.1f); }
            Check("Blood pressure stays hidden while pumping", Read(monitors["P4"]).Contains("|--|"));
            Time.timeScale = 6f;
            for (float t = 0; t < 30f && bp.phase != BPMachine.Phase.Complete; t += Time.unscaledDeltaTime) yield return null;
            Time.timeScale = 1f;
            yield return null;
            Check($"Cuff reveals the blood pressure on its own patient ({Read(monitors["P4"])})",
                Read(monitors["P4"]) == $"--|--|{p4.systolicMmHg}/{p4.diastolicMmHg}|{p4.respiratoryRate}");
            Check($"and on no other monitor ({Read(monitors["P3"])}, {Read(monitors["P2"])})", new[] { "P1", "P2", "P3" }.All(id => monitors[id].bloodPressureText.text == "--"));
        }

        static string Read(PatientMonitor m) => $"{m.heartRateText.text}|{m.spo2Text.text}|{m.bloodPressureText.text}|{m.breathingText.text}";

        // ---------------------------------------------------------------- head in something solid

        IEnumerator CheckHeadFade()
        {
            var rig = FindAnyObjectByType<XROrigin>();
            var head = rig.Camera.transform;
            var fade = head.GetComponent<HeadFade>();
            Check("Head fade on the Main Camera", fade != null);
            if (fade == null) yield break;
            Check("View clear at the start", !fade.isBlocked && fade.amount == 0f);

            // The nearest wall-like thing at head height that is thin enough to come out the other side.
            Vector3 from = head.position, dir = Vector3.zero;
            float distance = float.MaxValue;
            string name = "";
            for (int a = 0; a < 360; a += 15)
            {
                var d = Quaternion.Euler(0, a, 0) * Vector3.forward;
                foreach (var h in Physics.RaycastAll(from, d, 6f, ~0, QueryTriggerInteraction.Ignore))
                    if (h.distance < distance && !h.transform.IsChildOf(rig.transform) && h.collider.GetComponentInParent<XRGrabInteractable>() == null)
                    { distance = h.distance; dir = d; name = h.collider.name; }
            }
            Check($"Found something solid to walk into ({name}, {distance:F2} m away)", dir != Vector3.zero);

            yield return Walk(rig.transform, dir * (distance + 0.02f));
            yield return new WaitForSecondsRealtime(0.4f);
            Check($"Black with the head in {name}", fade.isBlocked && fade.amount == 1f);
            Check("Step-back message shown", head.GetComponentsInChildren<Canvas>().Any(c => c.enabled && c.GetComponentInChildren<Text>().text.StartsWith("STEP BACK")));
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
            {
                Brightness(rig.Camera, out float corner, out float brightest);
                Check($"The picture really is black, with readable text on it (edges {corner:F2}, text {brightest:F2})", corner < 0.03f && brightest > 0.8f);
            }
            yield return Walk(rig.transform, dir * 0.5f);
            yield return new WaitForSecondsRealtime(0.3f);
            Check($"Still black on the far side of {name}", fade.isBlocked && fade.amount == 1f);
            yield return Walk(rig.transform, -dir * (distance + 0.52f));
            yield return new WaitForSecondsRealtime(0.4f);
            Check("Clear again after stepping back", !fade.isBlocked && fade.amount == 0f);
        }

        static IEnumerator Walk(Transform rig, Vector3 way)
        {
            int steps = Mathf.CeilToInt(way.magnitude / 0.05f);
            for (int i = 0; i < steps; i++) { rig.position += way / steps; yield return null; }
        }

        static void Brightness(Camera cam, out float edges, out float brightest)
        {
            const int n = 256;
            var rt = new RenderTexture(n, n, 24);
            var old = cam.targetTexture;
            cam.targetTexture = rt; cam.Render(); cam.targetTexture = old;
            var active = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(n, n, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, n, n), 0, 0);
            RenderTexture.active = active;
            var px = tex.GetPixels();
            edges = 0f; brightest = px.Max(c => c.maxColorComponent);
            for (int i = 0; i < n; i++) edges = Mathf.Max(edges, px[i].maxColorComponent, px[(n - 1) * n + i].maxColorComponent);
            string dir = System.Environment.GetEnvironmentVariable("ER_SNAP_DIR");
            if (!string.IsNullOrEmpty(dir)) System.IO.File.WriteAllBytes(dir + "/headfade.png", tex.EncodeToPNG());
            Destroy(tex); Destroy(rt);
        }

        // ---------------------------------------------------------------- hands after a restart

        IEnumerator CheckRestart()
        {
            // Two controllers that are tracking the whole time, as on a headset.
            var left = AddController(UnityEngine.InputSystem.CommonUsages.LeftHand);
            var right = AddController(UnityEngine.InputSystem.CommonUsages.RightHand);
            yield return new WaitForSecondsRealtime(1.5f);
            Check("Both hands on before the restart", HandsOn());

            var pause = FindAnyObjectByType<PauseMenu>();
            pause.Open();
            yield return new WaitForSecondsRealtime(0.2f);
            pause.Restart();
            yield return null;
            yield return null;
            Debug.Log($"[ReviewFixesTest] hands right after the restart: {HandsOn()}");
            yield return new WaitForSecondsRealtime(2f);
            Check($"Both hands on after Pause > Restart ({Recovery().recoveries} recoveries)", HandsOn());

            // The reported fault itself: controllers tracking, objects off.
            var m = FindAnyObjectByType<XRInputModalityManager>();
            int before = Recovery().recoveries;
            m.leftController.SetActive(false);
            m.rightController.SetActive(false);
            yield return new WaitForSecondsRealtime(1.5f);
            Check("Hands that were left off are switched back on", HandsOn() && Recovery().recoveries > before);

            InputSystem.RemoveDevice(left);
            InputSystem.RemoveDevice(right);
        }

        static ControllerRecovery Recovery() => FindAnyObjectByType<ControllerRecovery>();

        static bool HandsOn()
        {
            var m = FindAnyObjectByType<XRInputModalityManager>();
            return m != null && m.leftController.activeInHierarchy && m.rightController.activeInHierarchy;
        }

        static XRController AddController(UnityEngine.InputSystem.Utilities.InternedString hand)
        {
            var c = InputSystem.AddDevice<XRController>();
            InputSystem.SetDeviceUsage(c, hand);
            using (StateEvent.From(c, out var e))
            {
                c.isTracked.WriteValueIntoEvent(1f, e);
                c.trackingState.WriteValueIntoEvent(3, e);
                InputSystem.QueueEvent(e);
            }
            return c;
        }

        // ---------------------------------------------------------------- helpers

        static InstrumentSocket Site(PatientVitals p, BodySite site) =>
            p.GetComponentsInChildren<InstrumentSocket>(true).First(s => s.site == site);

        static T InTriage<T>() where T : Component =>
            FindObjectsByType<T>(FindObjectsSortMode.None).First(c => c.gameObject.scene.name == "ER_TriageBay");

        IEnumerator DropInto(GameObject item, InstrumentSocket socket)
        {
            var rb = item.GetComponentInParent<Rigidbody>();
            if (rb != null) rb.isKinematic = true;
            item.transform.position = socket.transform.position;
            for (float t = 0; t < 1.5f && !socket.isFilled; t += Time.deltaTime) yield return null;
            Check($"{item.name} snapped onto {socket.name}", socket.isFilled);
        }

        // A hand grabs the item in the socket, carries it away and lets go.
        IEnumerator TakeOff(GameObject item, InstrumentSocket socket)
        {
            var manager = FindAnyObjectByType<XRInteractionManager>();
            var go = new GameObject("Test Hand", typeof(SphereCollider));
            go.GetComponent<SphereCollider>().isTrigger = true;
            go.transform.position = item.transform.position;
            var hand = go.AddComponent<XRDirectInteractor>();
            yield return null;
            var grab = item.GetComponent<XRGrabInteractable>();
            manager.SelectEnter((IXRSelectInteractor)hand, (IXRSelectInteractable)grab);
            go.transform.position += Vector3.up * 0.6f;
            yield return new WaitForSeconds(0.4f);
            manager.SelectExit((IXRSelectInteractor)hand, (IXRSelectInteractable)grab);
            Destroy(go);
            yield return new WaitForSeconds(0.2f);
        }

        void Check(string what, bool ok)
        {
            if (ok) Debug.Log($"[ReviewFixesTest] ok   {what}");
            else { m_Failures++; Debug.LogWarning($"[ReviewFixesTest] FAIL {what}"); }
        }
    }
}
