using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using ERResponder.Instruments;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ERResponder.Dev
{
    /// <summary>
    /// Automated check of the instrument sockets and the BP machine in Test_Musab.
    /// It moves the instruments into the sockets the way a released hand would leave them,
    /// squeezes the bulb through its real trigger event and waits for the reading.
    /// Started from Tools > ER Responder > Musab > 4. Run Self Test; results go to the
    /// Console and to Logs/MusabSelfTest.txt.
    /// </summary>
    public class InstrumentSelfTest : MonoBehaviour
    {
        public static bool finished { get; private set; }
        public static int failures { get; private set; }

        readonly StringBuilder m_Report = new StringBuilder();
        int m_Passed, m_Failed;
        string m_WrongStep;
        Vector2Int m_Reading;
        int m_Pumps;

        IEnumerator Start()
        {
            finished = false;
            failures = 0;
            yield return new WaitForSeconds(1.5f); // let the rig, sockets and physics settle
            Check("Instruments rest on the trolley instead of falling through it",
                  FindObjectsByType<Instrument>(FindObjectsSortMode.None).All(i => i.transform.position.y > 0.5f));

            var machine = FindAnyObjectByType<BPMachine>();
            var sockets = FindObjectsByType<InstrumentSocket>(FindObjectsSortMode.None);
            var instruments = FindObjectsByType<Instrument>(FindObjectsSortMode.None);
            var arm = sockets.FirstOrDefault(s => s.site == BodySite.UpperArm);
            var finger = sockets.FirstOrDefault(s => s.site == BodySite.Fingertip);
            var chest = sockets.FirstOrDefault(s => s.site == BodySite.Chest);
            var cuff = instruments.FirstOrDefault(i => i.kind == InstrumentKind.BloodPressureCuff);
            var oximeter = instruments.FirstOrDefault(i => i.kind == InstrumentKind.PulseOximeter);
            var penlight = instruments.FirstOrDefault(i => i.kind == InstrumentKind.Penlight);
            var bulb = FindAnyObjectByType<BPBulb>();

            Check("Scene has the BP machine, cuff and bulb", machine != null && cuff != null && bulb != null);
            Check("Scene has fingertip, upper-arm and chest sockets", arm != null && finger != null && chest != null);
            Check("Scene has the placeholder oximeter and penlight", oximeter != null && penlight != null);
            if (m_Failed > 0) { Finish(); yield break; }

            machine.onWrongStep.AddListener(msg => m_WrongStep = msg);
            machine.onReadingComplete.AddListener((s, d) => m_Reading = new Vector2Int(s, d));
            machine.onPumped.AddListener(() => m_Pumps++);
            var bulbGrab = bulb.GetComponent<XRGrabInteractable>();

            // 1. wrong instrument is refused
            Vector3 penlightHome = penlight.transform.position;
            Place(penlight, arm.transform.position);
            yield return new WaitForSeconds(1f);
            Check("Penlight does NOT snap into the upper-arm socket", !arm.isFilled);
            Place(penlight, chest.transform.position);
            yield return new WaitForSeconds(1f);
            Check("Penlight does NOT snap into the chest socket", !chest.isFilled);
            Place(penlight, penlightHome);

            Vector3 cuffHome = cuff.transform.position;
            Place(cuff, finger.transform.position);
            yield return new WaitForSeconds(1f);
            Check("BP cuff does NOT snap into the fingertip socket", !finger.isFilled);
            Place(cuff, cuffHome);
            yield return new WaitForSeconds(0.3f);

            // 2. pumping before the cuff is on the arm is a wrong step
            m_WrongStep = null;
            Squeeze(bulbGrab);
            yield return null;
            Check("Pumping with the cuff off raises a wrong-step message", !string.IsNullOrEmpty(m_WrongStep));
            Check("Pumping with the cuff off leaves the pressure at 0", Mathf.Approximately(machine.pressureMmHg, 0f));

            // 3. right instruments snap on
            Place(cuff, arm.transform.position);
            yield return WaitUntilOrTimeout(() => arm.isFilled, 3f);
            Check("BP cuff snaps into the upper-arm socket", arm.isFilled && arm.occupant == cuff);
            Check("BP machine reports the cuff is on the arm", machine.cuffOnArm);

            Place(oximeter, finger.transform.position);
            yield return WaitUntilOrTimeout(() => finger.isFilled, 3f);
            Check("Oximeter snaps into the fingertip socket", finger.isFilled && finger.occupant == oximeter,
                  $"filled={finger.isFilled} hover={finger.hasHover} dist={Vector3.Distance(oximeter.transform.position, finger.transform.position):F3} m");

            // 4. pumping through the bulb's trigger event
            m_Pumps = 0;
            float needleStart = machine.needle != null ? machine.needle.localEulerAngles.z : 0f;
            for (int i = 0; i < 8; i++)
            {
                Squeeze(bulbGrab);
                yield return new WaitForSeconds(0.15f);
            }
            Check("Eight trigger presses give eight pumps", m_Pumps == 8, $"pumps = {m_Pumps}");
            Check("Pressure rises well above systolic", machine.pressureMmHg > 150f, $"pressure = {machine.pressureMmHg:F0} mmHg");
            Check("Phase is Inflating while pumping", machine.phase == BPMachine.Phase.Inflating, machine.phase.ToString());
            yield return new WaitForSeconds(0.4f);
            float needleMoved = machine.needle != null ? Mathf.Abs(Mathf.DeltaAngle(needleStart, machine.needle.localEulerAngles.z)) : 0f;
            Check("Gauge needle moves with the pressure", needleMoved > 20f, $"needle moved {needleMoved:F0} degrees");

            // 5. cuff bleeds down and the reading completes (time sped up so the test is short)
            Time.timeScale = 8f;
            yield return WaitUntilOrTimeout(() => machine.phase == BPMachine.Phase.Complete, 60f);
            Time.timeScale = 1f;
            Check("Reading completes after the cuff deflates", machine.phase == BPMachine.Phase.Complete, machine.phase.ToString());
            Check("Reading is 122/78 (the fallback patient values)", m_Reading == new Vector2Int(122, 78), $"{m_Reading.x}/{m_Reading.y}");

            // 6. a new pump after a finished reading starts a fresh measurement
            Squeeze(bulbGrab);
            yield return null;
            Check("Pumping again starts a new measurement", machine.phase == BPMachine.Phase.Inflating && machine.pressureMmHg < 40f,
                  $"{machine.phase}, {machine.pressureMmHg:F0} mmHg");

            Finish();
        }

        static void Squeeze(XRGrabInteractable bulb) => bulb.activated.Invoke(new ActivateEventArgs { interactableObject = bulb });

        /// <summary>Puts an instrument at a point, at rest, as if a hand had just let go of it there.</summary>
        static void Place(Instrument instrument, Vector3 position)
        {
            var rb = instrument.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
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
                File.WriteAllText(Path.Combine(dir, "MusabSelfTest.txt"), m_Report.ToString());
            }
            catch (Exception e) { Debug.LogWarning("[SelfTest] Could not write the report file: " + e.Message); }
            failures = m_Failed;
            finished = true;
        }
    }
}
