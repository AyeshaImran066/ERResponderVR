// Low-poly mesh generators for Ayesha's models (patients, penlight, triage tags).
// Everything is generated in code, like Musab's MusabMeshGen, so the models are ours and can be rebuilt.
using System.Collections.Generic;
using UnityEngine;

public static class AyeshaMeshGen
{
    /// <summary>Ellipsoid centred at <paramref name="c"/> with radii <paramref name="r"/>.</summary>
    public static Mesh Ellipsoid(string name, Vector3 c, Vector3 r, int seg = 14, int rings = 9)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        for (int i = 0; i <= rings; i++)
        {
            float phi = Mathf.PI * i / rings;                 // 0 at +Y
            for (int j = 0; j <= seg; j++)
            {
                float th = 2 * Mathf.PI * j / seg;
                var d = new Vector3(Mathf.Sin(phi) * Mathf.Cos(th), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(th));
                v.Add(c + Vector3.Scale(d, r));
                n.Add(new Vector3(d.x / r.x, d.y / r.y, d.z / r.z).normalized);
                uv.Add(new Vector2((float)j / seg, 1f - (float)i / rings));
            }
        }
        for (int i = 0; i < rings; i++)
        for (int j = 0; j < seg; j++)
        {
            int a = i * (seg + 1) + j, b = a + seg + 1;
            if (i > 0) { t.Add(a); t.Add(a + 1); t.Add(b); }
            if (i < rings - 1) { t.Add(a + 1); t.Add(b + 1); t.Add(b); }
        }
        return Build(name, v, n, uv, t);
    }

    /// <summary>Capsule from <paramref name="p0"/> (radius r0) to <paramref name="p1"/> (radius r1), with round ends.</summary>
    public static Mesh Capsule(string name, Vector3 p0, Vector3 p1, float r0, float r1, int seg = 12, int capRings = 4)
    {
        Vector3 axis = p1 - p0; float len = axis.magnitude; Vector3 dir = axis / Mathf.Max(len, 1e-5f);
        Quaternion q = Quaternion.FromToRotation(Vector3.up, dir);
        // Profile (radius, height along the axis) from the p0 pole to the p1 pole.
        var prof = new List<Vector2>();
        for (int i = 0; i <= capRings; i++) { float a = Mathf.PI / 2 * i / capRings; prof.Add(new Vector2(r0 * Mathf.Sin(a), -r0 * Mathf.Cos(a))); }
        for (int i = 0; i <= capRings; i++) { float a = Mathf.PI / 2 * i / capRings; prof.Add(new Vector2(r1 * Mathf.Cos(a), len + r1 * Mathf.Sin(a))); }
        var mesh = Lathe(name, prof, seg, closeStart: true, closeEnd: true);
        var verts = mesh.vertices; var norms = mesh.normals;
        for (int i = 0; i < verts.Length; i++)
        {
            // Lathe builds around +Z; turn it to +Y, then to the capsule's direction.
            Vector3 lv = new Vector3(verts[i].x, verts[i].z, -verts[i].y);
            Vector3 ln = new Vector3(norms[i].x, norms[i].z, -norms[i].y);
            verts[i] = p0 + q * lv; norms[i] = q * ln;
        }
        mesh.vertices = verts; mesh.normals = norms; mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>Surface of revolution around +Z. Profile points are (radius, z), in order along the axis.</summary>
    public static Mesh Lathe(string name, IList<Vector2> profile, int seg = 16, bool closeStart = false, bool closeEnd = false)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        int rows = profile.Count;
        for (int i = 0; i < rows; i++)
        {
            // Normal from the profile tangent.
            Vector2 prev = profile[Mathf.Max(0, i - 1)], next = profile[Mathf.Min(rows - 1, i + 1)];
            Vector2 tan = (next - prev).normalized;
            Vector2 pn = new Vector2(tan.y, -tan.x);          // outward for a profile going +z
            if (pn.x < 0 && profile[i].x > 1e-5f) pn = -pn;
            for (int j = 0; j <= seg; j++)
            {
                float th = 2 * Mathf.PI * j / seg;
                float cs = Mathf.Cos(th), sn = Mathf.Sin(th);
                v.Add(new Vector3(profile[i].x * cs, profile[i].x * sn, profile[i].y));
                n.Add(new Vector3(pn.x * cs, pn.x * sn, pn.y).normalized);
                uv.Add(new Vector2((float)j / seg, (float)i / (rows - 1)));
            }
        }
        for (int i = 0; i < rows - 1; i++)
        for (int j = 0; j < seg; j++)
        {
            int a = i * (seg + 1) + j, b = a + seg + 1;
            t.Add(a); t.Add(b); t.Add(a + 1);
            t.Add(a + 1); t.Add(b); t.Add(b + 1);
        }
        if (closeStart && profile[0].x > 1e-5f) Cap(v, n, uv, t, profile[0], seg, -1);
        if (closeEnd && profile[rows - 1].x > 1e-5f) Cap(v, n, uv, t, profile[rows - 1], seg, +1);
        return Build(name, v, n, uv, t);
    }

    static void Cap(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t, Vector2 p, int seg, int side)
    {
        int c = v.Count;
        v.Add(new Vector3(0, 0, p.y)); n.Add(new Vector3(0, 0, side)); uv.Add(new Vector2(0.5f, 0.5f));
        for (int j = 0; j <= seg; j++)
        {
            float th = 2 * Mathf.PI * j / seg;
            v.Add(new Vector3(p.x * Mathf.Cos(th), p.x * Mathf.Sin(th), p.y)); n.Add(new Vector3(0, 0, side));
            uv.Add(new Vector2(0.5f + 0.5f * Mathf.Cos(th), 0.5f + 0.5f * Mathf.Sin(th)));
        }
        for (int j = 0; j < seg; j++)
        {
            if (side > 0) { t.Add(c); t.Add(c + 1 + j); t.Add(c + 2 + j); }
            else { t.Add(c); t.Add(c + 2 + j); t.Add(c + 1 + j); }
        }
    }

    /// <summary>Box of <paramref name="size"/> with edges rounded by <paramref name="radius"/> (centred at the origin).</summary>
    public static Mesh RoundedBox(string name, Vector3 size, float radius, int div = 6, Vector2? uvScale = null)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        Vector3 h = size / 2f;
        radius = Mathf.Min(radius, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.999f);   // a radius past half the thickness would inflate thin plates
        Vector3 inner = new Vector3(Mathf.Max(0, h.x - radius), Mathf.Max(0, h.y - radius), Mathf.Max(0, h.z - radius));
        Vector2 us = uvScale ?? Vector2.one;
        Vector3[] faceN = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        foreach (var fn in faceN)
        {
            Vector3 a = new Vector3(fn.y, fn.z, fn.x), b = Vector3.Cross(fn, a);
            int start = v.Count;
            for (int i = 0; i <= div; i++)
            for (int j = 0; j <= div; j++)
            {
                float s = (float)i / div * 2 - 1, u = (float)j / div * 2 - 1;
                Vector3 p = Vector3.Scale(fn + a * s + b * u, h);
                Vector3 q = new Vector3(Mathf.Clamp(p.x, -inner.x, inner.x), Mathf.Clamp(p.y, -inner.y, inner.y), Mathf.Clamp(p.z, -inner.z, inner.z));
                Vector3 d = p - q; Vector3 nn = d.sqrMagnitude > 1e-12f ? d.normalized : fn;
                v.Add(q + nn * radius); n.Add(nn);
                uv.Add(new Vector2((s * 0.5f + 0.5f) * us.x, (u * 0.5f + 0.5f) * us.y));
            }
            for (int i = 0; i < div; i++)
            for (int j = 0; j < div; j++)
            {
                int p0 = start + i * (div + 1) + j, p1 = p0 + div + 1;
                t.Add(p0); t.Add(p0 + 1); t.Add(p1);
                t.Add(p0 + 1); t.Add(p1 + 1); t.Add(p1);
            }
        }
        return Build(name, v, n, uv, t);
    }

    /// <summary>
    /// Flat card with rounded corners, lying in XZ (thickness along Y). Top face UVs span the card (0..1),
    /// so a printed texture covers the face; the edges sample <paramref name="edgeUv"/>.
    /// </summary>
    public static Mesh RoundedCard(string name, float width, float length, float thickness, float corner, int cornerSeg, Vector2 edgeUv)
    {
        var outline = new List<Vector2>();
        Vector2[] centres = { new(width / 2 - corner, length / 2 - corner), new(-width / 2 + corner, length / 2 - corner),
                              new(-width / 2 + corner, -length / 2 + corner), new(width / 2 - corner, -length / 2 + corner) };
        for (int c = 0; c < 4; c++)
            for (int i = 0; i <= cornerSeg; i++)
            {
                float a = Mathf.PI / 2 * (c + (float)i / cornerSeg);
                outline.Add(centres[c] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * corner);
            }
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        float hy = thickness / 2;
        foreach (float side in new[] { 1f, -1f })
        {
            int centre = v.Count;
            v.Add(new Vector3(0, hy * side, 0)); n.Add(Vector3.up * side); uv.Add(new Vector2(0.5f, 0.5f));
            foreach (var p in outline)
            {
                v.Add(new Vector3(p.x, hy * side, p.y)); n.Add(Vector3.up * side);
                float u = p.x / width + 0.5f; if (side < 0) u = 1 - u;   // print reads the right way round on both faces
                uv.Add(new Vector2(u, p.y / length + 0.5f));
            }
            for (int i = 0; i < outline.Count; i++)
            {
                int a = centre + 1 + i, b = centre + 1 + (i + 1) % outline.Count;
                if (side > 0) { t.Add(centre); t.Add(b); t.Add(a); } else { t.Add(centre); t.Add(a); t.Add(b); }
            }
        }
        for (int i = 0; i < outline.Count; i++)
        {
            Vector2 p = outline[i], q = outline[(i + 1) % outline.Count];
            Vector2 e = (q - p).normalized; Vector3 nn = new Vector3(e.y, 0, -e.x);
            int s = v.Count;
            v.Add(new Vector3(p.x, hy, p.y)); v.Add(new Vector3(q.x, hy, q.y)); v.Add(new Vector3(p.x, -hy, p.y)); v.Add(new Vector3(q.x, -hy, q.y));
            for (int k = 0; k < 4; k++) { n.Add(nn); uv.Add(edgeUv); }
            t.Add(s); t.Add(s + 2); t.Add(s + 1); t.Add(s + 1); t.Add(s + 2); t.Add(s + 3);
        }
        return Build(name, v, n, uv, t);
    }

    /// <summary>Torus (ring) in the XZ plane, for eyelets and rubber bands.</summary>
    public static Mesh Torus(string name, Vector3 c, float major, float minor, int seg = 16, int tube = 6)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        for (int i = 0; i <= seg; i++)
        {
            float a = 2 * Mathf.PI * i / seg; Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            for (int j = 0; j <= tube; j++)
            {
                float b = 2 * Mathf.PI * j / tube; Vector3 nn = d * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                v.Add(c + d * major + nn * minor); n.Add(nn); uv.Add(new Vector2((float)i / seg, (float)j / tube));
            }
        }
        for (int i = 0; i < seg; i++)
        for (int j = 0; j < tube; j++)
        {
            int a = i * (tube + 1) + j, b = a + tube + 1;
            t.Add(a); t.Add(a + 1); t.Add(b); t.Add(a + 1); t.Add(b + 1); t.Add(b);
        }
        return Build(name, v, n, uv, t);
    }

    static Mesh Build(string name, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t)
    {
        var m = new Mesh { name = name };
        m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
        FixWinding(m);
        m.RecalculateBounds();
        m.RecalculateTangents();
        return m;
    }

    /// <summary>Turns a mesh inside out (normals and faces), e.g. so the inside of a basin is the visible side.</summary>
    public static Mesh Flip(Mesh m)
    {
        var n = m.normals;
        for (int i = 0; i < n.Length; i++) n[i] = -n[i];
        m.normals = n;
        FixWinding(m);
        m.RecalculateTangents();
        return m;
    }

    /// <summary>Makes every triangle face the way its vertex normals point (outward), whatever order it was built in.</summary>
    public static void FixWinding(Mesh m)
    {
        var v = m.vertices; var n = m.normals; var t = m.triangles;
        for (int i = 0; i < t.Length; i += 3)
        {
            Vector3 fn = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
            Vector3 avg = n[t[i]] + n[t[i + 1]] + n[t[i + 2]];
            // Unity is clockwise-front: the face normal of a front face points along Cross(b-a, c-a).
            if (Vector3.Dot(fn, avg) < 0) { int s = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = s; }
        }
        m.triangles = t;
    }
}
