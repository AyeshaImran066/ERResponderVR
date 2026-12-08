// Shared helpers for Sana's Trauma Bay builders: materials, primitive shapes, model instances,
// triangle counts, bounds, prefab saving and a small validation report.
// Week 3: world-space UI labels (same look as the pause menu) and the SessionSettings asset.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ERResponder.Patients;
using ERResponder.Session;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>Collects errors, warnings and notes from one builder run and writes them to Logs/SanaBuildReport.txt.</summary>
public class SanaReport
{
    readonly string m_Title;
    readonly List<string> m_Lines = new List<string>();

    public int errors { get; private set; }
    public int warnings { get; private set; }
    public bool ok => errors == 0;

    public SanaReport(string title) { m_Title = title; }

    public void Info(string msg) { m_Lines.Add("  ok    " + msg); }

    public void Warn(string msg)
    {
        warnings++;
        m_Lines.Add("  WARN  " + msg);
        Debug.LogWarning("[Sana] " + msg);
    }

    public void Error(string msg)
    {
        errors++;
        m_Lines.Add("  ERROR " + msg);
        Debug.LogError("[Sana] " + msg);
    }

    /// <summary>Records a check: an error when <paramref name="condition"/> is false, otherwise a note.</summary>
    public bool Check(bool condition, string what)
    {
        if (condition) Info(what);
        else Error(what);
        return condition;
    }

    public void Section(string name) { m_Lines.Add(""); m_Lines.Add("== " + name); }

    public void Finish()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Sana build report: {m_Title}");
        sb.AppendLine($"Unity {Application.unityVersion}, {System.DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"Result: {(ok ? "PASS" : "FAIL")} ({errors} error(s), {warnings} warning(s))");
        foreach (var l in m_Lines) sb.AppendLine(l);
        Directory.CreateDirectory(Path.GetDirectoryName(SanaPaths.ReportPath));
        File.WriteAllText(SanaPaths.ReportPath, sb.ToString());

        string summary = $"[Sana] {m_Title}: {(ok ? "PASS" : "FAIL")} with {errors} error(s), {warnings} warning(s). Report: {SanaPaths.ReportPath}";
        if (ok) Debug.Log(summary); else Debug.LogError(summary);
    }
}

public static class SanaBuildUtil
{
    public const int InstrumentTriangleBudget = 2000;   // README: small instruments < 2,000 tris
    public const int FurnitureTriangleBudget = 5000;    // README: beds and trolleys < 5,000 tris

    static readonly int k_BaseColor = Shader.PropertyToID("_BaseColor");
    static readonly int k_Smoothness = Shader.PropertyToID("_Smoothness");
    static readonly int k_Metallic = Shader.PropertyToID("_Metallic");

    // ------------------------------------------------------------ materials

    /// <summary>Creates or updates a URP Lit material in Assets/Materials/TraumaBay.</summary>
    public static Material Mat(string name, Color color, float smoothness, float metallic = 0f)
    {
        string path = SanaPaths.Material(name);
        SanaPaths.AssertOwned(path);
        Directory.CreateDirectory(SanaPaths.MaterialDir);

        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                throw new System.InvalidOperationException("[Sana] URP Lit shader not found. Is URP installed and active?");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor(k_BaseColor, color);
        mat.SetFloat(k_Smoothness, smoothness);
        mat.SetFloat(k_Metallic, metallic);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>All Trauma Bay materials, created on first use.</summary>
    public static class Mats
    {
        public static Material Steel => Mat("InstrumentSteel", new Color(0.74f, 0.76f, 0.79f), 0.75f, 0.85f);
        public static Material TrolleySteel => Mat("TrolleySteel", new Color(0.66f, 0.68f, 0.71f), 0.55f, 0.6f);
        public static Material BedFrame => Mat("BedFrame", new Color(0.82f, 0.84f, 0.86f), 0.40f);
        public static Material Mattress => Mat("BedMattress", new Color(0.24f, 0.45f, 0.55f), 0.30f);
        public static Material Linen => Mat("BedLinen", new Color(0.93f, 0.95f, 0.97f), 0.10f);
        public static Material Rubber => Mat("WheelRubber", new Color(0.10f, 0.10f, 0.11f), 0.25f);
        public static Material Floor => Mat("FloorVinyl", new Color(0.62f, 0.68f, 0.70f), 0.35f);
        public static Material Wall => Mat("WallPaint", new Color(0.90f, 0.91f, 0.88f), 0.10f);
        public static Material Cotton => Mat("CottonWhite", new Color(0.97f, 0.97f, 0.95f), 0.05f);
        public static Material Glove => Mat("GloveNitrile", new Color(0.36f, 0.56f, 0.90f), 0.45f);
        public static Material BandageBacking => Mat("BandageBacking", new Color(0.92f, 0.86f, 0.78f), 0.15f);
        public static Material BandagePad => Mat("BandagePad", new Color(0.98f, 0.98f, 0.98f), 0.05f);
        public static Material Pyodine => Mat("PyodineLiquid", new Color(0.42f, 0.16f, 0.06f), 0.85f);
        public static Material BinYellow => Mat("ClinicalWasteYellow", new Color(0.95f, 0.78f, 0.12f), 0.35f);
        public static Material BinPedal => Mat("BinPedalGrey", new Color(0.22f, 0.23f, 0.25f), 0.30f);

        // Week 2 interaction states
        public static Material CottonPyodine => Mat("CottonPyodine", new Color(0.62f, 0.30f, 0.10f), 0.35f);
        public static Material CottonUsed => Mat("CottonUsed", new Color(0.50f, 0.27f, 0.17f), 0.20f);
        public static Material WoundRaw => Mat("WoundRaw", new Color(0.55f, 0.08f, 0.07f), 0.55f);
        public static Material WoundCleaned => Mat("WoundCleaned", new Color(0.72f, 0.36f, 0.20f), 0.40f);
        public static Material WoundMarker => Mat("WoundMarker", new Color(0.62f, 0.64f, 0.67f), 0.20f);
    }

    // ------------------------------------------------------------ audio (read only: Musab's shared clips)

    /// <summary>Loads a shared clip, or null with a warning (feedback then works without sound).</summary>
    public static AudioClip Clip(string path, SanaReport report)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        if (clip == null) report.Warn($"Audio clip not found: {path} (feedback will be silent)");
        return clip;
    }

