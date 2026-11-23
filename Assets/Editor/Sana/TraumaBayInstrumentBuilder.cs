// Builds the Trauma Bay instrument prefabs from the Blender FBX files:
//   Forceps    - XRGrabInteractable + Instrument(kind Forceps), held at the finger grip, tips forward
//   Bandage    - XRGrabInteractable + Instrument(kind Bandage), grabbed wherever the hand touches it
//   CottonBall - physics prop only (clamped by the forceps in Week 2, so not grabbable by hand)
//   Gloves     - physics prop only (put-on interaction is Week 2)
// It uses the team's existing interaction setup (XRI 3.3.2 XRGrabInteractable plus ERResponder.Instruments.Instrument)
// and adds no new runtime scripts.
// Menu: Tools > ER Responder > Sana > 2. Build Instrument Prefabs
using System.Linq;
using ERResponder.Instruments;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using M = SanaBuildUtil.Mats;

public static class TraumaBayInstrumentBuilder
{
    [MenuItem("Tools/ER Responder/Sana/2. Build Instrument Prefabs", priority = 2)]
    static void BuildMenu()
    {
        var report = new SanaReport("Build instrument prefabs");
        BuildAll(report);
        report.Finish();
    }

    public static void BuildAll(SanaReport report)
    {
        report.Section("Build instrument prefabs");
        Save(BuildForceps(report), "Forceps", report);
        Save(BuildBandage(report), "Bandage", report);
        Save(BuildCottonBall(report), "CottonBall", report);
        Save(BuildGloves(report), "Gloves", report);
        AssetDatabase.SaveAssets();
        Validate(report);
    }

    static void Save(GameObject root, string name, SanaReport report)
    {
        if (root != null) SanaBuildUtil.SavePrefab(root, SanaPaths.InstrumentPrefab(name), report);
    }

    // ------------------------------------------------------------ grabbable instruments

    static GameObject BuildForceps(SanaReport report)
    {
        var root = new GameObject("Forceps");
        var model = SanaBuildUtil.AddModel(root, "Forceps", report, M.Steel);
        if (model == null) { Object.DestroyImmediate(root); return null; }

        var bounds = SanaBuildUtil.LocalBounds(root.transform);
        AddBoxCollider(root, bounds, minThickness: 0.012f);
        AddBody(root, mass: 0.03f);

        // Hold point at the finger grip, pointing towards the tips, so the forceps sit in the hand
        // like a pencil instead of wherever the hand first touched them.
        var grip = SanaBuildUtil.FindDeep(model.transform, "Grip");
        var tip = SanaBuildUtil.FindDeep(model.transform, "Tip");
        var attach = SanaBuildUtil.Group("AttachPoint", root.transform);
        if (grip != null && tip != null)
        {
            Vector3 g = root.transform.InverseTransformPoint(grip.position);
            Vector3 forward = root.transform.InverseTransformPoint(tip.position) - g;
            attach.transform.localPosition = g;
            attach.transform.localRotation = Quaternion.LookRotation(forward.normalized, Vector3.up);
        }
        else
        {
            report.Error("Forceps: Grip or Tip empty missing from Forceps.fbx; attach point left at the pivot");
        }

        var grab = MakeGrabbable(root, dynamicAttach: false);
        grab.attachTransform = attach.transform;
        root.AddComponent<Instrument>().kind = InstrumentKind.Forceps;
        return root;
    }

    static GameObject BuildBandage(SanaReport report)
    {
        var root = new GameObject("Bandage");
        var model = SanaBuildUtil.AddModel(root, "Bandage", report, M.BandageBacking, ("Bandage_Pad", M.BandagePad));
        if (model == null) { Object.DestroyImmediate(root); return null; }

        AddBoxCollider(root, SanaBuildUtil.LocalBounds(root.transform), minThickness: 0.008f);
        AddBody(root, mass: 0.01f);
        MakeGrabbable(root, dynamicAttach: true);
        root.AddComponent<Instrument>().kind = InstrumentKind.Bandage;
        return root;
    }

    // ------------------------------------------------------------ physics props (not grabbable in Week 1)

    static GameObject BuildCottonBall(SanaReport report)
    {
        var root = new GameObject("CottonBall");
        var model = SanaBuildUtil.AddModel(root, "CottonBall", report, M.Cotton);
        if (model == null) { Object.DestroyImmediate(root); return null; }

        var b = SanaBuildUtil.LocalBounds(root.transform);
        var sphere = root.AddComponent<SphereCollider>();
        sphere.center = b.center;
        sphere.radius = Mathf.Min(b.extents.x, b.extents.z);
        var body = AddBody(root, mass: 0.002f);
        body.angularDamping = 2f;   // stops it rolling across the tray
        return root;
    }

