// Builds the Trauma Bay furniture prefabs in Assets/Prefabs/Environment/TraumaBay:
//   HospitalBed, MedicalTrolley  - blockout from Unity primitives (well under 5,000 tris)
//   WasteBin, PyodineBowl        - Blender FBX from Assets/Models/TraumaBay
// All four are static scenery with simple box colliders. The bin and the bowl also get a trigger zone
// (DisposalZone, DipZone). Week 2: the bowl's DipZone gets PyodineDipZone (soaks clamped cotton), and
//   WoundSite                    - flat wound disc + marker ring + cleaning zone (WoundSite component)
// is added. Week 3: the bin's DisposalZone gets ClinicalWasteZone (cotton let go in it is thrown away) and
// reaches a little above the rim; the WoundSite gets a DressingSocket (the team's InstrumentSocket, Accepts =
// Bandage, plus WoundDressing, which keeps it off until the wound is clean and fixes the dressing in place).
// Menu: Tools > ER Responder > Sana > 1. Build Environment Prefabs
using ERResponder.Instruments;
using ERResponder.TraumaBay;
using UnityEditor;
using UnityEngine;
using M = SanaBuildUtil.Mats;

public static class TraumaBayPropsBuilder
{
    [MenuItem("Tools/ER Responder/Sana/1. Build Environment Prefabs", priority = 1)]
    static void BuildMenu()
    {
        var report = new SanaReport("Build environment prefabs");
        BuildAll(report);
        report.Finish();
    }

    public static void BuildAll(SanaReport report)
    {
        report.Section("Build environment prefabs");
        SanaBuildUtil.SavePrefab(BuildBed(), SanaPaths.EnvironmentPrefab("HospitalBed"), report);
        SanaBuildUtil.SavePrefab(BuildTrolley(), SanaPaths.EnvironmentPrefab("MedicalTrolley"), report);

        var bin = BuildWasteBin(report);
        if (bin != null) SanaBuildUtil.SavePrefab(bin, SanaPaths.EnvironmentPrefab("WasteBin"), report);
        var bowl = BuildPyodineBowl(report);
        if (bowl != null) SanaBuildUtil.SavePrefab(bowl, SanaPaths.EnvironmentPrefab("PyodineBowl"), report);
        SanaBuildUtil.SavePrefab(BuildWoundSite(report), SanaPaths.EnvironmentPrefab("WoundSite"), report);

        AssetDatabase.SaveAssets();
        Validate(report);
    }

    // ------------------------------------------------------------ hospital bed (head towards +Z)

    const float BedSurfaceTop = 0.81f;   // top of the Sheet below

    static GameObject BuildBed()
    {
        var root = new GameObject("HospitalBed");
        var t = root.transform;
        SanaBuildUtil.Shape(PrimitiveType.Cube, "Deck", t, new Vector3(0f, 0.62f, 0f), new Vector3(0.92f, 0.08f, 2.02f), M.BedFrame);
        SanaBuildUtil.Shape(PrimitiveType.Cube, "Mattress", t, new Vector3(0f, 0.73f, 0f), new Vector3(0.88f, 0.14f, 1.96f), M.Mattress);
        SanaBuildUtil.Shape(PrimitiveType.Cube, "Sheet", t, new Vector3(0f, 0.805f, -0.18f), new Vector3(0.89f, 0.01f, 1.50f), M.Linen);
        SanaBuildUtil.Shape(PrimitiveType.Cube, "Pillow", t, new Vector3(0f, 0.845f, 0.76f), new Vector3(0.55f, 0.09f, 0.34f), M.Linen);
        SanaBuildUtil.Shape(PrimitiveType.Cube, "Headboard", t, new Vector3(0f, 0.86f, 1.03f), new Vector3(0.94f, 0.48f, 0.04f), M.BedFrame);
        SanaBuildUtil.Shape(PrimitiveType.Cube, "Footboard", t, new Vector3(0f, 0.79f, -1.03f), new Vector3(0.94f, 0.34f, 0.04f), M.BedFrame);

        var wheelRot = Quaternion.Euler(0f, 0f, 90f);
        foreach (var x in new[] { -0.40f, 0.40f })
        foreach (var z in new[] { -0.92f, 0.92f })
        {
            SanaBuildUtil.Shape(PrimitiveType.Cube, "Leg", t, new Vector3(x, 0.33f, z), new Vector3(0.06f, 0.48f, 0.06f), M.BedFrame);
            SanaBuildUtil.Shape(PrimitiveType.Cylinder, "Wheel", t, new Vector3(x, 0.05f, z), new Vector3(0.10f, 0.02f, 0.10f), M.Rubber, false, wheelRot);
        }

        // One solid box for the body of the bed, one for the headboard and one for the pillow. The body box goes up
        // to the top of the sheet, not just the mattress: a bandage is thinner than the sheet, so on the mattress
        // it would lie hidden underneath it.
        SanaBuildUtil.Box(root, new Vector3(0f, BedSurfaceTop / 2f, 0f), new Vector3(0.94f, BedSurfaceTop, 2.02f));
        SanaBuildUtil.Box(root, new Vector3(0f, 0.86f, 1.03f), new Vector3(0.94f, 0.48f, 0.04f));
        SanaBuildUtil.Box(root, new Vector3(0f, 0.845f, 0.76f), new Vector3(0.55f, 0.09f, 0.34f));
        SanaBuildUtil.SetStatic(root);
        return root;
    }