    /// <summary>A quiet, positional one-shot source, the same settings as the team's socket sounds.</summary>
    public static AudioSource AddAudio(GameObject go)
    {
        var a = go.AddComponent<AudioSource>();
        a.playOnAwake = false;
        a.spatialBlend = 1f;
        a.maxDistance = 6f;
        return a;
    }

    // ------------------------------------------------------------ objects

    /// <summary>Primitive with no collider unless <paramref name="solid"/> is set, and no real-time shadows.</summary>
    public static GameObject Shape(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale,
        Material mat, bool solid = false, Quaternion? localRot = null)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot ?? Quaternion.identity;
        go.transform.localScale = scale;

        var col = go.GetComponent<Collider>();
        if (col != null && !solid) Object.DestroyImmediate(col);

        NoShadows(go.GetComponent<Renderer>());
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    public static void NoShadows(Renderer r)
    {
        if (r == null) return;
        r.shadowCastingMode = ShadowCastingMode.Off;   // project rule: no real-time shadows
        r.receiveShadows = false;
    }

    public static GameObject Group(string name, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go;
    }

    public static BoxCollider Box(GameObject go, Vector3 center, Vector3 size, bool trigger = false)
    {
        var box = go.AddComponent<BoxCollider>();
        box.center = center;
        box.size = size;
        box.isTrigger = trigger;
        return box;
    }

