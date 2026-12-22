using System.Linq;
using ERResponder.Instruments;
using ERResponder.TraumaBay;
using ERResponder.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace ERResponder.Comfort
{
    /// <summary>An orange arrow that bobs above the thing the current step is about, so a new user can find it.</summary>
    [DisallowMultipleComponent]
    public class StepPointer : MonoBehaviour
    {
        static StepPointer s_Instance;

        MeshRenderer m_Renderer;
        TutorialStation m_Tutorial;
        Transform m_Target;
        float m_Height, m_NextPoll;

        public static void Ensure()
        {
            if (s_Instance != null) return;
            var go = new GameObject("Step Pointer");
            DontDestroyOnLoad(go);
            s_Instance = go.AddComponent<StepPointer>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Instance = null;

        void Awake()
        {
            gameObject.AddComponent<MeshFilter>().sharedMesh = Cone(0.05f, 0.12f, 12);
            m_Renderer = gameObject.AddComponent<MeshRenderer>();
            m_Renderer.shadowCastingMode = ShadowCastingMode.Off;
            m_Renderer.enabled = false;
        }

        void LateUpdate()
        {
            if (Time.time >= m_NextPoll)
            {
                m_NextPoll = Time.time + 0.4f;
                if (m_Tutorial == null) m_Tutorial = FindAnyObjectByType<TutorialStation>();
                // Uses the practice block's own orange material, which is always in the build.
                if (m_Renderer.sharedMaterial == null && m_Tutorial != null && m_Tutorial.practiceRenderer != null)
                    m_Renderer.sharedMaterial = m_Tutorial.practiceRenderer.sharedMaterial;
                m_Target = FindTarget(out m_Height);
            }
            bool show = m_Target != null && StartMenu.hasStarted && !StartMenu.isOpen && m_Renderer.sharedMaterial != null;
            m_Renderer.enabled = show;
            if (show) transform.position = m_Target.position + Vector3.up * (m_Height + 0.03f * Mathf.Sin(Time.time * 4f));
        }

        Transform FindTarget(out float height)
        {
            height = 0.22f;
            switch (SessionGuide.Current(m_Tutorial))
            {
                case SessionGuide.Step.Practice:
                    return m_Tutorial != null && m_Tutorial.practiceObject != null && !m_Tutorial.practiceObject.isSelected ? m_Tutorial.practiceObject.transform : null;
                case SessionGuide.Step.Pupils:
                    var light = FindAnyObjectByType<Penlight>();
                    if (light == null) return null;
                    var inst = light.GetComponent<Instrument>();
                    if (inst == null || !inst.isHeld) return light.transform;
                    var left = SessionGuide.PupilsLeft(Session.SessionData.current);
                    var eyes = FindObjectsByType<Patients.PatientEyes>(FindObjectsSortMode.None).FirstOrDefault(e => e.patient != null && left.Contains(e.patient.patientId));
                    height = 0.6f;
                    return eyes != null && eyes.eyes.Length > 0 ? eyes.eyes[0] : null;
                case SessionGuide.Step.Triage:
                    var next = SessionGuide.UntaggedPatients().FirstOrDefault();
                    if (next == null)
                    {
                        var wrong = SessionGuide.WrongTags(Session.SessionData.current).FirstOrDefault();
                        if (wrong != null) next = FindObjectsByType<Patients.PatientVitals>(FindObjectsSortMode.None).FirstOrDefault(p => p.patientId == wrong.patientId);
                    }
                    height = 0.85f;
                    return next != null ? next.transform : null;
                case SessionGuide.Step.GoToTraumaBay:
                    var wound = FindAnyObjectByType<WoundSite>();
                    height = 0.6f;
                    return wound != null ? wound.transform : null;
                case SessionGuide.Step.Procedure:
                    return ProcedureTarget(ref height);
                default: return null;
            }
        }

        static Transform ProcedureTarget(ref float height)
        {
            var p = FindAnyObjectByType<TraumaBayProcedure>();
            if (p == null) return null;
            if (!GlovedHands.areGloved && !p.HasDone(TraumaBayStep.WoundCleaned)) return p.gloves != null ? p.gloves.transform : null;
            if (!p.HasDone(TraumaBayStep.CottonClamped)) return p.forceps.Count > 0 ? p.forceps[0].transform : null;
            if (!p.HasDone(TraumaBayStep.CottonSoaked)) return p.dipZones.Count > 0 ? p.dipZones[0].transform : null;
            if (!p.HasDone(TraumaBayStep.WoundCleaned)) return p.wound != null ? p.wound.transform : null;
            if (!p.HasDone(TraumaBayStep.CottonDisposed)) { height = 0.45f; return p.wasteZones.Count > 0 ? p.wasteZones[0].transform : null; }
            var bandage = FindAnyObjectByType<BandageDressing>();
            if (bandage != null && !bandage.isHeldByHand && !bandage.isApplied) return bandage.transform;
            return p.wound != null && !p.isComplete ? p.wound.transform : null;
        }

        // Tip down, at the origin.
        static Mesh Cone(float radius, float height, int sides)
        {
            var v = new Vector3[sides * 6];
            var tri = new int[sides * 6];
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides, b = (i + 1) * Mathf.PI * 2f / sides;
                var pa = new Vector3(Mathf.Cos(a) * radius, height, Mathf.Sin(a) * radius);
                var pb = new Vector3(Mathf.Cos(b) * radius, height, Mathf.Sin(b) * radius);
                int k = i * 6;
                v[k] = Vector3.zero; v[k + 1] = pa; v[k + 2] = pb;
                v[k + 3] = new Vector3(0f, height, 0f); v[k + 4] = pb; v[k + 5] = pa;
                for (int j = 0; j < 6; j++) tri[k + j] = k + j;
            }
            var m = new Mesh { name = "StepPointer", vertices = v, triangles = tri };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
