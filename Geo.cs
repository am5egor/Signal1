using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Signal
{
    // Сборщик геометрии: коробки с UV в метрах, сгруппированные по материалу и участкам 120 × 120 м
    // (участки нужны, чтобы камера отсекала невидимые части города).
    public class Geo
    {
        class Buf
        {
            public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<Vector4> tan = new List<Vector4>();
            public readonly List<int> idx = new List<int>();
        }
        readonly Dictionary<(Material, int, int), Buf> bufs = new Dictionary<(Material, int, int), Buf>();
        const float Cell = 120;

        Buf Get(Material m, Vector3 p)
        {
            var k = (m, Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell));
            if (!bufs.TryGetValue(k, out var b)) { b = new Buf(); bufs[k] = b; }
            return b;
        }

        // p0..p3 по контуру; uv в метрах; tangent — направление роста u.
        public void Quad(Material m, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 nrm,
                         Vector2 t0, Vector2 t1, Vector2 t2, Vector2 t3, Vector3 tangent, Vector3 vdir)
        {
            Vector2 tile = Mats.TileOf(m);
            Buf b = Get(m, (p0 + p2) * 0.5f);
            int s = b.v.Count;
            float w = Vector3.Dot(Vector3.Cross(nrm, tangent), vdir) >= 0 ? 1 : -1;
            Vector4 tg = new Vector4(tangent.x, tangent.y, tangent.z, w);
            Vector3[] p = { p0, p1, p2, p3 };
            Vector2[] t = { t0, t1, t2, t3 };
            for (int i = 0; i < 4; i++)
            {
                b.v.Add(p[i]); b.n.Add(nrm); b.tan.Add(tg);
                b.uv.Add(new Vector2(t[i].x / tile.x, t[i].y / tile.y));
            }
            // В Unity лицевая сторона — обход по часовой стрелке, если смотреть со стороны нормали.
            bool ok = Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), nrm) > 0;
            if (ok) { b.idx.Add(s); b.idx.Add(s + 1); b.idx.Add(s + 2); b.idx.Add(s); b.idx.Add(s + 2); b.idx.Add(s + 3); }
            else { b.idx.Add(s); b.idx.Add(s + 2); b.idx.Add(s + 1); b.idx.Add(s); b.idx.Add(s + 3); b.idx.Add(s + 2); }
        }

        // Коробка a..b. side — стены, top — верх (null — как стены), низ рисуется только если поднят над землёй.
        public void Box(Material side, Material top, Vector3 a, Vector3 b)
        {
            if (top == null) top = side;
            float dx = b.x - a.x, dz = b.z - a.z;
            // верх
            Quad(top, new Vector3(a.x, b.y, a.z), new Vector3(a.x, b.y, b.z), new Vector3(b.x, b.y, b.z), new Vector3(b.x, b.y, a.z), Vector3.up,
                 new Vector2(a.x, a.z), new Vector2(a.x, b.z), new Vector2(b.x, b.z), new Vector2(b.x, a.z), Vector3.right, Vector3.forward);
            if (a.y > 0.01f)
                Quad(top, new Vector3(a.x, a.y, a.z), new Vector3(b.x, a.y, a.z), new Vector3(b.x, a.y, b.z), new Vector3(a.x, a.y, b.z), Vector3.down,
                     new Vector2(a.x, a.z), new Vector2(b.x, a.z), new Vector2(b.x, b.z), new Vector2(a.x, b.z), Vector3.right, Vector3.forward);
            // −z: вправо = +x
            Quad(side, new Vector3(a.x, a.y, a.z), new Vector3(a.x, b.y, a.z), new Vector3(b.x, b.y, a.z), new Vector3(b.x, a.y, a.z), Vector3.back,
                 new Vector2(0, a.y), new Vector2(0, b.y), new Vector2(dx, b.y), new Vector2(dx, a.y), Vector3.right, Vector3.up);
            // +z: вправо = −x
            Quad(side, new Vector3(b.x, a.y, b.z), new Vector3(b.x, b.y, b.z), new Vector3(a.x, b.y, b.z), new Vector3(a.x, a.y, b.z), Vector3.forward,
                 new Vector2(0, a.y), new Vector2(0, b.y), new Vector2(dx, b.y), new Vector2(dx, a.y), Vector3.left, Vector3.up);
            // −x: вправо = −z
            Quad(side, new Vector3(a.x, a.y, b.z), new Vector3(a.x, b.y, b.z), new Vector3(a.x, b.y, a.z), new Vector3(a.x, a.y, a.z), Vector3.left,
                 new Vector2(0, a.y), new Vector2(0, b.y), new Vector2(dz, b.y), new Vector2(dz, a.y), Vector3.back, Vector3.up);
            // +x: вправо = +z
            Quad(side, new Vector3(b.x, a.y, a.z), new Vector3(b.x, b.y, a.z), new Vector3(b.x, b.y, b.z), new Vector3(b.x, a.y, b.z), Vector3.right,
                 new Vector2(0, a.y), new Vector2(0, b.y), new Vector2(dz, b.y), new Vector2(dz, a.y), Vector3.forward, Vector3.up);
        }

        public void Build(Transform parent, bool shadows = true)
        {
            foreach (var kv in bufs)
            {
                var b = kv.Value;
                var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(b.v); mesh.SetNormals(b.n); mesh.SetTangents(b.tan); mesh.SetUVs(0, b.uv);
                mesh.SetTriangles(b.idx, 0);
                mesh.RecalculateBounds();
                var go = new GameObject(kv.Key.Item1.name);
                go.transform.SetParent(parent, false);
                go.isStatic = true;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = kv.Key.Item1;
                mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            bufs.Clear();
        }
    }
}