    // ------------------------------------------------------------ dressing trolley (long side along Z)

    static GameObject BuildTrolley()
    {
        var root = new GameObject("MedicalTrolley");
        var t = root.transform;
        float top = TraumaBayLayout.TrolleyTop;
        // Tray, lips and shelf are solid so instruments rest on them and cannot roll off.
        SanaBuildUtil.Shape(PrimitiveType.Cube, "Tray", t, new Vector3(0f, top - 0.015f, 0f), new Vector3(0.45f, 0.03f, 0.60f), M.TrolleySteel, true);
        SanaBuildUtil.Shape(PrimitiveType.Cube, "LipFront", t, new Vector3(0f, top + 0.015f, -0.295f), new Vector3(0.45f, 0.03f, 0.01f), M.TrolleySteel, true);
        SanaBuildUtil.Shape(PrimitiveType.Cube, "LipBack", t, new Vector3(0f, top + 0.015f, 0.295f), new Vector3(0.45f, 0.03f, 0.01f), M.TrolleySteel, true);
        SanaBuildUtil.Shape(PrimitiveType.Cube, "LipLeft", t, new Vector3(-0.22f, top + 0.015f, 0f), new Vector3(0.01f, 0.03f, 0.60f), M.TrolleySteel, true);
        SanaBuildUtil.Shape(PrimitiveType.Cube, "LipRight", t, new Vector3(0.22f, top + 0.015f, 0f), new Vector3(0.01f, 0.03f, 0.60f), M.TrolleySteel, true);
        SanaBuildUtil.Shape(PrimitiveType.Cube, "Shelf", t, new Vector3(0f, 0.30f, 0f), new Vector3(0.45f, 0.02f, 0.60f), M.TrolleySteel, true);

        var axisX = Quaternion.Euler(0f, 0f, 90f);
        foreach (var x in new[] { -0.205f, 0.205f })
        foreach (var z in new[] { -0.28f, 0.28f })
        {
            SanaBuildUtil.Shape(PrimitiveType.Cube, "Leg", t, new Vector3(x, 0.46f, z), new Vector3(0.025f, 0.76f, 0.025f), M.TrolleySteel);
            SanaBuildUtil.Shape(PrimitiveType.Cylinder, "Wheel", t, new Vector3(x, 0.04f, z), new Vector3(0.08f, 0.015f, 0.08f), M.Rubber, false, axisX);
        }
        foreach (var x in new[] { -0.18f, 0.18f })
            SanaBuildUtil.Shape(PrimitiveType.Cube, "HandlePost", t, new Vector3(x, top + 0.05f, -0.31f), new Vector3(0.015f, 0.10f, 0.015f), M.TrolleySteel);
        SanaBuildUtil.Shape(PrimitiveType.Cylinder, "HandleBar", t, new Vector3(0f, top + 0.10f, -0.31f), new Vector3(0.02f, 0.19f, 0.02f), M.TrolleySteel, false, axisX);

        SanaBuildUtil.SetStatic(root);
        return root;
    }

