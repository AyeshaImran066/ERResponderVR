// Shared helpers for Musab's editor builders.
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public static class MusabBuildUtil
{
    public const string MaterialDir = "Assets/Materials/Instruments";
    public const string AudioDir = "Assets/Audio/Instruments";
    public const string TestScenePath = "Assets/Scenes/Test/Test_Musab.unity";

    /// <summary>Creates or updates a URP Lit material under Assets/Materials/Instruments.</summary>
    public static Material Mat(string name, Color color, float smoothness)
    {
        Directory.CreateDirectory(MaterialDir);
        string path = $"{MaterialDir}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>Primitive with no collider unless <paramref name="solid"/> is set, and no shadows.</summary>
    public static GameObject Shape(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool solid = false)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;

        var col = go.GetComponent<Collider>();
        if (col != null && !solid) Object.DestroyImmediate(col);

        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go;
    }

    public static XRGrabInteractable MakeGrabbable(GameObject go)
    {
        var grab = go.AddComponent<XRGrabInteractable>();
        grab.throwOnDetach = true;
        grab.useDynamicAttach = true;
        return grab;
    }

    /// <summary>Loads a clip from Assets/Audio/Instruments, or null (with a warning) if it is missing.</summary>
    public static AudioClip Clip(string fileName)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioDir}/{fileName}");
        if (clip == null) Debug.LogWarning($"[Musab] Audio clip not found: {AudioDir}/{fileName}");
        return clip;
    }

    public static int CountTriangles(GameObject root)
    {
        int total = 0;
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            if (mf.sharedMesh != null) total += mf.sharedMesh.triangles.Length / 3;
        return total;
    }

    public static AudioSource AddAudio(GameObject go, bool spatial)
    {
        var a = go.AddComponent<AudioSource>();
        a.playOnAwake = false;
        a.spatialBlend = spatial ? 1f : 0f;
        a.maxDistance = 6f;
        return a;
    }
}