    /// <summary>
    /// Instantiates an FBX from Assets/Models/TraumaBay under <paramref name="root"/>, assigns materials by
    /// mesh name (first matching prefix wins, otherwise <paramref name="fallback"/>), and moves the model so
    /// its bounds sit on y = 0 and are centred on x/z. Returns the model instance, or null if the FBX is missing.
    /// </summary>
    public static GameObject AddModel(GameObject root, string modelName, SanaReport report,
        Material fallback, params (string prefix, Material mat)[] materials)
    {
        string path = SanaPaths.Model(modelName);
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (model == null)
        {
            report.Error($"Model missing: {path}. Run Tools/Blender/Sana/sana_models.py (see its README).");
            return null;
        }

        var inst = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
        inst.name = modelName + "Model";
        foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
        {
            var match = materials.FirstOrDefault(m => r.name.StartsWith(m.prefix));
            var mat = match.mat != null ? match.mat : fallback;
            r.sharedMaterials = Enumerable.Repeat(mat, Mathf.Max(1, r.sharedMaterials.Length)).ToArray();
            NoShadows(r);
        }

        var b = LocalBounds(root.transform);
        inst.transform.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);
        return inst;
    }

    public static Transform FindDeep(Transform parent, string name)
    {
        if (parent == null) return null;
        if (parent.name == name) return parent;
        foreach (Transform child in parent)
        {
            var found = FindDeep(child, name);
            if (found != null) return found;
        }
        return null;
    }

    // ------------------------------------------------------------ measurements

    /// <summary>Triangle count of every mesh under <paramref name="root"/>. Works on meshes without Read/Write.</summary>
    public static int CountTriangles(GameObject root)
    {
        long indices = 0;
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            var mesh = mf.sharedMesh;
            if (mesh == null) continue;
            for (int s = 0; s < mesh.subMeshCount; s++)
                if (mesh.GetTopology(s) == MeshTopology.Triangles) indices += mesh.GetIndexCount(s);
        }
        return (int)(indices / 3);
    }

    /// <summary>Bounds of all meshes under <paramref name="root"/>, in root-local space.</summary>
    public static Bounds LocalBounds(Transform root) => MeshBounds(root, root.worldToLocalMatrix);

    /// <summary>
    /// Bounds of all meshes under <paramref name="root"/> including the root's own rotation and scale
    /// (its parent's space). Use this for imported model assets, where Unity may put an axis-conversion
    /// rotation on the root.
    /// </summary>
    public static Bounds BoundsWithRootTransform(Transform root) =>
        MeshBounds(root, root.parent != null ? root.parent.worldToLocalMatrix : Matrix4x4.identity);

    static Bounds MeshBounds(Transform root, Matrix4x4 toRoot)
    {
        bool any = false;
        var bounds = new Bounds();
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            var mb = mf.sharedMesh.bounds;
            var m = toRoot * mf.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                var corner = mb.center + Vector3.Scale(mb.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var p = m.MultiplyPoint3x4(corner);
                if (!any) { bounds = new Bounds(p, Vector3.zero); any = true; }
                else bounds.Encapsulate(p);
            }
        }
        return bounds;
    }

    public static int MissingScripts(GameObject root) =>
        root.GetComponentsInChildren<Transform>(true)
            .Sum(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));

    public static void SetStatic(GameObject root)
    {
        const StaticEditorFlags flags = StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic |
                                        StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic |
                                        StaticEditorFlags.ReflectionProbeStatic;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);
    }

    // ------------------------------------------------------------ world-space UI (Week 3)
    // Same conventions as Ayesha's pause menu: legacy UI Text with the built-in LegacyRuntime font,
    // 1 canvas unit = 1 mm, opaque dark panel, light text.

    public static readonly Color UiPanel = new Color(0.11f, 0.13f, 0.16f, 1f);
    public static readonly Color UiText = new Color(0.94f, 0.95f, 0.96f);

    public static Image UiImage(string name, RectTransform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    public static Text UiLabel(string name, RectTransform parent, string text, int size, FontStyle style, TextAnchor align)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<Text>();
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.text = text;
        t.fontSize = size;
        t.fontStyle = style;
        t.alignment = align;
        t.color = UiText;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        return t;
    }

    public static void UiStretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
    }

    public static void UiPlace(RectTransform r, Vector2 pos, Vector2 size)
    {
        r.anchoredPosition = pos; r.sizeDelta = size;
    }

    // ------------------------------------------------------------ session settings (Week 3)

    /// <summary>
    /// Loads Assets/Data/Session/SessionSettings.asset, creating it the first time (with Ayesha's P1 profile as the
    /// provisional Trauma Bay patient). Values edited in the Inspector afterwards are kept.
    /// </summary>
    public static SessionSettings SessionSettingsAsset(SanaReport report)
    {
        string path = SanaPaths.SessionSettingsAsset;
        var settings = AssetDatabase.LoadAssetAtPath<SessionSettings>(path);
        if (settings != null) return settings;

        SanaPaths.AssertOwned(path);
        Directory.CreateDirectory(SanaPaths.SessionDataDir);
        settings = ScriptableObject.CreateInstance<SessionSettings>();
        settings.traumaPatient = AssetDatabase.LoadAssetAtPath<PatientVitalsProfile>(SanaPaths.TraumaPatientProfile);
        if (settings.traumaPatient == null)
            report.Warn($"Patient profile not found at {SanaPaths.TraumaPatientProfile}; SessionSettings has no Trauma Bay patient");
        AssetDatabase.CreateAsset(settings, path);
        AssetDatabase.SaveAssets();
        report.Info($"Created {path}");
        return settings;
    }

    // ------------------------------------------------------------ prefabs

    /// <summary>Saves <paramref name="root"/> as a prefab at an owned path, destroys the temporary object and returns the asset.</summary>
    public static GameObject SavePrefab(GameObject root, string path, SanaReport report)
    {
        SanaPaths.AssertOwned(path);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path, out bool success);
        Object.DestroyImmediate(root);
        if (!success || prefab == null)
        {
            report.Error($"Could not save prefab {path}");
            return null;
        }
        report.Info($"Saved {path}");
        return prefab;
    }

    /// <summary>Checks shared by every Trauma Bay prefab: exists, unit scale, no missing scripts, materials assigned, triangle budget.</summary>
    public static GameObject ValidatePrefabBasics(string path, int budget, SanaReport report)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (!report.Check(prefab != null, $"{path} exists")) return null;

        string n = prefab.name;
        report.Check(prefab.transform.localScale == Vector3.one, $"{n}: root scale is 1");
        report.Check(MissingScripts(prefab) == 0, $"{n}: no missing scripts");

        var renderers = prefab.GetComponentsInChildren<Renderer>(true);
        report.Check(renderers.Length > 0, $"{n}: has renderers");
        report.Check(renderers.All(r => r.sharedMaterials.Length > 0 && r.sharedMaterials.All(m => m != null)),
            $"{n}: every renderer has a material");

        int tris = CountTriangles(prefab);
        report.Check(tris > 0 && tris < budget, $"{n}: {tris} triangles (budget under {budget})");
        return prefab;
    }
}