    // ------------------------------------------------------------ FBX props

    static GameObject BuildWasteBin(SanaReport report)
    {
        var root = new GameObject("WasteBin");
        var model = SanaBuildUtil.AddModel(root, "WasteBin", report, M.BinYellow, ("Bin_Pedal", M.BinPedal));
        if (model == null) { Object.DestroyImmediate(root); return null; }

        // AddModel centres on the whole model, but the pedal sticks out at the front. Centre on the bin
        // body instead so the round body lines up with the wall colliders below.
        var body = SanaBuildUtil.FindDeep(model.transform, "Bin_Body");
        if (body != null)
        {
            var bodyBounds = SanaBuildUtil.LocalBounds(body);
            var centre = root.transform.InverseTransformPoint(body.TransformPoint(bodyBounds.center));
            model.transform.localPosition -= new Vector3(centre.x, 0f, centre.z);
        }
        else report.Warn("WasteBin: Bin_Body not found in WasteBin.fbx; bin centred on the whole model");

        // Open-topped bin: a floor and four walls, so a dropped cotton ball falls inside.
        const float h = 0.425f, half = 0.135f, wall = 0.02f;
        SanaBuildUtil.Box(root, new Vector3(0f, 0.015f, 0f), new Vector3(0.27f, 0.03f, 0.27f));
        SanaBuildUtil.Box(root, new Vector3(half, h / 2f, 0f), new Vector3(wall, h, 0.29f));
        SanaBuildUtil.Box(root, new Vector3(-half, h / 2f, 0f), new Vector3(wall, h, 0.29f));
        SanaBuildUtil.Box(root, new Vector3(0f, h / 2f, half), new Vector3(0.29f, h, wall));
        SanaBuildUtil.Box(root, new Vector3(0f, h / 2f, -half), new Vector3(0.29f, h, wall));

        var disposal = AddTriggerZone(root, "DisposalZone", SanaBuildUtil.FindDeep(model.transform, "DisposalPoint"),
            new Vector3(0f, 0.25f, 0f), new Vector3(0.22f, 0.30f, 0.22f), report);

        // Week 3: the disposal area runs from near the bin floor to DisposalAboveRim over the rim, centred on the
        // opening, so letting go just over the opening counts (the ball then falls in). It stays inside the walls.
        var box = disposal.GetComponent<BoxCollider>();
        Vector3 p = disposal.transform.localPosition;   // DisposalPoint, in bin space
        const float bottom = 0.05f;
        float top = h + DisposalAboveRim;
        box.center = new Vector3(-p.x, (bottom + top) / 2f - p.y, -p.z);
        box.size = new Vector3(0.22f, top - bottom, 0.22f);

        var waste = disposal.AddComponent<ClinicalWasteZone>();
        waste.zone = box;
        waste.audioSource = SanaBuildUtil.AddAudio(disposal);
        waste.disposeClip = SanaBuildUtil.Clip(SanaPaths.SnapClip, report);

        SanaBuildUtil.SetStatic(root);
        return root;
    }

    /// <summary>How far above the bin rim (metres) a release still counts as "in the bin".</summary>
    public const float DisposalAboveRim = 0.12f;

    static GameObject BuildPyodineBowl(SanaReport report)
    {
        var root = new GameObject("PyodineBowl");
        var model = SanaBuildUtil.AddModel(root, "PyodineBowl", report, M.Steel, ("Bowl_Liquid", M.Pyodine));
        if (model == null) { Object.DestroyImmediate(root); return null; }

        // Solid up to the liquid surface, so a cotton ball pressed into the bowl stops at the pyodine.
        SanaBuildUtil.Box(root, new Vector3(0f, 0.015f, 0f), new Vector3(0.12f, 0.03f, 0.12f));
        var dip = AddTriggerZone(root, "DipZone", SanaBuildUtil.FindDeep(model.transform, "DipPoint"),
            new Vector3(0f, 0.035f, 0f), new Vector3(0.10f, 0.02f, 0.10f), report);
        // Week 2: the trigger box is the dipping area (resize it on the DipZone to change it).
        var soak = dip.AddComponent<PyodineDipZone>();
        soak.zone = dip.GetComponent<BoxCollider>();
        SanaBuildUtil.SetStatic(root);
        return root;
    }

