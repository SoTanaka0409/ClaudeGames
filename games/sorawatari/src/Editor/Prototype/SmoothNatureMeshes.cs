using System.Collections.Generic;
using UnityEngine;

namespace SkyCrossing.EditorTools
{
    /// <summary>
    /// 見本用の「滑らかな」木・岩・草を、ここで形から作る（外の素材は使わない）。
    /// 色は頂点の色に入れ、アニメ調の塗り分け（ToonLit）で描く。角を見せないよう、面の向きはなめらかにつなぐ。
    /// 葉のかたまりは「かたまり全体の中心から外向き」に面の向きを寄せて、ふんわり丸く塗られるようにする。
    /// </summary>
    internal static class SmoothNatureMeshes
    {
        private class Builder
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Color> C = new List<Color>();
            public readonly List<int> T = new List<int>();

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name };
                if (V.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(V);
                m.SetNormals(N);
                // 色は「見た目の色（sRGB）」で書いているので、計算用の色（linear）に直して入れる
                var lin = new List<Color>(C.Count);
                foreach (Color c in C) lin.Add(c.linear);
                m.SetColors(lin);
                m.SetTriangles(T, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        // ---------- 共通：丸い玉（正二十面体を細かくしたもの） ----------
        private static void Icosphere(int subdiv, out List<Vector3> verts, out List<int> tris)
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            verts = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            for (int i = 0; i < verts.Count; i++) verts[i] = verts[i].normalized;
            tris = new List<int> { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            for (int s = 0; s < subdiv; s++)
            {
                var cache = new Dictionary<long, int>();
                var nt = new List<int>();
                var vl = verts;
                int Mid(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (cache.TryGetValue(key, out int idx)) return idx;
                    vl.Add(((vl[a] + vl[b]) * 0.5f).normalized);
                    cache[key] = vl.Count - 1;
                    return vl.Count - 1;
                }
                for (int i = 0; i < tris.Count; i += 3)
                {
                    int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                    int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    nt.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                tris = nt;
            }
        }

        private static float Noise3(Vector3 p) =>
            (Mathf.PerlinNoise(p.x, p.y) + Mathf.PerlinNoise(p.y + 31.7f, p.z) + Mathf.PerlinNoise(p.z + 71.3f, p.x)) / 3f;

        private static Vector3[] SmoothNormals(List<Vector3> v, List<int> t)
        {
            var n = new Vector3[v.Count];
            for (int i = 0; i < t.Count; i += 3)
            {
                Vector3 f = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                n[t[i]] += f; n[t[i + 1]] += f; n[t[i + 2]] += f;
            }
            for (int i = 0; i < n.Length; i++) n[i] = n[i].normalized;
            return n;
        }

        // ---------- 岩 ----------
        /// <summary>滑らかな岩。center と size（元の岩の大きさ）に合わせて形を置く。</summary>
        public static Mesh Rock(int seed, Vector3 center, Vector3 size)
        {
            Icosphere(3, out List<Vector3> v, out List<int> t);
            var off = new Vector3(seed * 3.1f, seed * 7.3f, seed * 1.7f);
            for (int i = 0; i < v.Count; i++)
            {
                Vector3 d = v[i];
                float r = 1f + 0.32f * (Noise3(d * 1.4f + off) - 0.5f) * 2f + 0.08f * (Noise3(d * 4f + off) - 0.5f);
                Vector3 p = d * r;
                if (p.y < -0.25f) p.y = Mathf.Lerp(p.y, -0.25f, 0.7f); // 下を少し平らに
                v[i] = p;
            }
            Vector3[] n = SmoothNormals(v, t);
            Bounds b = new Bounds(v[0], Vector3.zero);
            foreach (Vector3 p in v) b.Encapsulate(p);
            var bl = new Builder();
            for (int i = 0; i < v.Count; i++)
            {
                Vector3 q = v[i] - b.center;
                bl.V.Add(center + new Vector3(q.x / b.size.x * size.x, q.y / b.size.y * size.y, q.z / b.size.z * size.z));
                bl.N.Add(n[i]);
                // 上を向いた所は苔の緑、横は青みのある灰色
                float moss = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.85f, n[i].y));
                bl.C.Add(Color.Lerp(new Color(0.66f, 0.67f, 0.72f), new Color(0.52f, 0.7f, 0.36f), moss));
            }
            bl.T.AddRange(t);
            // 面の向きは、もとの玉の形から計算し直す（大きさを変えた後）
            Mesh m = bl.ToMesh("SmoothRock_" + seed);
            m.RecalculateNormals();
            // 色は、大きさをそろえた後の面の向きで付け直す（上を向いた所だけ苔）
            Vector3[] fn = m.normals;
            var cols = new Color[fn.Length];
            for (int i = 0; i < fn.Length; i++)
            {
                float moss = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 0.92f, fn[i].y));
                float vary = 0.92f + 0.16f * Noise3(bl.V[i] * 0.6f + off);
                cols[i] = (Color.Lerp(new Color(0.5f, 0.5f, 0.55f), new Color(0.42f, 0.58f, 0.3f), moss) * vary).linear;
            }
            m.colors = cols;
            return m;
        }

        // ---------- 広葉樹 ----------
        public static Mesh BroadleafTree(int seed, float height)
        {
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            var bl = new Builder();
            float trunkTop = height * 0.55f;
            Trunk(bl, height * 0.045f, height * 0.025f, trunkTop, 10, 7, R() * 10f, new Color(0.48f, 0.34f, 0.25f), new Color(0.58f, 0.43f, 0.31f));

            var center = new Vector3(0f, height * 0.68f, 0f);
            float canopy = height * 0.3f;
            int blobs = 7 + rng.Next(3);
            var light = new Color(0.62f, 0.84f, 0.34f);
            var dark = new Color(0.27f, 0.52f, 0.26f);
            for (int k = 0; k < blobs; k++)
            {
                float a = k / (float)blobs * Mathf.PI * 2f + R();
                float up = k == 0 ? 0.55f : (R() - 0.35f) * 0.7f;
                Vector3 c = center + (k == 0 ? Vector3.up * canopy * 0.45f : new Vector3(Mathf.Cos(a), up, Mathf.Sin(a)) * canopy * (0.55f + R() * 0.25f));
                float r = canopy * (0.5f + R() * 0.2f);
                Blob(bl, c, r, center, canopy, 2, seed * 13 + k, light, dark);
            }
            return bl.ToMesh("SmoothTree_Broadleaf_" + seed);
        }

        // ---------- 針葉樹 ----------
        public static Mesh PineTree(int seed, float height)
        {
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            var bl = new Builder();
            Trunk(bl, height * 0.035f, height * 0.015f, height * 0.4f, 10, 5, R() * 10f, new Color(0.45f, 0.31f, 0.24f), new Color(0.55f, 0.4f, 0.3f));
            int tiers = 4;
            var light = new Color(0.42f, 0.68f, 0.38f);
            var dark = new Color(0.18f, 0.4f, 0.3f);
            for (int k = 0; k < tiers; k++)
            {
                float f = k / (float)tiers;
                float baseY = height * (0.2f + f * 0.62f);
                float topY = baseY + height * (0.32f - f * 0.04f);
                float rad = height * (0.24f - f * 0.045f) * (0.9f + R() * 0.2f);
                Cone(bl, baseY, topY, rad, 20, R() * 6f, dark, light);
            }
            return bl.ToMesh("SmoothTree_Pine_" + seed);
        }

        private static void Trunk(Builder bl, float r0, float r1, float top, int sides, int rings, float phase, Color c0, Color c1)
        {
            int start = bl.V.Count;
            for (int j = 0; j <= rings; j++)
            {
                float f = j / (float)rings;
                float y = top * f;
                float r = Mathf.Lerp(r0, r1, f) * (j == 0 ? 1.5f : 1f);
                Vector3 sway = new Vector3(Mathf.Sin(f * 2.2f + phase), 0f, Mathf.Cos(f * 1.7f + phase)) * top * 0.04f * f;
                for (int i = 0; i <= sides; i++)
                {
                    float a = i / (float)sides * Mathf.PI * 2f;
                    var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    bl.V.Add(sway + d * r + Vector3.up * (y - (j == 0 ? top * 0.05f : 0f)));
                    bl.N.Add(d);
                    bl.C.Add(Color.Lerp(c0, c1, f));
                }
            }
            for (int j = 0; j < rings; j++)
            {
                for (int i = 0; i < sides; i++)
                {
                    int a = start + j * (sides + 1) + i, b = a + sides + 1;
                    bl.T.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            }
        }

        private static void Blob(Builder bl, Vector3 c, float r, Vector3 canopyCenter, float canopy, int subdiv, int seed, Color light, Color dark)
        {
            Icosphere(subdiv, out List<Vector3> v, out List<int> t);
            int start = bl.V.Count;
            var off = new Vector3(seed * 1.3f, seed * 2.1f, seed * 0.7f);
            foreach (Vector3 d in v)
            {
                Vector3 p = c + d * r * (0.9f + 0.2f * Noise3(d * 2f + off));
                p.y = Mathf.Max(p.y, canopyCenter.y - canopy * 0.75f);
                Vector3 outward = (p - canopyCenter).normalized;
                bl.V.Add(p);
                bl.N.Add(Vector3.Slerp(d, outward, 0.75f).normalized);
                float h = Mathf.InverseLerp(canopyCenter.y - canopy, canopyCenter.y + canopy, p.y);
                bl.C.Add(Color.Lerp(dark, light, Mathf.SmoothStep(0f, 1f, h)));
            }
            foreach (int i in t) bl.T.Add(start + i);
        }

        private static void Cone(Builder bl, float baseY, float topY, float rad, int seg, float phase, Color dark, Color light)
        {
            int tip = bl.V.Count;
            bl.V.Add(new Vector3(0f, topY, 0f)); bl.N.Add(Vector3.up); bl.C.Add(light);
            int ring = bl.V.Count;
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                float wob = 1f + 0.14f * Mathf.Sin(a * 6f + phase);
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                bl.V.Add(d * rad * wob + Vector3.up * (baseY - rad * 0.12f * (1f + Mathf.Sin(a * 6f + phase))));
                bl.N.Add((d * 0.75f + Vector3.up * 0.65f).normalized);
                bl.C.Add(dark);
            }
            int under = bl.V.Count;
            bl.V.Add(new Vector3(0f, baseY + rad * 0.25f, 0f)); bl.N.Add(Vector3.down); bl.C.Add(dark * 0.8f);
            for (int i = 0; i < seg; i++)
            {
                bl.T.AddRange(new[] { tip, ring + i + 1, ring + i });
                bl.T.AddRange(new[] { under, ring + i, ring + i + 1 });
            }
        }

        // ---------- 草・花 ----------
        public static Mesh GrassClump(int seed, float height, bool flowers, Color flowerColor)
        {
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            var bl = new Builder();
            var baseC = new Color(0.28f, 0.48f, 0.2f);
            var tipC = new Color(0.55f, 0.76f, 0.32f);
            int blades = 11;
            for (int k = 0; k < blades; k++)
            {
                float a = R() * Mathf.PI * 2f;
                Vector3 root = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * R() * 0.18f * height;
                Vector3 lean = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (0.25f + R() * 0.35f) * height;
                float h = height * (0.6f + R() * 0.4f);
                float w = height * 0.06f;
                Vector3 side = Vector3.Cross(lean.normalized, Vector3.up).normalized;
                int start = bl.V.Count;
                const int segs = 4;
                for (int s = 0; s <= segs; s++)
                {
                    float f = s / (float)segs;
                    Vector3 p = root + Vector3.up * h * f + lean * f * f;
                    float ww = w * (1f - f);
                    bl.V.Add(p - side * ww); bl.V.Add(p + side * ww);
                    // 草は上向きの面として塗る（地面になじむ）
                    bl.N.Add(Vector3.up); bl.N.Add(Vector3.up);
                    Color col = Color.Lerp(baseC, tipC, f);
                    bl.C.Add(col); bl.C.Add(col);
                }
                for (int s = 0; s < segs; s++)
                {
                    int i0 = start + s * 2;
                    bl.T.AddRange(new[] { i0, i0 + 2, i0 + 1, i0 + 1, i0 + 2, i0 + 3 });
                }
            }
            if (flowers)
            {
                for (int k = 0; k < 4; k++)
                {
                    float a = R() * Mathf.PI * 2f;
                    Vector3 c = new Vector3(Mathf.Cos(a) * 0.15f * height, height * (0.75f + R() * 0.3f), Mathf.Sin(a) * 0.15f * height);
                    Icosphere(1, out List<Vector3> v, out List<int> t);
                    int start = bl.V.Count;
                    foreach (Vector3 d in v)
                    {
                        bl.V.Add(c + new Vector3(d.x, d.y * 0.45f, d.z) * height * 0.05f);
                        bl.N.Add(Vector3.up);
                        bl.C.Add(Color.Lerp(flowerColor, Color.white, d.y > 0.3f ? 0.25f : 0f));
                    }
                    foreach (int i in t) bl.T.Add(start + i);
                }
            }
            return bl.ToMesh((flowers ? "SmoothFlowers_" : "SmoothGrass_") + seed);
        }
    }
}
