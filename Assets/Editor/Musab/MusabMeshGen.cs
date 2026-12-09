// Low-poly mesh and texture generators for Musab's instruments (team-made assets, no imports).
// Meshes are saved as assets under Assets/Models/Instruments/Musab so prefabs keep them.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class MusabMeshGen
{
    public const string MeshDir = "Assets/Models/Instruments/Musab";
    public const string TextureDir = "Assets/Materials/Instruments/Textures";

    /// <summary>
    /// Surface of revolution about local Y. The profile is (radius, height) pairs, listed
    /// counter-clockwise (out along the bottom, up the outside, in across the top) so faces point outward.
    /// Repeat a point to get a hard edge there. a0..a1 limits the sweep for partial bands.
    /// </summary>
    public static Mesh Lathe(string name, Vector2[] profile, int segments, float a0 = 0f, float a1 = 360f)
    {
        var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
        int rows = profile.Length;
        for (int i = 0; i <= segments; i++)
        {
            float a = Mathf.Deg2Rad * Mathf.Lerp(a0, a1, i / (float)segments);
            float c = Mathf.Cos(a), s = Mathf.Sin(a);
            for (int j = 0; j < rows; j++)
            {
                verts.Add(new Vector3(profile[j].x * c, profile[j].y, profile[j].x * s));
                uvs.Add(new Vector2(i / (float)segments, j / (float)(rows - 1)));
            }
        }
        for (int i = 0; i < segments; i++)
            for (int j = 0; j < rows - 1; j++)
            {
                int p00 = i * rows + j, p01 = p00 + 1, p10 = p00 + rows, p11 = p10 + 1;
                tris.Add(p00); tris.Add(p01); tris.Add(p10);
                tris.Add(p10); tris.Add(p01); tris.Add(p11);
            }
        return Finish(name, verts, uvs, tris);
    }

    /// <summary>Round tube along a path (parallel-transport frames), open ends.</summary>
    public static Mesh Tube(string name, Vector3[] path, float radius, int sides)
    {
        var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
        Vector3 prevT = (path[1] - path[0]).normalized;
        Vector3 n = Vector3.Cross(prevT, Mathf.Abs(prevT.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
        for (int i = 0; i < path.Length; i++)
        {
            Vector3 t = i == 0 ? prevT : i == path.Length - 1 ? (path[i] - path[i - 1]).normalized : (path[i + 1] - path[i - 1]).normalized;
            n = (n - Vector3.Dot(n, t) * t).normalized;
            Vector3 b = Vector3.Cross(t, n);
            for (int j = 0; j <= sides; j++)
            {
                float a = j / (float)sides * Mathf.PI * 2f;
                verts.Add(path[i] + radius * (Mathf.Cos(a) * n + Mathf.Sin(a) * b));
                uvs.Add(new Vector2(j / (float)sides, i / (float)(path.Length - 1)));
            }
        }
        int ring = sides + 1;
        for (int i = 0; i < path.Length - 1; i++)
            for (int j = 0; j < sides; j++)
            {
                int a = i * ring + j, b2 = a + 1, c = a + ring, d = c + 1;
                tris.Add(a); tris.Add(c); tris.Add(b2);
                tris.Add(b2); tris.Add(c); tris.Add(d);
            }
        // Make sure faces point away from the centre line.
        Vector3 v0 = verts[tris[0]], v1 = verts[tris[1]], v2 = verts[tris[2]];
        if (Vector3.Dot(Vector3.Cross(v1 - v0, v2 - v0), v0 - path[0]) < 0f)
            for (int k = 0; k < tris.Count; k += 3) { int tmp = tris[k + 1]; tris[k + 1] = tris[k + 2]; tris[k + 2] = tmp; }
        return Finish(name, verts, uvs, tris);
    }

    /// <summary>Flat disc in the XY plane facing -Z, UVs mapped across the disc (for a printed dial).</summary>
    public static Mesh Disc(string name, float radius, int segments)
    {
        var verts = new List<Vector3> { Vector3.zero }; var uvs = new List<Vector2> { new Vector2(0.5f, 0.5f) }; var tris = new List<int>();
        for (int i = 0; i <= segments; i++)
        {
            float a = i / (float)segments * Mathf.PI * 2f;
            var p = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius;
            verts.Add(p); uvs.Add(new Vector2(0.5f + p.x / (2f * radius), 0.5f + p.y / (2f * radius)));
        }
        for (int i = 1; i <= segments; i++) { tris.Add(0); tris.Add(i + 1); tris.Add(i); }
        return Finish(name, verts, uvs, tris);
    }

    static Mesh Finish(string name, List<Vector3> verts, List<Vector2> uvs, List<int> tris)
    {
        var m = new Mesh { name = name };
        m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return Save(m);
    }

    /// <summary>Saves (or updates in place, keeping the GUID) a mesh asset.</summary>
    static Mesh Save(Mesh mesh)
    {
        Directory.CreateDirectory(MeshDir);
        string path = $"{MeshDir}/{mesh.name}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
        EditorUtility.CopySerialized(mesh, existing);
        Object.DestroyImmediate(mesh);
        EditorUtility.SetDirty(existing);
        return existing;
    }

    /// <summary>A mesh part with no collider and no shadows.</summary>
    public static GameObject Part(string name, Transform parent, Mesh mesh, Material mat, Vector3 localPos, Quaternion localRot)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go;
    }

    public static Material Metal(string name, Color color, float smoothness, float metallic)
    {
        var m = MusabBuildUtil.Mat(name, color, smoothness);
        m.SetFloat("_Metallic", metallic);
        EditorUtility.SetDirty(m);
        return m;
    }

    public static Material Textured(string name, Texture2D tex, float smoothness)
    {
        var m = MusabBuildUtil.Mat(name, Color.white, smoothness);
        m.SetTexture("_BaseMap", tex);
        m.SetTexture("_MainTex", tex);
        EditorUtility.SetDirty(m);
        return m;
    }

    // ---------------------------------------------------------------- dial texture

    static readonly Dictionary<char, string[]> Glyphs = new Dictionary<char, string[]>
    {
        ['0'] = new[] { "111", "101", "101", "101", "111" }, ['1'] = new[] { "010", "110", "010", "010", "111" },
        ['2'] = new[] { "111", "001", "111", "100", "111" }, ['3'] = new[] { "111", "001", "111", "001", "111" },
        ['4'] = new[] { "101", "101", "111", "001", "001" }, ['5'] = new[] { "111", "100", "111", "001", "111" },
        ['6'] = new[] { "111", "100", "111", "101", "111" }, ['7'] = new[] { "111", "001", "010", "010", "010" },
        ['8'] = new[] { "111", "101", "111", "101", "111" }, ['9'] = new[] { "111", "101", "111", "001", "111" },
        ['m'] = new[] { "000", "111", "111", "101", "101" }, ['H'] = new[] { "101", "101", "111", "101", "101" },
        ['g'] = new[] { "111", "101", "111", "001", "111" },
    };

    /// <summary>
    /// Aneroid dial, 0..max mmHg, drawn so each mark sits exactly where the needle points for that
    /// pressure (needle angle = zero + sweep * p / max about the dial's Z, needle along +Y).
    /// </summary>
    public static Texture2D DialTexture(string name, float zeroAngle, float sweep, float max)
    {
        const int S = 256;
        var px = new Color32[S * S];
        var face = new Color32(238, 236, 228, 255); var ink = new Color32(28, 30, 34, 255); var rim = new Color32(70, 72, 78, 255);
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float dx = (x + 0.5f) / S - 0.5f, dy = (y + 0.5f) / S - 0.5f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                px[y * S + x] = r > 0.478f ? rim : face;
            }
        for (int p = 0; p <= (int)max; p += 10)
        {
            bool major = p % 50 == 0;
            Vector3 d = Quaternion.Euler(0f, 0f, zeroAngle + sweep * p / max) * Vector3.up;
            float r0 = major ? 0.355f : 0.395f, r1 = 0.445f;
            for (float r = r0; r <= r1; r += 0.004f) Dot(px, S, 0.5f + d.x * r, 0.5f + d.y * r, major ? 2 : 1, ink);
            if (major) Text(px, S, p.ToString(), 0.5f + d.x * 0.27f, 0.5f + d.y * 0.27f, 4, ink);
        }
        Text(px, S, "mmHg", 0.5f, 0.655f, 3, ink);
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
        tex.SetPixels32(px); tex.Apply();
        Directory.CreateDirectory(TextureDir);
        string path = $"{TextureDir}/{name}.png";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Default; imp.sRGBTexture = true; imp.mipmapEnabled = true;
        imp.wrapMode = TextureWrapMode.Clamp; imp.maxTextureSize = 256; imp.alphaSource = TextureImporterAlphaSource.None;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static void Dot(Color32[] px, int S, float u, float v, int half, Color32 c)
    {
        int cx = Mathf.RoundToInt(u * S), cy = Mathf.RoundToInt(v * S);
        for (int y = cy - half; y <= cy + half; y++)
            for (int x = cx - half; x <= cx + half; x++)
                if (x >= 0 && y >= 0 && x < S && y < S) px[y * S + x] = c;
    }

    static void Text(Color32[] px, int S, string s, float u, float v, int cell, Color32 c)
    {
        int w = s.Length * 4 * cell - cell, h = 5 * cell;
        int x0 = Mathf.RoundToInt(u * S) - w / 2, yTop = Mathf.RoundToInt(v * S) + h / 2;
        for (int k = 0; k < s.Length; k++)
        {
            if (!Glyphs.TryGetValue(s[k], out var g)) continue;
            for (int row = 0; row < 5; row++)
                for (int col = 0; col < 3; col++)
                    if (g[row][col] == '1')
                        for (int yy = 0; yy < cell; yy++)
                            for (int xx = 0; xx < cell; xx++)
                            {
                                int x = x0 + k * 4 * cell + col * cell + xx, y = yTop - row * cell - yy;
                                if (x >= 0 && y >= 0 && x < S && y < S) px[y * S + x] = c;
                            }
        }
    }
}