    // ------------------------------------------------------------ wound (Week 2)

    /// <summary>
    /// The wound the cotton is dabbed on. Pivot on the skin surface, flat in X/Z. It is a placeholder
    /// disc until the patient model exists, so it is a separate prefab that can be moved onto the patient.
    /// </summary>
    static GameObject BuildWoundSite(SanaReport report)
    {
        var root = new GameObject("WoundSite");
        var t = root.transform;
        // Cylinder primitives are 2 units tall, so y scale 0.0005 = 1 mm thick.
        var wound = SanaBuildUtil.Shape(PrimitiveType.Cylinder, "Wound", t, new Vector3(0f, 0.0006f, 0f), new Vector3(0.045f, 0.0005f, 0.028f), M.WoundRaw);
        var ring = SanaBuildUtil.Shape(PrimitiveType.Cylinder, "Marker", t, new Vector3(0f, 0.0002f, 0f), new Vector3(0.062f, 0.0002f, 0.044f), M.WoundMarker);

        // Cleaning zone: a little larger than the wound and up to 3 cm above the skin.
        SanaBuildUtil.Box(root, new Vector3(0f, 0.012f, 0f), new Vector3(0.07f, 0.03f, 0.05f), trigger: true);

        var site = root.AddComponent<WoundSite>();
        site.zone = root.GetComponent<BoxCollider>();
        site.woundRenderer = wound.GetComponent<Renderer>();
        site.cleanedMaterial = M.WoundCleaned;
        site.marker = ring.GetComponent<Renderer>();
        site.audioSource = SanaBuildUtil.AddAudio(root);
        site.dabClip = SanaBuildUtil.Clip(SanaPaths.SnapClip, report);
        site.wrongClip = SanaBuildUtil.Clip(SanaPaths.WrongClip, report);

        AddDressingSocket(root, site, report);
        return root;
    }

    // Wound surface (top of the 1 mm disc above), the gap left under the pad, and the bandage's pad height
    // (Contact empty in Bandage.fbx). The attach pose is recomputed at runtime from the real bandage.
    const float WoundSurface = 0.0011f, PadLift = 0.0004f, DefaultPadHeight = 0.0035f;
    const float DressingSocketHeight = 0.02f, DressingSocketRadius = 0.06f;

    /// <summary>
    /// Week 3: where the dressing goes. The team's InstrumentSocket (Accepts = Bandage, Site = Wound, snaps on
    /// release) with WoundDressing next to it. The socket starts switched off; WoundDressing turns it on once
    /// the wound is clean.
    /// </summary>
    static void AddDressingSocket(GameObject root, WoundSite site, SanaReport report)
    {
        var socketGo = SanaBuildUtil.Group("DressingSocket", root.transform);
        socketGo.transform.localPosition = new Vector3(0f, DressingSocketHeight, 0f);
        var trigger = socketGo.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = DressingSocketRadius;

        // Bandage root pose: turned pad-down (180 degrees about X), pad just above the wound surface.
        var attach = SanaBuildUtil.Group("DressingAttach", socketGo.transform);
        attach.transform.localPosition = new Vector3(0f, WoundSurface + PadLift + DefaultPadHeight - DressingSocketHeight, 0f);
        attach.transform.localRotation = Quaternion.Euler(180f, 0f, 0f);

        var socket = socketGo.AddComponent<InstrumentSocket>();
        socket.accepts = InstrumentKind.Bandage;
        socket.site = BodySite.Wound;
        socket.requireReleaseBeforeSnap = true;
        socket.attachTransform = attach.transform;
        // Serialized field rather than the socketActive setter, which expects a running socket.
        var so = new SerializedObject(socket);
        var active = so.FindProperty("m_SocketActive");
        if (active != null) { active.boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); }
        else report.Warn("WoundSite: XRSocketInteractor.m_SocketActive not found; WoundDressing switches the socket off at runtime anyway");

