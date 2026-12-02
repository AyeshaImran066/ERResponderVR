// Builds the Trauma Bay instrument prefabs from the Blender FBX files:
//   Forceps    - XRGrabInteractable + Instrument(kind Forceps), held at the finger grip, tips forward;
//                Week 2: ForcepsJaws (trigger closes the arms) + ForcepsClamp (picks up cotton at ClampPoint)
//   Bandage    - XRGrabInteractable + Instrument(kind Bandage), grabbed wherever the hand touches it;
//                Week 3: BandageDressing (fixed onto the cleaned wound by the WoundSite's DressingSocket)
//   CottonBall - physics prop, never grabbed by hand; Week 2: CottonBall state (dry / soaked / used)
//   Gloves     - physics prop; Week 2: XRSimpleInteractable + GloveWearable (grip puts them on both hands)
// It uses the team's existing interaction setup (XRI 3.3.2 XRGrabInteractable plus ERResponder.Instruments.Instrument)
// unchanged; the Week 2 behaviour is Sana's ERResponder.TraumaBay scripts added next to it.
// Menu: Tools > ER Responder > Sana > 2. Build Instrument Prefabs
using System.Linq;
using ERResponder.Instruments;
using ERResponder.TraumaBay;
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

        AddJaws(root, model.transform, tip, report);
        return root;
    }

    const float ClampPointBehindTip = 0.006f;

    // Week 2: the arms pivot on the Hinge empty, and a clamped cotton ball is held just behind the Tip.
    static void AddJaws(GameObject root, Transform model, Transform tip, SanaReport report)
    {
        var armL = SanaBuildUtil.FindDeep(model, "Forceps_ArmL");
        var armR = SanaBuildUtil.FindDeep(model, "Forceps_ArmR");
        var hinge = SanaBuildUtil.FindDeep(model, "Hinge");
        if (armL == null || armR == null || hinge == null || tip == null)
        {
            report.Error("Forceps: Forceps_ArmL, Forceps_ArmR, Hinge or Tip missing from Forceps.fbx; jaws not added");
            return;
        }

        var jaws = root.AddComponent<ForcepsJaws>();
        jaws.armLeft = armL;
        jaws.armRight = armR;
        jaws.hingePoint = hinge;
        jaws.tipPoint = tip;

        // On the centre line, 6 mm back from the tip, so the ball sits between the jaw ends.
        Vector3 h = root.transform.InverseTransformPoint(hinge.position);
        Vector3 t = root.transform.InverseTransformPoint(tip.position);
        Vector3 along = (t - h).normalized;
        var clampPoint = SanaBuildUtil.Group("ClampPoint", root.transform);
        clampPoint.transform.localPosition = t - along * ClampPointBehindTip;
        clampPoint.transform.localRotation = Quaternion.LookRotation(along, Vector3.up);

        root.AddComponent<ForcepsClamp>().clampPoint = clampPoint.transform;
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

        // Week 3: applied to the cleaned wound through its DressingSocket; Contact is the pad face.
        var contact = SanaBuildUtil.FindDeep(model.transform, "Contact");
        if (contact == null) report.Warn("Bandage: Contact empty missing from Bandage.fbx; the default pad height is used");
        root.AddComponent<BandageDressing>().contact = contact;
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

        // Week 2: dry / soaked / used state. Still not an Instrument and not grabbable by hand.
        var cotton = root.AddComponent<CottonBall>();
        cotton.renderers = model.GetComponentsInChildren<Renderer>(true);
        cotton.soakedMaterial = M.CottonPyodine;
        cotton.usedMaterial = M.CottonUsed;
        cotton.visual = model.transform;   // render-only child; the sphere collider stays on the root
        return root;
    }

    static GameObject BuildGloves(SanaReport report)
    {
        var root = new GameObject("Gloves");
        var model = SanaBuildUtil.AddModel(root, "Gloves", report, M.Glove);
        if (model == null) { Object.DestroyImmediate(root); return null; }

        AddBoxCollider(root, SanaBuildUtil.LocalBounds(root.transform), minThickness: 0.01f);
        AddBody(root, mass: 0.02f);

        // Week 2: select (grip) only, so the pair is never carried; GloveWearable puts it on both hands.
        root.AddComponent<XRSimpleInteractable>();
        var wearable = root.AddComponent<GloveWearable>();
        wearable.gloveMaterial = M.Glove;
        wearable.audioSource = SanaBuildUtil.AddAudio(root);
        wearable.wearClip = SanaBuildUtil.Clip(SanaPaths.SnapClip, report);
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
            var jaws = forceps.GetComponent<ForcepsJaws>();
            bool armsSet = jaws != null && jaws.armLeft != null && jaws.armRight != null;
            report.Check(armsSet && jaws.hingePoint != null && jaws.tipPoint != null,
                "Forceps: ForcepsJaws with both arms, Hinge and Tip assigned");
            if (armsSet)
                report.Check(jaws.armLeft != jaws.armRight && jaws.armLeft.IsChildOf(forceps.transform) && jaws.armRight.IsChildOf(forceps.transform),
                    "Forceps: jaw arms are two different parts of the forceps model");
            var clamp = forceps.GetComponent<ForcepsClamp>();
            report.Check(clamp != null && clamp.clampPoint != null && clamp.clampPoint.IsChildOf(forceps.transform),
                "Forceps: ForcepsClamp with its ClampPoint");
        }

        var bandage = SanaBuildUtil.ValidatePrefabBasics(SanaPaths.InstrumentPrefab("Bandage"), budget, report);
        if (bandage != null)
        {
            CheckGrabbable(bandage, InstrumentKind.Bandage, report);
            var dressing = bandage.GetComponent<BandageDressing>();
            report.Check(dressing != null && dressing.contact != null && dressing.contact.IsChildOf(bandage.transform),
                "Bandage: BandageDressing with its Contact (pad face) assigned");
        }

        foreach (var name in new[] { "CottonBall", "Gloves" })
        {
            var prop = SanaBuildUtil.ValidatePrefabBasics(SanaPaths.InstrumentPrefab(name), budget, report);
            if (prop == null) continue;
            report.Check(prop.GetComponent<Rigidbody>() != null, $"{name}: has a Rigidbody");
            report.Check(prop.GetComponents<Collider>().Any(c => !c.isTrigger), $"{name}: has a solid collider");
            if (prop.GetComponent<XRGrabInteractable>() != null)
                report.Warn($"{name}: is grabbable, but only the forceps and bandage should be carried by hand");
            report.Check(prop.GetComponent<Instrument>() == null, $"{name}: is not an Instrument (no InstrumentKind)");

            if (name == "CottonBall")
            {
                var cotton = prop.GetComponent<CottonBall>();
                report.Check(cotton != null && cotton.soakedMaterial != null, "CottonBall: CottonBall component with a soaked material");
                report.Check(prop.GetComponent<SphereCollider>() != null, "CottonBall: sphere collider on the root (centre, radius and release checks)");
                report.Check(cotton != null && cotton.visual != null && cotton.visual.parent == prop.transform &&
                             cotton.visual.GetComponentInChildren<Collider>(true) == null,
                    "CottonBall: visual child assigned, directly under the root, with no colliders");
            }
            else
            {
                var wearable = prop.GetComponent<GloveWearable>();
                report.Check(prop.GetComponent<XRSimpleInteractable>() != null, "Gloves: XRSimpleInteractable (select to put on)");
                report.Check(wearable != null && wearable.gloveMaterial != null, "Gloves: GloveWearable with a glove material");
            }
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
