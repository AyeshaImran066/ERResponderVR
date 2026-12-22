using System.Collections.Generic;
using System.Linq;
using ERResponder.Patients;
using ERResponder.Session;
using ERResponder.TraumaBay;
using ERResponder.UI;
using UnityEngine;

namespace ERResponder.Comfort
{
    /// <summary>Works out which step the user is on and the words for it. The step panel and the pointer arrow both use it.</summary>
    public static class SessionGuide
    {
        public enum Step { Practice, Pupils, Triage, GoToTraumaBay, Procedure, Done }

        /// <summary>Set by "Skip practice" in the start menu.</summary>
        public static bool practiceSkipped;

        public const string TagRules =
            "<color=#ff7a6e><b>RED</b></color>  if ANY of these is true:\n" +
            "     SpO2 under 90   |   upper BP over 160 or under 90\n" +
            "     breathing under 10 or over 28   |   pupils do not react\n" +
            "<color=#ffd23d><b>YELLOW</b></color>  not red, but pulse over 100 or SpO2 under 97\n" +
            "<color=#6ee787><b>GREEN</b></color>  everything is normal";

        const float k_TraumaBayReach = 2.7f;   // metres from the wound: inside the room, not yet in the corridor
        static WoundSite s_Wound;
        static readonly string[] k_PupilPatients = { "P1", "P2" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => practiceSkipped = false;

        public static Step Current(TutorialStation tutorial)
        {
            var rec = SessionData.current;
            if (rec == null) return Step.Practice;
            if (rec.procedureStatus == ProcedureStatus.Completed) return Step.Done;
            if (rec.procedureStatus == ProcedureStatus.InProgress) return Step.Procedure;
            bool started = practiceSkipped || rec.pupilChecks.Count > 0 || rec.triage.Count > 0;   // real work counts as past the practice
            if (tutorial != null && !tutorial.isComplete && !started) return Step.Practice;
            if (rec.triage.Count >= 4)
            {
                if (inTraumaBay) return Step.Procedure;
                return WrongTags(rec).Count > 0 ? Step.Triage : Step.GoToTraumaBay;
            }
            if (PupilsLeft(rec).Count > 0) return Step.Pupils;
            return Step.Triage;
        }

        /// <summary>Patients whose pupils still have to be checked. Checking the same patient twice counts once.</summary>
        public static List<string> PupilsLeft(SessionRecord rec) =>
            k_PupilPatients.Where(id => rec.pupilChecks.All(c => c.patientId != id)).ToList();

        /// <summary>Tags that do not fit their patient.</summary>
        public static List<TriageEntry> WrongTags(SessionRecord rec) =>
            rec.triage.Where(t => t.expected != TriageCategory.None && !t.isCorrect).OrderBy(t => t.patientId).ToList();

        /// <summary>True when the user is standing in the Trauma Bay.</summary>
        static bool inTraumaBay
        {
            get
            {
                if (s_Wound == null) s_Wound = Object.FindAnyObjectByType<WoundSite>();
                var cam = Camera.main;
                return s_Wound != null && cam != null &&
                       Vector3.ProjectOnPlane(cam.transform.position - s_Wound.transform.position, Vector3.up).magnitude < k_TraumaBayReach;
            }
        }

        /// <summary>Triage Bay patients without a tag, in order.</summary>
        public static List<PatientVitals> UntaggedPatients() =>
            Object.FindObjectsByType<PatientVitals>(FindObjectsSortMode.None)
                .Where(p => p.assignedTriage == TriageCategory.None && p.gameObject.scene.name == "ER_TriageBay")
                .OrderBy(p => p.patientId).ToList();

        public static void Compose(TutorialStation tutorial, out string title, out string body)
        {
            var rec = SessionData.current;
            switch (Current(tutorial))
            {
                case Step.Practice:
                    title = "STEP 1 of 6: Practice";
                    body = "Follow the arrow to the orange block on the grey stand.\n" +
                           "1. Point at it and hold GRIP (side button) to pick it up.\n" +
                           "2. Pull the TRIGGER (index finger) to use it.\n3. Let go of GRIP to put it down.";
                    break;
                case Step.Pupils:
                    title = "STEP 2 of 6: Check the pupils";
                    body = "Pick up the penlight from the trolley and pull the TRIGGER to switch it on. Hold it above the face and shine it into the eyes.\n" +
                           "Still to check: " + string.Join(" and ", PupilsLeft(rec).Select(id => "Patient " + id.Substring(1))) + ".";
                    break;
                case Step.Triage when rec.triage.Count >= 4:
                    var wrong = WrongTags(rec);
                    title = "STEP 3 of 6: Check the tags again";
                    body = (wrong.Count == 1 ? "This tag does not match the readings: " : "These tags do not match the readings: ") +
                           string.Join(", ", wrong.Select(t => t.displayName)) + ".\n" +
                           "Read the box on the wall, take the tag off and put on another colour. B or Y shows the rules.";
                    break;
                case Step.Triage:
                    title = $"STEP 3 of 6: Measure and tag ({rec.triage.Count} of 4 done)";
                    body = "On each patient use the oximeter (finger), BP cuff (upper arm) and stethoscope (chest). The box on the wall shows the readings.\n" +
                           "Then take a colour tag from the rack and put it on the LEFT WRIST.\n" +
                           "Still to tag: " + string.Join(", ", UntaggedPatients().Select(p => p.displayName)) + ".";
                    break;
                case Step.GoToTraumaBay:
                    title = "STEP 4 of 6: Go to the Trauma Bay";
                    body = "All four patients have the right tag. Go through the door and follow the blue line on the floor to the Trauma Bay.";
                    break;
                case Step.Procedure:
                    title = "STEP 5 of 6: Clean and dress the wound";
                    body = ProcedureText();
                    break;
                default:
                    title = "STEP 6 of 6: Finished";
                    body = "The wound is dressed. Read your results on the ending screen.";
                    break;
            }
        }

        static string ProcedureText()
        {
            var p = Object.FindAnyObjectByType<TraumaBayProcedure>();
            if (p == null) return "Clean the wound, then place the bandage.";
            if (!GlovedHands.areGloved && !p.HasDone(TraumaBayStep.WoundCleaned)) return "Put on the gloves: reach for them on the trolley and press GRIP.";
            if (!p.HasDone(TraumaBayStep.CottonClamped)) return "Pick up the forceps with GRIP. Put the tips on a cotton ball and hold the TRIGGER to grab it.";
            if (!p.HasDone(TraumaBayStep.CottonSoaked)) return "Keep holding the TRIGGER and dip the cotton ball in the brown pyodine bowl.";
            if (!p.HasDone(TraumaBayStep.WoundCleaned)) return "Touch the wound on the forearm with the wet cotton ball.";
            if (!p.HasDone(TraumaBayStep.CottonDisposed)) return "Hold the used cotton over the yellow bin and let go of the TRIGGER.";
            return "Pick up the bandage, hold it over the wound and let go of GRIP.";
        }
    }
}