    static GameObject BuildGloves(SanaReport report)
    {
        var root = new GameObject("Gloves");
        var model = SanaBuildUtil.AddModel(root, "Gloves", report, M.Glove);
        if (model == null) { Object.DestroyImmediate(root); return null; }

        AddBoxCollider(root, SanaBuildUtil.LocalBounds(root.transform), minThickness: 0.01f);
        AddBody(root, mass: 0.02f);
        return root;
    }

    // ------------------------------------------------------------ helpers

    static void AddBoxCollider(GameObject root, Bounds b, float minThickness)
    {
        var size = new Vector3(Mathf.Max(b.size.x, minThickness), Mathf.Max(b.size.y, minThickness), Mathf.Max(b.size.z, minThickness));
        // Keep the bottom of the collider on y = 0 so the object rests on surfaces at its pivot height.
        SanaBuildUtil.Box(root, new Vector3(b.center.x, b.min.y + size.y / 2f, b.center.z), size);
    }

    static Rigidbody AddBody(GameObject root, float mass)
    {
        var body = root.AddComponent<Rigidbody>();
        body.mass = mass;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;   // small, thin objects
        return body;
    }

    static XRGrabInteractable MakeGrabbable(GameObject root, bool dynamicAttach)
    {
        var grab = root.AddComponent<XRGrabInteractable>();
        grab.throwOnDetach = true;           // same as the team's other instruments
        grab.useDynamicAttach = dynamicAttach;
        return grab;
    }

    // ------------------------------------------------------------ validation

    public static void Validate(SanaReport report)
    {
        report.Section("Instrument prefabs (Assets/Prefabs/Instruments)");
        int budget = SanaBuildUtil.InstrumentTriangleBudget;

        var forceps = SanaBuildUtil.ValidatePrefabBasics(SanaPaths.InstrumentPrefab("Forceps"), budget, report);
        if (forceps != null)
        {
            var grab = CheckGrabbable(forceps, InstrumentKind.Forceps, report);
            if (grab != null)
            {
                report.Check(grab.attachTransform != null && grab.attachTransform.IsChildOf(forceps.transform),
                    "Forceps: attach transform set to its AttachPoint");
                report.Check(!grab.useDynamicAttach, "Forceps: fixed grip (dynamic attach off)");
            }
        }

        var bandage = SanaBuildUtil.ValidatePrefabBasics(SanaPaths.InstrumentPrefab("Bandage"), budget, report);
        if (bandage != null) CheckGrabbable(bandage, InstrumentKind.Bandage, report);

        foreach (var name in new[] { "CottonBall", "Gloves" })
        {
            var prop = SanaBuildUtil.ValidatePrefabBasics(SanaPaths.InstrumentPrefab(name), budget, report);
            if (prop == null) continue;
            report.Check(prop.GetComponent<Rigidbody>() != null, $"{name}: has a Rigidbody");
            report.Check(prop.GetComponents<Collider>().Any(c => !c.isTrigger), $"{name}: has a solid collider");
            if (prop.GetComponent<XRGrabInteractable>() != null)
                report.Warn($"{name}: is grabbable, but Week 1 only makes the forceps and bandage grabbable");
        }
    }

    static XRGrabInteractable CheckGrabbable(GameObject prefab, InstrumentKind kind, SanaReport report)
    {
        string n = prefab.name;
        var grab = prefab.GetComponent<XRGrabInteractable>();
        var instrument = prefab.GetComponent<Instrument>();
        report.Check(grab != null, $"{n}: has XRGrabInteractable on the root");
        report.Check(prefab.GetComponent<Rigidbody>() != null, $"{n}: has a Rigidbody");
        report.Check(prefab.GetComponents<Collider>().Any(c => !c.isTrigger), $"{n}: has a solid collider on the root");
        report.Check(instrument != null && instrument.kind == kind, $"{n}: Instrument kind is {kind}");
        report.Check(prefab.GetComponentsInChildren<XRBaseInteractor>(true).Length == 0, $"{n}: contains no interactors");
        if (grab != null) report.Check(grab.throwOnDetach, $"{n}: throw on detach, as for the team's other instruments");
        return grab;
    }
}
