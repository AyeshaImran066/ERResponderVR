// Visual upgrade of Ayesha's models: patients (the human model from
// Tools/Blender/Ayesha), the penlight and the triage tags (meshes and textures generated here).
//
// The prefabs are changed IN PLACE (PrefabUtility.LoadPrefabContents): the root, the sockets, the eye
// roots and pupils, the torso, the penlight lens and tip all keep their identity, so every room that
// already uses these prefabs (Maheen's Triage Bay, the Trauma Bay extras, Test_Ayesha) shows the new
// look without any scene changes, and their overrides (profiles, breathing) still apply.
//
// Tools > ER Responder > Ayesha > 8. Visual Upgrade (needs graphics: the tag print is rendered).
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ERResponder.Instruments;
using ERResponder.Patients;
using ERResponder.Triage;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

public static partial class AyeshaBuilder
{
    const string ModelDir = "Assets/Models/Ayesha";
    const string TexDir = "Assets/Textures/Ayesha";

    [MenuItem("Tools/ER Responder/Ayesha/9. Patient Model")]
    public static void PatientModelOnly()
    {
        UpgradePatient();
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Tools/ER Responder/Ayesha/8. Visual Upgrade")]
    public static void VisualUpgrade()
    {
        Directory.CreateDirectory(ModelDir);
        Directory.CreateDirectory(TexDir);
        UpgradePatient();
        UpgradePenlight();
        UpgradeTriageTags();
        AssetDatabase.SaveAssets();
        Debug.Log("[VisualUpgrade] Done");
    }

    // ================================================================== patient

    const string PatientModel = ModelDir + "/Patient.fbx";

    /// <summary>
    /// The human patient model: made in Blender by Tools/Blender/Ayesha/patient_model.py (see the README there for
    /// the source and licence), in the prefab's own space, so every part sits at the origin of "Body".
    /// </summary>
    static void UpgradePatient()
    {
        ImportPatientModel();
        var parts = AssetDatabase.LoadAllAssetsAtPath(PatientModel).OfType<Mesh>().ToDictionary(m => m.name);
        if (parts.Count == 0) { Debug.LogError($"[VisualUpgrade] {PatientModel} is missing; run patient_model.py first"); return; }

        var skin = Mat("PatientSkin", Color.white, 0.38f);
        skin.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/PatientSkin.png"));
        skin.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/PatientSkin_Normal.png"));
        skin.EnableKeyword("_NORMALMAP");
        var hair = Mat("PatientHair", Color.white, 0.32f);
        hair.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/PatientHair.png"));
        hair.SetFloat("_Cull", (float)CullMode.Off);      // thin locks and hair edges are seen from both sides
        var gown = Mat("PatientGown", Color.white, 0.12f);
        gown.SetTexture("_BaseMap", GownPrint());
        gown.SetTextureScale("_BaseMap", new Vector2(3, 3));
        gown.SetFloat("_Cull", (float)CullMode.Off);      // the inside of the sleeves and neckline
        var sheet = Mat("PatientSheet", new Color(0.93f, 0.94f, 0.95f), 0.08f);
        sheet.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/BlanketWeave.png"));
        var white = Mat("EyeWhite", new Color(0.88f, 0.86f, 0.84f), 0.8f);
        var iris = Mat("EyeIris", Color.white, 0.7f);
        foreach (var m in new[] { skin, hair, gown, sheet, white, iris }) EditorUtility.SetDirty(m);

        var root = PrefabUtility.LoadPrefabContents(PatientPrefab);
        try
        {
            var body = root.transform.Find("Body");
            var torso = body.Find("Torso");
            foreach (Transform c in body.Cast<Transform>().ToArray()) if (c != torso) Object.DestroyImmediate(c.gameObject);

            Renderer Part(string name, string mesh, Material mat)
            {
                var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(body, false);
                go.GetComponent<MeshFilter>().sharedMesh = parts[mesh];
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off;
                return r;
            }

            // The gown is the Torso object itself, which is kept: breathing raises it from the mattress up.
            torso.localPosition = Vector3.zero;
            torso.localRotation = Quaternion.identity;
            torso.localScale = Vector3.one;
            torso.GetComponent<MeshFilter>().sharedMesh = parts["Gown"];
            var gownR = torso.GetComponent<MeshRenderer>(); gownR.sharedMaterial = gown;

            Renderer headM = Part("Head (man)", "Head_M", skin), headF = Part("Head (woman)", "Head_F", skin);
            Renderer hairM = Part("Hair (man)", "Hair_M", hair), hairF = Part("Hair (woman)", "Hair_F", hair);
            Renderer longHair = Part("Long Hair", "LongHair", hair), beard = Part("Beard", "Beard", hair);
            Renderer arms = Part("Arms", "Arms", skin);
            Part("Blanket", "Blanket", sheet);

            // Eyes: keep the eye roots and pupils (PatientEyes uses them); tinted irises.
            var irisR = new List<Renderer>();
            var eyeMesh = AyeshaMeshGen.Ellipsoid("Ball", Vector3.zero, Vector3.one * 0.5f, 14, 10);
            foreach (var e in root.transform.Find("Eyes").GetComponentsInChildren<Transform>(true))
            {
                if (e.name == "Eyeball") { e.GetComponent<MeshFilter>().sharedMesh = eyeMesh; e.GetComponent<MeshRenderer>().sharedMaterial = white; }
                if (e.name == "Iris") { var r = e.GetComponent<MeshRenderer>(); r.sharedMaterial = iris; irisR.Add(r); }
            }

            // The socket markers were Unity's own spheres: 768 triangles each for a 2 cm ball.
            foreach (var marker in root.GetComponentsInChildren<ERResponder.Instruments.SocketIndicator>(true))
                if (marker.marker != null) marker.marker.GetComponent<MeshFilter>().sharedMesh = eyeMesh;

            var look = root.GetComponent<PatientAppearance>();
            if (look == null) look = root.AddComponent<PatientAppearance>();
            look.patient = root.GetComponent<PatientVitals>();
            look.SetRenderers(new[] { headM, headF, arms }, new Renderer[0], new[] { hairM, hairF }, new Renderer[] { gownR },
                              irisR.ToArray(), new[] { longHair }, new[] { beard });
            look.SetHeads(new[] { headM, hairM }, new[] { headF, hairF });

            BuildBodyColliders(root);

            SaveMeshes($"{ModelDir}/PatientMeshes.asset", new List<Mesh> { eyeMesh });
            PrefabUtility.SaveAsPrefabAsset(root, PatientPrefab);
            Debug.Log($"[VisualUpgrade] Patient: {Triangles(root):N0} triangles");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static void ImportPatientModel()
    {
        AssetDatabase.Refresh();
        if (AssetImporter.GetAtPath(PatientModel) is ModelImporter model)
        {
            model.materialImportMode = ModelImporterMaterialImportMode.None;
            model.animationType = ModelImporterAnimationType.None;
            model.importAnimation = false;
            model.importCameras = model.importLights = model.importBlendShapes = false;
            model.importNormals = ModelImporterNormals.Import;
            model.importTangents = ModelImporterTangents.CalculateMikk;
            model.isReadable = false;
            model.SaveAndReimport();
        }
        void Texture(string name, bool normal, int size, bool clamp)
        {
            if (!(AssetImporter.GetAtPath($"{TexDir}/{name}.png") is TextureImporter t)) return;
            t.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            t.maxTextureSize = size;
            t.mipmapEnabled = true;
            t.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            t.SaveAndReimport();
        }
        Texture("PatientSkin", false, 1024, true);
        Texture("PatientSkin_Normal", true, 1024, true);
        Texture("PatientHair", false, 256, false);
        Texture("BlanketWeave", false, 256, false);
    }

    static Texture2D GownPrint()
    {
        string path = $"{TexDir}/GownPrint.png";
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGB24, false);
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            // Small diamond print on white (the gown colour tints it).
            int dx = Mathf.Abs((x % 16) - 8), dy = Mathf.Abs((y % 16) - 8);
            bool diamond = dx + dy <= 2;
            bool dot = ((x + 8) % 16 == 0) && ((y + 8) % 16 == 0);
            float v = diamond ? 0.72f : dot ? 0.85f : 1f;
            tex.SetPixel(x, y, new Color(v, v, v));
        }
        File.WriteAllBytes(path, tex.EncodeToPNG());
        AssetDatabase.ImportAsset(path);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.maxTextureSize = 64; imp.wrapMode = TextureWrapMode.Repeat; imp.filterMode = FilterMode.Bilinear;
        imp.textureCompression = TextureImporterCompression.Compressed; imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ================================================================== penlight

    static void UpgradePenlight()
    {
        var meshes = new List<Mesh>();
        var navy = Mat("PenlightBody", new Color(0.10f, 0.20f, 0.42f), 0.6f);
        var steel = Mat("PenlightSteel", new Color(0.78f, 0.80f, 0.83f), 0.85f);
        steel.SetFloat("_Metallic", 0.9f);
        var rubber = Mat("PenlightGrip", new Color(0.12f, 0.12f, 0.13f), 0.25f);
        var band = Mat("PenlightBand", new Color(0.95f, 0.95f, 0.95f), 0.4f);

        var root = PrefabUtility.LoadPrefabContents(PenlightPrefab);
        try
        {
            foreach (Transform c in root.transform.Cast<Transform>().ToArray())
                if (c.name != "Lens" && c.name != "Tip") Object.DestroyImmediate(c.gameObject);

            Renderer Part(string name, Mesh mesh, Material mat)
            {
                meshes.Add(mesh);
                var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(root.transform, false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off;
                return r;
            }
            Vector2 P(float r, float z) => new Vector2(r, z);
            // Length 0.142 m along +Z, the beam end at +Z.
            Part("Tail Button", AyeshaMeshGen.Lathe("PenTailButton", new[] { P(0, -0.0715f), P(0.0028f, -0.0712f), P(0.0034f, -0.0700f), P(0.0034f, -0.0685f) }, 14, closeEnd: true), steel);
            Part("Tail Cap", AyeshaMeshGen.Lathe("PenTailCap", new[] { P(0.0050f, -0.0688f), P(0.0064f, -0.0680f), P(0.0068f, -0.0660f), P(0.0068f, -0.0560f), P(0.0066f, -0.0552f) }, 18, closeStart: true), steel);
            Part("Barrel", AyeshaMeshGen.Lathe("PenBarrel", new[] { P(0.0066f, -0.0552f), P(0.0066f, 0.0480f) }, 18), navy);
            Part("Grip", AyeshaMeshGen.Lathe("PenGrip", new[] { P(0.0067f, 0.012f), P(0.00705f, 0.0135f), P(0.00705f, 0.0365f), P(0.0067f, 0.038f) }, 18), rubber);
            Part("Print Band", AyeshaMeshGen.Lathe("PenBand", new[] { P(0.00668f, -0.008f), P(0.00668f, -0.002f) }, 18), band);
            Part("Head", AyeshaMeshGen.Lathe("PenHead", new[] { P(0.0066f, 0.0478f), P(0.0070f, 0.0520f), P(0.0076f, 0.0600f), P(0.0076f, 0.0680f), P(0.0071f, 0.0700f), P(0.0060f, 0.0702f) }, 18), steel);
            // Pocket clip along the barrel, with a ball at its end.
            var clip = Part("Pocket Clip", AyeshaMeshGen.RoundedBox("PenClip", new Vector3(0.0042f, 0.0016f, 0.05f), 0.0007f, 2), steel);
            clip.transform.localPosition = new Vector3(0, 0.0079f, -0.034f);
            var ball = Part("Clip Ball", AyeshaMeshGen.Ellipsoid("PenClipBall", new Vector3(0, 0.0079f, -0.0105f), new Vector3(0.0026f, 0.0022f, 0.0032f), 10, 6), steel);

            // Lens: a slightly domed disc at the head (the Lens object is kept: Penlight switches its material).
            var lens = root.transform.Find("Lens");
            lens.localPosition = Vector3.zero; lens.localRotation = Quaternion.identity; lens.localScale = Vector3.one;
            var lensMesh = AyeshaMeshGen.Lathe("PenLens", new[] { P(0.0060f, 0.0700f), P(0.0045f, 0.0712f), P(0f, 0.0717f) }, 18);
            meshes.Add(lensMesh);
            lens.GetComponent<MeshFilter>().sharedMesh = lensMesh;
            root.transform.Find("Tip").localPosition = new Vector3(0, 0, 0.0720f);

            SaveMeshes($"{ModelDir}/PenlightMeshes.asset", meshes);
            PrefabUtility.SaveAsPrefabAsset(root, PenlightPrefab);
            Debug.Log($"[VisualUpgrade] Penlight: {Triangles(root):N0} triangles");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // ================================================================== triage tags

    static void UpgradeTriageTags()
    {
        var meshes = new List<Mesh>();
        const float W = 0.055f, L = 0.09f, T = 0.0016f;
        var card = AyeshaMeshGen.RoundedCard("TriageCard", W, L, T, 0.006f, 4, new Vector2(0.5f, 0.97f));
        var eyelet = AyeshaMeshGen.Torus("TagEyelet", new Vector3(0, 0, L / 2 - 0.007f), 0.0034f, 0.0011f, 14, 5);
        var band = AyeshaMeshGen.Torus("TagElastic", Vector3.zero, 0.014f, 0.0011f, 20, 5);
        meshes.AddRange(new[] { card, eyelet, band });
        SaveMeshes($"{ModelDir}/TriageTagMeshes.asset", meshes);
        var steel = Mat("PenlightSteel", new Color(0.78f, 0.80f, 0.83f), 0.85f);
        var elastic = Mat("TagElastic", new Color(0.82f, 0.36f, 0.20f), 0.3f);

        var tags = new (TriageCategory cat, string word, string sub, string roman, Color band, Color text)[]
        {
            (TriageCategory.Red, "IMMEDIATE", "Priority 1", "I", new Color(0.82f, 0.10f, 0.09f), Color.white),
            (TriageCategory.Yellow, "DELAYED", "Priority 2", "II", new Color(0.97f, 0.80f, 0.10f), new Color(0.1f, 0.1f, 0.1f)),
            (TriageCategory.Green, "MINOR", "Priority 3", "III", new Color(0.13f, 0.58f, 0.24f), Color.white),
            (TriageCategory.Black, "EXPECTANT", "Deceased / expectant", "0", new Color(0.07f, 0.07f, 0.08f), Color.white),
        };
        foreach (var tg in tags)
        {
            var print = TagPrint(tg.cat.ToString(), tg.word, tg.sub, tg.roman, tg.band, tg.text);
            var mat = Mat($"TagPrint{tg.cat}", Color.white, 0.25f);
            mat.SetTexture("_BaseMap", print);

            string path = $"{TagDir}/TriageTag_{tg.cat}.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                foreach (Transform c in root.transform.Cast<Transform>().ToArray()) Object.DestroyImmediate(c.gameObject);
                GameObject Part(string name, Mesh mesh, Material m)
                {
                    var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                    go.transform.SetParent(root.transform, false);
                    go.GetComponent<MeshFilter>().sharedMesh = mesh;
                    var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off;
                    return go;
                }
                Part("Card", card, mat);
                Part("Eyelet", eyelet, steel);
                var loop = Part("Elastic Loop", band, elastic);
                loop.transform.localPosition = new Vector3(0, 0.0012f, L / 2 + 0.002f);
                loop.transform.localScale = new Vector3(0.55f, 1f, 0.85f);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                if (tg.cat == TriageCategory.Red) Debug.Log($"[VisualUpgrade] Triage tag: {Triangles(root):N0} triangles");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }

    /// <summary>Renders the printed face of a triage tag (colour band, category, lines to fill in) to a PNG.</summary>
    static Texture2D TagPrint(string file, string word, string sub, string roman, Color bandColor, Color textColor)
    {
        const int w = 256, h = 418;
        var rt = new RenderTexture(w, h, 24);
        var camGo = new GameObject("TagCam", typeof(Camera));
        var cam = camGo.GetComponent<Camera>();
        cam.orthographic = true; cam.orthographicSize = h / 2f; cam.aspect = (float)w / h;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.97f, 0.96f, 0.92f);
        cam.transform.position = new Vector3(5000, 0, -10); cam.targetTexture = rt;
        cam.cullingMask = 1 << 31; cam.nearClipPlane = 0.1f; cam.farClipPlane = 100;

        var canvasGo = new GameObject("TagCanvas", typeof(RectTransform), typeof(Canvas));
        canvasGo.layer = 31;
        var canvas = canvasGo.GetComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace;
        var crt = (RectTransform)canvasGo.transform;
        crt.sizeDelta = new Vector2(w, h); crt.position = new Vector3(5000, 0, 0);

        void Box(Vector2 pos, Vector2 size, Color c)
        {
            var img = Panel("Box", crt, c); img.gameObject.layer = 31; img.raycastTarget = false;
            Place(img.rectTransform, pos, size);
        }
        Text Txt(string s, Vector2 pos, Vector2 size, int fs, FontStyle st, Color c, TextAnchor a = TextAnchor.MiddleCenter)
        {
            var t = Label("Txt", crt, s, fs, st); t.gameObject.layer = 31; t.color = c; t.alignment = a;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            Place(t.rectTransform, pos, size); return t;
        }
        // Band across the top 42 % (the end with the eyelet and elastic).
        float bandH = h * 0.42f;
        Box(new Vector2(0, h / 2f - bandH / 2f), new Vector2(w, bandH), bandColor);
        Txt(roman, new Vector2(0, h / 2f - 82), new Vector2(w, 70), 58, FontStyle.Bold, textColor);
        Txt(word, new Vector2(0, h / 2f - 134), new Vector2(w, 40), 30, FontStyle.Bold, textColor);
        Txt(sub, new Vector2(0, h / 2f - 160), new Vector2(w, 24), 16, FontStyle.Normal, textColor);
        var ink = new Color(0.18f, 0.18f, 0.2f);
        Txt("TRIAGE TAG", new Vector2(0, -12), new Vector2(w, 26), 18, FontStyle.Bold, ink);
        string[] lines = { "Name", "Age / Sex", "Time", "Treatment" };
        for (int i = 0; i < lines.Length; i++)
        {
            float y = -48 - i * 38;
            Txt(lines[i], new Vector2(-62, y + 8), new Vector2(110, 20), 14, FontStyle.Normal, ink, TextAnchor.MiddleLeft);
            Box(new Vector2(18, y - 6), new Vector2(200, 2), new Color(0.55f, 0.55f, 0.58f));
        }
        Box(new Vector2(0, -h / 2f + 14), new Vector2(w, 28), bandColor);   // thin band at the bottom edge too

        Canvas.ForceUpdateCanvases();
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
        RenderTexture.active = null;
        Object.DestroyImmediate(camGo); Object.DestroyImmediate(canvasGo); rt.Release();

        string path = $"{TexDir}/TriageTag_{file}.png";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        AssetDatabase.ImportAsset(path);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.maxTextureSize = 512; imp.wrapMode = TextureWrapMode.Clamp; imp.mipmapEnabled = true;
        imp.textureCompression = TextureImporterCompression.Compressed; imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ================================================================== helpers

    /// <summary>
    /// Stores the generated meshes in one asset file, replacing the previous file. Call it before saving the
    /// prefabs that use them, so the prefabs reference the saved meshes.
    /// </summary>
    static void SaveMeshes(string path, List<Mesh> meshes)
    {
        if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(meshes[0], path);
        foreach (var m in meshes.Skip(1)) AssetDatabase.AddObjectToAsset(m, path);
        AssetDatabase.SaveAssets();
    }
}
