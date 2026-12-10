// Visual upgrade of the rooms and of Maheen's and Sana's instruments, run as part of
// Tools > ER Responder > Finish > 1. Room Extras (re-run it after anyone rebuilds a room, then bake):
//  - Room surfaces: speckled vinyl floors, two-tone walls with a wainscot, bumper rail and skirting.
//  - Triage Bay (Maheen): ceiling light panels, bed number plates, a sink with cabinets, a hand
//    sanitiser, a sign over the door, bay outlines on the floor and a keep-clear hatch at the door.
//  - Corridor (Maheen): wainscot, rail, skirting and ceiling panels.
//  - Pulse oximeter (Maheen): rounded shells, hinge, bezel round the screen, power button, printed name.
//  - Trauma Bay (Sana): ceiling panels, an examination lamp over the bed, an IV pole with a drip to the
//    patient, an oxygen/suction wall panel, a sink with cabinets, a bed side rail and a floor outline.
//  - Trauma Bay tools (Sana): metal for the forceps, bowl and trolley, a clinical-waste label on the bin,
//    gauze texture on the dressing. Her meshes and the parts her scripts move are not changed.
// Everything added to a room goes in its Extras group (static, so it is baked).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ERResponder.Patients;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static partial class AyeshaBuilder
{
    static Dictionary<string, Mesh> s_Room;
    static Material s_Wall, s_WallLower, s_Rail, s_Skirting, s_Panel, s_Steel, s_Counter, s_Cabinet, s_Marking, s_Hatch;

    // ================================================================== shared surfaces and meshes

    static void RoomSurfaces()
    {
        Directory.CreateDirectory(TexDir);
        Directory.CreateDirectory(ModelDir);
        var speckle = Speckle();

        // Maheen's floor and walls (Triage Bay and corridor), Sana's floor and walls (Trauma Bay).
        Tint("Assets/Materials/Maheen/RoomFloor.mat", new Color(0.80f, 0.84f, 0.86f), speckle, 5f, 0.35f);
        Tint("Assets/Materials/Maheen/RoomWall.mat", new Color(0.94f, 0.95f, 0.93f), null, 1f, 0.12f);
        Tint("Assets/Materials/TraumaBay/FloorVinyl.mat", new Color(0.76f, 0.84f, 0.82f), speckle, 4f, 0.35f);
        Tint("Assets/Materials/TraumaBay/WallPaint.mat", new Color(0.94f, 0.95f, 0.93f), null, 1f, 0.12f);

        s_WallLower = Mat("WallLower", new Color(0.66f, 0.78f, 0.82f), 0.25f);
        s_Rail = Mat("WallRail", new Color(0.74f, 0.62f, 0.46f), 0.45f);
        s_Skirting = Mat("Skirting", new Color(0.30f, 0.33f, 0.36f), 0.3f);
        s_Panel = Mat("CeilingPanel", new Color(1f, 0.99f, 0.96f), 0.4f, new Color(1f, 0.97f, 0.90f) * 1.2f);
        s_Panel.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        s_Steel = Mat("RoomSteel", new Color(0.78f, 0.80f, 0.83f), 0.8f); s_Steel.SetFloat("_Metallic", 0.85f);
        s_Counter = Mat("Countertop", new Color(0.88f, 0.88f, 0.86f), 0.55f);
        s_Cabinet = Mat("Cabinet", new Color(0.62f, 0.74f, 0.80f), 0.35f);
        s_Marking = Mat("FloorMarking", new Color(0.95f, 0.78f, 0.12f), 0.3f);
        s_Hatch = Mat("KeepClearHatch", Color.white, 0.3f);
        s_Hatch.SetTexture("_BaseMap", Hatch());

        var meshes = new List<Mesh>
        {
            AyeshaMeshGen.RoundedBox("LightPanel", new Vector3(0.6f, 0.025f, 0.6f), 0.01f, 3),
            AyeshaMeshGen.RoundedBox("Counter", new Vector3(1.2f, 0.05f, 0.58f), 0.015f, 3),
            AyeshaMeshGen.RoundedBox("BaseCabinet", new Vector3(1.16f, 0.82f, 0.54f), 0.012f, 3),
            AyeshaMeshGen.RoundedBox("WallCabinet", new Vector3(1.16f, 0.6f, 0.34f), 0.012f, 3),
            AyeshaMeshGen.Flip(AyeshaMeshGen.Lathe("Basin", new[] { new Vector2(0.17f, 0f), new Vector2(0.16f, -0.03f), new Vector2(0.13f, -0.09f), new Vector2(0.06f, -0.12f), new Vector2(0f, -0.125f) }, 20)),
            AyeshaMeshGen.Capsule("TapRiser", Vector3.zero, new Vector3(0, 0.22f, 0), 0.012f, 0.012f, 10, 2),
            AyeshaMeshGen.Capsule("TapSpout", new Vector3(0, 0.22f, 0), new Vector3(0, 0.2f, 0.16f), 0.01f, 0.008f, 10, 2),
            AyeshaMeshGen.RoundedBox("Dispenser", new Vector3(0.11f, 0.22f, 0.09f), 0.015f, 3),
            AyeshaMeshGen.Capsule("IVPole", Vector3.zero, new Vector3(0, 1.95f, 0), 0.012f, 0.012f, 10, 2),
            AyeshaMeshGen.Capsule("IVLeg", Vector3.zero, new Vector3(0.28f, -0.02f, 0), 0.012f, 0.012f, 8, 2),
            AyeshaMeshGen.Capsule("IVHook", new Vector3(-0.12f, 1.93f, 0), new Vector3(0.12f, 1.93f, 0), 0.008f, 0.008f, 8, 2),
            AyeshaMeshGen.RoundedBox("IVBag", new Vector3(0.12f, 0.2f, 0.035f), 0.017f, 4),
            AyeshaMeshGen.RoundedBox("GasPanel", new Vector3(0.7f, 0.24f, 0.05f), 0.012f, 3),
            AyeshaMeshGen.Lathe("LampHead", new[] { new Vector2(0f, 0.1f), new Vector2(0.06f, 0.095f), new Vector2(0.2f, 0.04f), new Vector2(0.24f, 0f), new Vector2(0.235f, -0.01f) }, 24),
            AyeshaMeshGen.Capsule("Tube", Vector3.zero, new Vector3(1f, 0, 0), 0.015f, 0.015f, 8, 2),
        };
        // Every Finish run replaces the file, so make sure the meshes are fresh objects.
        // Static room meshes need lightmap UVs, or they bake black.
        foreach (var mesh in meshes) Unwrapping.GenerateSecondaryUVSet(mesh);
        s_Room = meshes.ToDictionary(m => m.name);   // before saving: the first mesh is renamed after the file
        SaveMeshes($"{ModelDir}/RoomMeshes.asset", meshes);
    }

    static void Tint(string path, Color c, Texture2D tex, float tiling, float smooth)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { Debug.LogWarning($"[RoomVisuals] Missing {path}"); return; }
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", smooth);
        m.SetTexture("_BaseMap", tex);
        m.SetTextureScale("_BaseMap", Vector2.one * tiling);
        EditorUtility.SetDirty(m);
    }

    static Texture2D Speckle()
    {
        string path = $"{TexDir}/VinylSpeckle.png";
        const int n = 256;
        var rng = new System.Random(11);
        var tex = new Texture2D(n, n, TextureFormat.RGB24, false);
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) tex.SetPixel(x, y, new Color(0.93f, 0.93f, 0.93f));
        for (int i = 0; i < 2600; i++)
        {
            int x = rng.Next(n), y = rng.Next(n);
            float v = rng.NextDouble() < 0.6 ? 0.72f + (float)rng.NextDouble() * 0.1f : 1f;
            int r = rng.NextDouble() < 0.8 ? 0 : 1;
            for (int dy = -r; dy <= r; dy++) for (int dx = -r; dx <= r; dx++)
                tex.SetPixel((x + dx + n) % n, (y + dy + n) % n, new Color(v, v, v));
        }
        return SavePng(tex, path, 256, TextureWrapMode.Repeat);
    }

    static Texture2D Hatch()
    {
        string path = $"{TexDir}/KeepClearHatch.png";
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGB24, false);
        var yellow = new Color(0.96f, 0.78f, 0.10f); var dark = new Color(0.12f, 0.12f, 0.12f);
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) tex.SetPixel(x, y, ((x + y) / 16) % 2 == 0 ? yellow : dark);
        return SavePng(tex, path, 128, TextureWrapMode.Repeat);
    }

    static Texture2D SavePng(Texture2D tex, string path, int maxSize, TextureWrapMode wrap)
    {
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        AssetDatabase.ImportAsset(path);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.maxTextureSize = maxSize; imp.wrapMode = wrap; imp.mipmapEnabled = true;
        imp.textureCompression = TextureImporterCompression.Compressed; imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    /// <summary>Renders a printed label (UI drawn by <paramref name="draw"/>) to a PNG texture.</summary>
    static Texture2D RenderPrint(string file, int w, int h, Color background, Action<RectTransform> draw)
    {
        var rt = new RenderTexture(w, h, 24);
        var cam = new GameObject("PrintCam", typeof(Camera)).GetComponent<Camera>();
        cam.orthographic = true; cam.orthographicSize = h / 2f; cam.aspect = (float)w / h;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = background;
        cam.transform.position = new Vector3(9000, 0, -10); cam.targetTexture = rt;
        cam.cullingMask = 1 << 30; cam.nearClipPlane = 0.1f; cam.farClipPlane = 100;
        var canvasGo = new GameObject("PrintCanvas", typeof(RectTransform), typeof(Canvas)) { layer = 30 };
        canvasGo.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var crt = (RectTransform)canvasGo.transform;
        crt.sizeDelta = new Vector2(w, h); crt.position = new Vector3(9000, 0, 0);
        draw(crt);
        foreach (var t in canvasGo.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 30;
        Canvas.ForceUpdateCanvases();
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        RenderTexture.active = null;
        Object.DestroyImmediate(cam.gameObject); Object.DestroyImmediate(canvasGo); rt.Release();
        return SavePng(tex, $"{TexDir}/{file}.png", 512, TextureWrapMode.Clamp);
    }

    static Text PrintText(RectTransform parent, string s, Vector2 pos, Vector2 size, int fs, FontStyle st, Color c)
    {
        var t = Label("Text", parent, s, fs, st); t.color = c;
        t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
        Place(t.rectTransform, pos, size); return t;
    }

    static GameObject Piece(string name, Transform parent, string mesh, Material mat, Vector3 pos, Quaternion? rot = null, Vector3? scale = null)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot ?? Quaternion.identity;
        go.transform.localScale = scale ?? Vector3.one;
        go.GetComponent<MeshFilter>().sharedMesh = s_Room[mesh];
        var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }

    /// <summary>A world-space sign: coloured plate with white text, readable from the side its forward points away from.</summary>
    static void Sign(Transform parent, string text, Vector3 pos, Quaternion rot, Vector2 size, Color plate, int fontSize, Color? textColor = null)
    {
        var go = new GameObject($"Sign: {text}", typeof(RectTransform), typeof(Canvas));
        go.transform.SetParent(parent, false);
        go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var rt = (RectTransform)go.transform;
        rt.sizeDelta = size * 1000f; rt.localScale = Vector3.one * 0.001f;
        rt.position = pos; rt.rotation = rot;
        var bg = Panel("Plate", rt, plate); Stretch(bg.rectTransform);
        var t = Label("Text", rt, text, fontSize, FontStyle.Bold); Stretch(t.rectTransform);
        t.color = textColor ?? Color.white;
    }

    /// <summary>Wainscot (lower wall colour), bumper rail at 1 m and skirting along a wall run from a to b (floor level).</summary>
    static void WallTrim(Transform parent, Vector3 a, Vector3 b, Vector3 inward)
    {
        Vector3 mid = (a + b) / 2; float len = Vector3.Distance(a, b);
        Quaternion rot = Quaternion.LookRotation(inward, Vector3.up);   // local x along the wall
        var run = new GameObject("Wall Trim").transform;
        run.SetParent(parent, false); run.SetPositionAndRotation(mid, rot);
        Shape(PrimitiveType.Cube, "Wainscot", run, new Vector3(0, 0.5f, 0.004f), new Vector3(len, 0.96f, 0.008f), s_WallLower, solid: false);
        Shape(PrimitiveType.Cube, "Skirting", run, new Vector3(0, 0.05f, 0.01f), new Vector3(len, 0.1f, 0.02f), s_Skirting, solid: false);
        Shape(PrimitiveType.Cube, "Rail", run, new Vector3(0, 0.99f, 0.02f), new Vector3(len, 0.06f, 0.035f), s_Rail, solid: false);
    }

    static void CeilingPanel(Transform parent, Vector3 pos) => Piece("Ceiling Light Panel", parent, "LightPanel", s_Panel, pos);

    static void SinkUnit(Transform parent, Vector3 floorCentre, Quaternion facing)
    {
        // Counter 1.2 m long along local x, 0.58 m deep; front faces local +z (into the room).
        var unit = new GameObject("Sink Unit").transform;
        unit.SetParent(parent, false); unit.SetPositionAndRotation(floorCentre, facing);
        Piece("Base Cabinet", unit, "BaseCabinet", s_Cabinet, new Vector3(0, 0.41f, 0));
        Piece("Counter", unit, "Counter", s_Counter, new Vector3(0, 0.845f, 0.01f));
        Piece("Basin", unit, "Basin", s_Steel, new Vector3(-0.25f, 0.873f, 0.02f), Quaternion.Euler(-90, 0, 0));
        Piece("Tap Riser", unit, "TapRiser", s_Steel, new Vector3(-0.25f, 0.87f, -0.2f));
        Piece("Tap Spout", unit, "TapSpout", s_Steel, new Vector3(-0.25f, 0.87f, -0.2f));
        Piece("Wall Cabinet", unit, "WallCabinet", s_Cabinet, new Vector3(0, 1.75f, -0.11f));
        foreach (float x in new[] { -0.29f, 0.29f })
            Shape(PrimitiveType.Cube, "Handle", unit, new Vector3(x, 0.66f, 0.275f), new Vector3(0.12f, 0.012f, 0.012f), s_Steel);
    }

    static void FloorStrip(Transform parent, Vector3 a, Vector3 b, float width = 0.05f)
    {
        Vector3 d = b - a; float len = d.magnitude;
        var s = Shape(PrimitiveType.Cube, "Floor Marking", parent, (a + b) / 2 + Vector3.up * 0.002f, new Vector3(width, 0.003f, len), s_Marking);
        s.transform.rotation = Quaternion.LookRotation(d / len, Vector3.up);
    }

    // ================================================================== Triage Bay (Maheen)

    static void TriageBayDetails(Transform extras)
    {
        var d = new GameObject("Room Details").transform; d.SetParent(extras, false);
        const float W = 2.7f, ZS = -3.4f, ZN = 1.2f;
        WallTrim(d, new Vector3(-W, 0, ZS), new Vector3(-W, 0, ZN), Vector3.right);
        WallTrim(d, new Vector3(W, 0, ZS), new Vector3(W, 0, ZN), Vector3.left);
        WallTrim(d, new Vector3(-W, 0, ZS), new Vector3(W, 0, ZS), Vector3.forward);
        WallTrim(d, new Vector3(-W, 0, ZN), new Vector3(-0.6f, 0, ZN), Vector3.back);
        WallTrim(d, new Vector3(0.6f, 0, ZN), new Vector3(W, 0, ZN), Vector3.back);
        foreach (var p in new[] { new Vector3(-1.4f, 0, -0.4f), new Vector3(1.4f, 0, -0.4f), new Vector3(-1.4f, 0, -2.3f), new Vector3(1.4f, 0, -2.3f) })
            CeilingPanel(d, new Vector3(p.x, 2.585f, p.z));

        // Sink and cabinets on the door wall, right of the door; sanitiser by the door.
        SinkUnit(d, new Vector3(1.95f, 0, ZN - 0.3f), Quaternion.Euler(0, 180, 0));
        var disp = Piece("Hand Sanitiser", d, "Dispenser", s_Counter, new Vector3(0.85f, 1.3f, ZN - 0.05f));
        Sign(d, "HAND HYGIENE", new Vector3(0.85f, 1.52f, ZN - 0.01f), Quaternion.identity, new Vector2(0.22f, 0.06f), new Color(0.15f, 0.5f, 0.35f), 28);
        Sign(d, "TRIAGE BAY", new Vector3(0, 2.3f, ZN - 0.01f), Quaternion.identity, new Vector2(0.6f, 0.13f), new Color(0.12f, 0.36f, 0.62f), 64);

        // Keep-clear hatch inside the door, bay outlines round each bed, bed number plates.
        var hatch = GameObject.CreatePrimitive(PrimitiveType.Quad);
        hatch.name = "Keep Clear Hatch"; Object.DestroyImmediate(hatch.GetComponent<Collider>());
        hatch.transform.SetParent(d, false);
        hatch.transform.SetPositionAndRotation(new Vector3(0, 0.002f, ZN - 0.25f), Quaternion.Euler(90, 0, 0));
        hatch.transform.localScale = new Vector3(1.2f, 0.4f, 1);
        var hr = hatch.GetComponent<MeshRenderer>(); hr.sharedMaterial = s_Hatch; hr.shadowCastingMode = ShadowCastingMode.Off;

        var scene = extras.gameObject.scene;
        var patients = Object.FindObjectsByType<PatientVitals>(FindObjectsSortMode.None).Where(p => p.gameObject.scene == scene)
            .OrderBy(p => p.patientId).ToArray();
        for (int i = 0; i < patients.Length; i++)
        {
            var pos = patients[i].transform.position; float side = Mathf.Sign(pos.x); float z = pos.z;
            FloorStrip(d, new Vector3(0.5f * side, 0, z - 0.6f), new Vector3(0.5f * side, 0, z + 0.6f));
            FloorStrip(d, new Vector3(0.5f * side, 0, z - 0.6f), new Vector3((W - 0.02f) * side, 0, z - 0.6f));
            FloorStrip(d, new Vector3(0.5f * side, 0, z + 0.6f), new Vector3((W - 0.02f) * side, 0, z + 0.6f));
            Sign(d, $"BED {i + 1}", new Vector3((W - 0.01f) * side, 2.05f, z), Quaternion.Euler(0, side > 0 ? 90 : -90, 0),
                 new Vector2(0.34f, 0.12f), new Color(0.12f, 0.36f, 0.62f), 70);
        }
        SetRoomStatic(d.gameObject);
    }

    // ================================================================== corridor (Maheen)

    static void CorridorDetails(Transform extras)
    {
        var d = new GameObject("Room Details").transform; d.SetParent(extras, false);
        WallTrim(d, new Vector3(-0.8f, 0, 1.3f), new Vector3(-0.8f, 0, 3.9f), Vector3.right);
        WallTrim(d, new Vector3(0.8f, 0, 1.3f), new Vector3(0.8f, 0, 3.9f), Vector3.left);
        CeilingPanel(d, new Vector3(0, 2.585f, 2.0f));
        CeilingPanel(d, new Vector3(0, 2.585f, 3.2f));
        SetRoomStatic(d.gameObject);
    }

    // ================================================================== Trauma Bay (Sana)

    static void TraumaBayDetails(Transform extras)
    {
        var room = extras.parent;   // TraumaBay_Root at (0, 0, 6)
        var d = new GameObject("Room Details").transform; d.SetParent(extras, false);
        d.SetPositionAndRotation(Vector3.zero, Quaternion.identity);   // children below use world positions
        Vector3 R(float x, float y, float z) => room.TransformPoint(new Vector3(x, y, z));
        const float H = 2.0f;   // half the inner room size
        WallTrim(d, R(-H, 0, -H), R(-H, 0, H), room.right);
        WallTrim(d, R(H, 0, -H), R(H, 0, H), -room.right);
        WallTrim(d, R(-H, 0, H), R(H, 0, H), -room.forward);
        WallTrim(d, R(-H, 0, -H), R(-0.6f, 0, -H), room.forward);
        WallTrim(d, R(0.6f, 0, -H), R(H, 0, -H), room.forward);
        // Sana's room has no ceiling; add one so looking up in the headset shows a ceiling, not the void.
        var ceiling = Shape(PrimitiveType.Cube, "Ceiling", d, R(0, 2.65f, 0), new Vector3(4.2f, 0.1f, 4.2f),
                            AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/TraumaBay/WallPaint.mat"), solid: true);
        ceiling.transform.rotation = room.rotation;
        CeilingPanel(d, R(0, 2.585f, -0.8f));
        CeilingPanel(d, R(0, 2.585f, 0.9f) + room.right * 0.7f);

        // Examination lamp over the bed (visual only: it is not a light).
        var lamp = new GameObject("Examination Lamp").transform; lamp.SetParent(d, false);
        lamp.position = R(0.15f, 0, 0.55f);
        Piece("Lamp Arm", lamp, "Tube", s_Steel, new Vector3(0.25f, 2.6f, 0), Quaternion.Euler(0, 0, -90), new Vector3(0.55f, 1, 1));
        Piece("Lamp Arm 2", lamp, "Tube", s_Steel, new Vector3(0.25f, 2.05f, 0), Quaternion.Euler(0, 0, 180), new Vector3(0.25f, 1, 1));
        Piece("Lamp Head", lamp, "LampHead", s_Counter, new Vector3(0, 1.95f, 0), Quaternion.Euler(-90, 0, 0));
        Shape(PrimitiveType.Cylinder, "Lamp Lens", lamp, new Vector3(0, 1.942f, 0), new Vector3(0.42f, 0.002f, 0.42f), s_Panel);

        // Oxygen / air / suction panel on the wall behind the bed head.
        var gas = new GameObject("Gas Panel").transform; gas.SetParent(d, false);
        gas.SetPositionAndRotation(R(0, 1.35f, H - 0.03f), room.rotation);
        Piece("Panel", gas, "GasPanel", s_Counter, Vector3.zero);
        Color[] outlet = { new Color(0.15f, 0.6f, 0.3f), new Color(0.92f, 0.92f, 0.92f), new Color(0.95f, 0.8f, 0.15f) };
        for (int i = 0; i < 3; i++)
            Shape(PrimitiveType.Cylinder, "Outlet", gas, new Vector3(-0.2f + i * 0.2f, 0, -0.03f), new Vector3(0.05f, 0.012f, 0.05f),
                  Mat($"GasOutlet{i}", outlet[i], 0.5f), Quaternion.Euler(90, 0, 0));
        Sign(d, "O2    AIR    SUCTION", R(0, 1.52f, H - 0.06f), room.rotation, new Vector2(0.6f, 0.05f),
             new Color(0.25f, 0.27f, 0.3f), 30);
        Sign(d, "TRAUMA 1", R(0, 2.15f, H - 0.01f), room.rotation, new Vector2(0.4f, 0.12f),
             new Color(0.62f, 0.14f, 0.14f), 64);

        // Sink and cabinets on the west wall; bed side rail on the far (left) side; outline round the bed.
        SinkUnit(d, R(-H + 0.3f, 0, -0.9f), room.rotation * Quaternion.Euler(0, 90, 0));
        foreach (float y in new[] { 0.98f, 1.08f })
            Piece("Bed Rail", d, "Tube", s_Steel, R(-0.48f, y, 0.15f), room.rotation * Quaternion.Euler(0, -90, 0), new Vector3(1.0f, 0.6f, 0.6f));
        foreach (float z in new[] { 0.15f, 1.15f })
            Shape(PrimitiveType.Cylinder, "Rail Post", d, R(-0.48f, 0.93f, z), new Vector3(0.018f, 0.08f, 0.018f), s_Steel);
        FloorStrip(d, R(-0.75f, 0, -0.6f), R(0.75f, 0, -0.6f));
        FloorStrip(d, R(-0.75f, 0, -0.6f), R(-0.75f, 0, 1.9f));
        FloorStrip(d, R(0.75f, 0, -0.6f), R(0.75f, 0, 0.2f));
        SetRoomStatic(d.gameObject);

        // IV pole by the bed head with a drip line to the patient's left forearm (moves with nothing, so static too).
        var iv = new GameObject("IV Pole").transform; iv.SetParent(d, false);
        iv.position = R(-0.6f, 0, 0.75f);
        Piece("Pole", iv, "IVPole", s_Steel, Vector3.zero);
        for (int i = 0; i < 5; i++) Piece("Leg", iv, "IVLeg", s_Steel, new Vector3(0, 0.05f, 0), Quaternion.Euler(0, i * 72, 0));
        Piece("Hook Bar", iv, "IVHook", s_Steel, Vector3.zero);
        var bagMat = Mat("IVBag", new Color(0.86f, 0.92f, 0.96f), 0.85f);
        Piece("Saline Bag", iv, "IVBag", bagMat, new Vector3(0.1f, 1.78f, 0));
        var patient = extras.GetComponentInChildren<PatientVitals>();
        if (patient != null)
        {
            Vector3 from = iv.TransformPoint(new Vector3(0.1f, 1.66f, 0));
            Vector3 to = patient.transform.TransformPoint(new Vector3(-0.25f, 0.115f, 0.0f));
            Vector3 dir = to - from;
            var line = Piece("Drip Line", d, "Tube", Mat("IVLine", new Color(0.9f, 0.93f, 0.95f), 0.8f), from,
                             Quaternion.FromToRotation(Vector3.right, dir.normalized), new Vector3(dir.magnitude, 0.2f, 0.2f));
            GameObjectUtility.SetStaticEditorFlags(line, 0);
        }
        SetRoomStatic(iv.gameObject);
    }

    // ================================================================== Trauma Bay tools (Sana)

    static void TraumaToolDetails()
    {
        void Metal(string path, float metallic, float smooth)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) return;
            m.SetFloat("_Metallic", metallic); m.SetFloat("_Smoothness", smooth); EditorUtility.SetDirty(m);
        }
        Metal("Assets/Materials/TraumaBay/InstrumentSteel.mat", 0.9f, 0.82f);
        Metal("Assets/Materials/TraumaBay/TrolleySteel.mat", 0.7f, 0.65f);
        Metal("Assets/Materials/TraumaBay/BedFrame.mat", 0.4f, 0.55f);
        Metal("Assets/Materials/TraumaBay/PyodineLiquid.mat", 0f, 0.92f);
        Metal("Assets/Materials/TraumaBay/GloveNitrile.mat", 0f, 0.55f);

        // Gauze weave on the dressing pad.
        string gauzePath = $"{TexDir}/GauzeWeave.png";
        var g = new Texture2D(64, 64, TextureFormat.RGB24, false);
        for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
        {
            bool thread = x % 4 == 0 || y % 4 == 0;
            float v = thread ? 0.86f : 0.98f;
            g.SetPixel(x, y, new Color(v, v, v * 0.98f));
        }
        var gauze = SavePng(g, gauzePath, 64, TextureWrapMode.Repeat);
        var pad = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/TraumaBay/BandagePad.mat");
        if (pad != null) { pad.SetTexture("_BaseMap", gauze); pad.SetTextureScale("_BaseMap", new Vector2(4, 4)); EditorUtility.SetDirty(pad); }

        // Clinical waste label on the front of the bin (the side facing the work area).
        var label = RenderPrint("ClinicalWasteLabel", 256, 192, new Color(0.98f, 0.82f, 0.10f), c =>
        {
            var k = new Color(0.08f, 0.08f, 0.08f);
            PrintText(c, "☣", new Vector2(0, 36), new Vector2(256, 90), 86, FontStyle.Normal, k);
            PrintText(c, "CLINICAL WASTE", new Vector2(0, -38), new Vector2(256, 30), 28, FontStyle.Bold, k);
            PrintText(c, "Used swabs and dressings only", new Vector2(0, -68), new Vector2(256, 20), 15, FontStyle.Normal, k);
        });
        var labelMat = Mat("ClinicalWasteLabel", Color.white, 0.3f);
        labelMat.SetTexture("_BaseMap", label);
        const string binPath = "Assets/Prefabs/Environment/TraumaBay/WasteBin.prefab";
        var bin = PrefabUtility.LoadPrefabContents(binPath);
        try
        {
            var old = bin.transform.Find("Clinical Waste Label");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            // Measure the bin body (the biggest renderer), not the pedal sticking out of the front.
            var body = bin.GetComponentsInChildren<MeshRenderer>(true)
                .OrderByDescending(r => r.bounds.size.x * r.bounds.size.y * r.bounds.size.z).First();
            var b = body.bounds;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Clinical Waste Label"; Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(bin.transform, false);
            float w = Mathf.Min(b.size.x * 0.7f, 0.2f);
            // Bins taper; sit the label on the surface at 60 % height (radius there is between the base and rim).
            float radius = Mathf.Min(b.extents.x, b.extents.z);
            q.transform.position = new Vector3(b.center.x, b.min.y + b.size.y * 0.6f, b.center.z + radius * 0.93f + 0.004f);
            q.transform.rotation = Quaternion.Euler(0, 180, 0);
            q.transform.localScale = new Vector3(w, w * 0.75f, 1);
            var qr = q.GetComponent<MeshRenderer>(); qr.sharedMaterial = labelMat; qr.shadowCastingMode = ShadowCastingMode.Off;
            PrefabUtility.SaveAsPrefabAsset(bin, binPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(bin); }
    }

    // ================================================================== pulse oximeter (Maheen)

    static void UpgradeOximeter()
    {
        const string path = "Assets/Prefabs/Instruments/Oximeter/PulseOximeter.prefab";
        var meshes = new List<Mesh>
        {
            AyeshaMeshGen.RoundedBox("OxiLower", new Vector3(0.036f, 0.012f, 0.056f), 0.005f, 4),
            AyeshaMeshGen.RoundedBox("OxiUpper", new Vector3(0.037f, 0.016f, 0.057f), 0.0065f, 4),
            AyeshaMeshGen.RoundedBox("OxiPad", new Vector3(0.026f, 0.010f, 0.054f), 0.004f, 3),
            AyeshaMeshGen.Capsule("OxiHinge", new Vector3(-0.016f, 0, -0.029f), new Vector3(0.016f, 0, -0.029f), 0.005f, 0.005f, 12, 2),
            AyeshaMeshGen.RoundedBox("OxiBezel", new Vector3(0.033f, 0.0016f, 0.045f), 0.003f, 3),
            AyeshaMeshGen.Lathe("OxiButton", new[] { new Vector2(0.0042f, 0f), new Vector2(0.0042f, 0.0012f), new Vector2(0.0034f, 0.0019f), new Vector2(0f, 0.002f) }, 14),
        };
        var m = meshes.ToDictionary(x => x.name);    // before saving: the first mesh is renamed after the file
        SaveMeshes($"{ModelDir}/OximeterMeshes.asset", meshes);
        var bezelMat = Mat("OximeterBezel", new Color(0.10f, 0.11f, 0.12f), 0.7f);
        var buttonMat = Mat("OximeterButton", new Color(0.85f, 0.2f, 0.2f), 0.5f);

        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            void Reshape(string child, string mesh, Vector3? pos = null)
            {
                var t = root.transform.Find(child);
                if (t == null) { Debug.LogWarning($"[RoomVisuals] Oximeter has no {child}"); return; }
                t.localScale = Vector3.one; t.localRotation = Quaternion.identity;
                if (pos.HasValue) t.localPosition = pos.Value;
                t.GetComponent<MeshFilter>().sharedMesh = m[mesh];
            }
            Reshape("LowerShell", "OxiLower");
            Reshape("UpperShell", "OxiUpper");
            Reshape("FingerPad", "OxiPad");
            Reshape("Hinge", "OxiHinge", Vector3.zero);
            foreach (var n in new[] { "Bezel", "Power Button", "Printed Name" })
            {
                var old = root.transform.Find(n); if (old != null) Object.DestroyImmediate(old.gameObject);
            }
            GameObject Add(string name, string mesh, Material mat, Vector3 pos)
            {
                var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(root.transform, false); go.transform.localPosition = pos;
                go.GetComponent<MeshFilter>().sharedMesh = m[mesh];
                var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off;
                return go;
            }
            Add("Bezel", "OxiBezel", bezelMat, new Vector3(0, 0.0192f, 0.003f));
            Add("Power Button", "OxiButton", buttonMat, new Vector3(0, 0.019f, -0.0225f)).transform.localRotation = Quaternion.Euler(-90, 0, 0);
            var screen = root.transform.Find("Screen");
            if (screen != null) screen.localPosition = new Vector3(0, 0.0207f, 0.003f);   // clear of the bezel

            // Printed name on the side of the lower shell.
            var nameGo = new GameObject("Printed Name", typeof(RectTransform), typeof(Canvas));
            nameGo.transform.SetParent(root.transform, false);
            nameGo.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var nrt = (RectTransform)nameGo.transform;
            nrt.sizeDelta = new Vector2(100, 20); nrt.localScale = Vector3.one * 0.0004f;
            nrt.localPosition = new Vector3(0.0182f, -0.011f, 0); nrt.localRotation = Quaternion.Euler(0, -90, 0);
            var t = Label("Text", nrt, "PULSE OXIMETER", 12, FontStyle.Bold); Stretch(t.rectTransform);
            t.color = new Color(0.16f, 0.42f, 0.70f);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Debug.Log($"[RoomVisuals] Pulse oximeter: {Triangles(root):N0} triangles");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
}