        var dressing = socketGo.AddComponent<WoundDressing>();
        dressing.wound = site;
        dressing.attachPoint = attach.transform;
        dressing.releaseWindowSeconds = WoundDressing.DefaultReleaseWindowSeconds;
        dressing.audioSource = SanaBuildUtil.AddAudio(socketGo);
        dressing.appliedClip = SanaBuildUtil.Clip(SanaPaths.SnapClip, report);
        dressing.wrongClip = SanaBuildUtil.Clip(SanaPaths.WrongClip, report);
    }

    /// <summary>Trigger volume centred on a Blender empty (or a fallback position).</summary>
    static GameObject AddTriggerZone(GameObject root, string name, Transform marker, Vector3 fallback, Vector3 size, SanaReport report)
    {
        var zone = SanaBuildUtil.Group(name, root.transform);
        if (marker != null)
            zone.transform.localPosition = root.transform.InverseTransformPoint(marker.position);
        else
        {
            zone.transform.localPosition = fallback;
            report.Warn($"{root.name}: marker for {name} not found in the FBX; used a fallback position");
        }
        SanaBuildUtil.Box(zone, Vector3.zero, size, trigger: true);
        return zone;
    }

    // ------------------------------------------------------------ validation

    public static void Validate(SanaReport report)
    {
        report.Section("Environment prefabs (Assets/Prefabs/Environment/TraumaBay)");
        int budget = SanaBuildUtil.FurnitureTriangleBudget;

        var bed = SanaBuildUtil.ValidatePrefabBasics(SanaPaths.EnvironmentPrefab("HospitalBed"), budget, report);
        if (bed != null)
        {
            var mattress = SanaBuildUtil.FindDeep(bed.transform, "Mattress");
            float top = mattress != null ? mattress.localPosition.y + mattress.localScale.y / 2f : -1f;
            report.Check(Mathf.Abs(top - TraumaBayLayout.BedMattressTop) < 0.02f, $"HospitalBed: mattress top at {top:0.00} m (about 0.8 m)");
            CheckSolid(bed, report);
            var sheet = SanaBuildUtil.FindDeep(bed.transform, "Sheet");
            float sheetTop = sheet != null ? sheet.localPosition.y + sheet.localScale.y / 2f : -1f;
            bool rests = false, pillow = false;
            foreach (var b in bed.GetComponents<BoxCollider>())
            {
                if (b.isTrigger) continue;
                float boxTop = b.center.y + b.size.y / 2f;
                rests |= b.size.z > 1.9f && Mathf.Abs(boxTop - sheetTop) < 0.002f;
                pillow |= Mathf.Abs(boxTop - 0.89f) < 0.002f;
            }
            report.Check(rests, $"HospitalBed: solid up to the top of the sheet ({sheetTop:0.00} m), so a dropped bandage stays visible");
            report.Check(pillow, "HospitalBed: the pillow is solid");
        }

        var trolley = SanaBuildUtil.ValidatePrefabBasics(SanaPaths.EnvironmentPrefab("MedicalTrolley"), budget, report);
        if (trolley != null)
        {
            var tray = SanaBuildUtil.FindDeep(trolley.transform, "Tray");
            float top = tray != null ? tray.localPosition.y + tray.localScale.y / 2f : -1f;
            report.Check(Mathf.Abs(top - TraumaBayLayout.TrolleyTop) < 0.005f, $"MedicalTrolley: tray top at {top:0.000} m");
            CheckSolid(trolley, report);
        }

        var bin = SanaBuildUtil.ValidatePrefabBasics(SanaPaths.EnvironmentPrefab("WasteBin"), budget, report);
        if (bin != null)
        {
            CheckSolid(bin, report);
            CheckTrigger(bin, "DisposalZone", report);
            var waste = bin.GetComponentInChildren<ClinicalWasteZone>(true);
            report.Check(waste != null && waste.zone != null && waste.zone.isTrigger && waste.gameObject.name == "DisposalZone",
                "WasteBin: DisposalZone has ClinicalWasteZone using its trigger box");
            if (waste != null && waste.zone != null)
            {
                // Collider.bounds is empty on prefab assets, so work it out from the transforms (bin space).
                var z = waste.zone;
                float centreY = bin.transform.InverseTransformPoint(z.transform.TransformPoint(z.center)).y;
                float halfY = z.size.y * Mathf.Abs(z.transform.lossyScale.y) / 2f;
                report.Check(centreY + halfY > 0.425f && centreY - halfY > 0.02f,
                    $"WasteBin: disposal area from {centreY - halfY:0.00} m to {centreY + halfY:0.00} m (above the floor, past the 0.43 m rim)");
            }
        }

        var bowl = SanaBuildUtil.ValidatePrefabBasics(SanaPaths.EnvironmentPrefab("PyodineBowl"), SanaBuildUtil.InstrumentTriangleBudget, report);
        if (bowl != null)
        {
            CheckSolid(bowl, report);
            CheckTrigger(bowl, "DipZone", report);
            var dip = bowl.GetComponentInChildren<PyodineDipZone>(true);
            report.Check(dip != null && dip.zone != null && dip.zone.isTrigger && dip.gameObject.name == "DipZone",
                "PyodineBowl: DipZone has PyodineDipZone using its trigger box");
        }

        var wound = SanaBuildUtil.ValidatePrefabBasics(SanaPaths.EnvironmentPrefab("WoundSite"), SanaBuildUtil.InstrumentTriangleBudget, report);
        if (wound != null)
        {
            var site = wound.GetComponent<WoundSite>();
            report.Check(site != null && site.zone != null && site.zone.isTrigger, "WoundSite: WoundSite with a trigger cleaning zone");
            report.Check(site != null && site.woundRenderer != null && site.cleanedMaterial != null && site.marker != null,
                "WoundSite: wound renderer, cleaned material and marker assigned");
            bool solid = false;
            foreach (var c in wound.GetComponentsInChildren<Collider>(true)) solid |= !c.isTrigger;
            report.Check(!solid, "WoundSite: no solid colliders (the forceps and cotton pass over it freely)");

            var socket = wound.GetComponentInChildren<InstrumentSocket>(true);
            report.Check(socket != null && socket.accepts == InstrumentKind.Bandage && socket.site == BodySite.Wound && socket.requireReleaseBeforeSnap,
                "WoundSite: DressingSocket is an InstrumentSocket for the Bandage on the Wound, snapping on release");
            var dressing = socket != null ? socket.GetComponent<WoundDressing>() : null;
            report.Check(dressing != null && dressing.wound == site && dressing.attachPoint != null && socket.attachTransform == dressing.attachPoint,
                "WoundSite: WoundDressing with its WoundSite and the socket's attach point");
            report.Check(dressing != null && Mathf.Approximately(dressing.releaseWindowSeconds, 1.5f),
                $"WoundSite: release window is {(dressing != null ? dressing.releaseWindowSeconds : 0f):0.0} s (1.5 s)");
            if (socket != null && socket.socketActive)
                report.Warn("WoundSite: dressing socket is saved switched on; WoundDressing switches it off at runtime until the wound is clean");
            else report.Info("WoundSite: dressing socket starts switched off (on once the wound is clean)");
            var trigger = socket != null ? socket.GetComponent<SphereCollider>() : null;
            report.Check(trigger != null && trigger.isTrigger, "WoundSite: dressing socket has a trigger sphere");
        }
    }

    static void CheckSolid(GameObject prefab, SanaReport report)
    {
        bool solid = false;
        foreach (var c in prefab.GetComponentsInChildren<Collider>(true)) solid |= !c.isTrigger;
        report.Check(solid, $"{prefab.name}: has a solid collider");
    }

    static void CheckTrigger(GameObject prefab, string zone, SanaReport report)
    {
        var t = SanaBuildUtil.FindDeep(prefab.transform, zone);
        var c = t != null ? t.GetComponent<BoxCollider>() : null;
        report.Check(c != null && c.isTrigger, $"{prefab.name}: has trigger zone {zone}");
    }
}
