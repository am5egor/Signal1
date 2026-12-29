using System.Collections.Generic;
using UnityEngine;

namespace Signal
{
    // Перенос world.h: тот же город 10 × 10 кварталов, шаг 60 м, те же особые кварталы.
    public static class City
    {
        public const float PITCH = 60, WORLD = 600;
        public const int NB = 10;
        public static readonly List<Vector3> Lamps = new List<Vector3>();
        public static readonly List<(Vector3 p, Color c)> Neons = new List<(Vector3, Color)>();

        public static readonly Vector3 P_WAKE = new Vector3(264, 0, 269), P_DOC = new Vector3(267, 0, 263), P_FIXER = new Vector3(338, 0, 265),
            P_VENDOR = new Vector3(270, 0, 317.4f), P_EXO = new Vector3(18.5f, 0, 28), P_BEACON = new Vector3(276, 0, 351.4f);

        static readonly Color32 NEON_PINK = new Color32(255, 45, 150, 255), NEON_CYAN = new Color32(40, 230, 255, 255), NEON_YEL = new Color32(255, 220, 60, 255),
            NEON_GRN = new Color32(70, 255, 140, 255), NEON_RED = new Color32(255, 60, 60, 255), NEON_VIO = new Color32(170, 90, 255, 255);

        static Geo G;
        static GameObject colRoot;
        static float bc(int i) { return i * PITCH + 30; }

        // m как в C++: 0 — обычный, 2 — фасад, 4/5/7 — неон, 6 — тротуар; альфа 254 — светится.
        static Material Mat(Color32 c, int m)
        {
            if (m == 4 || m == 5 || m == 7 || c.a == 254) return Mats.Neon(c, m == 5 ? Mats.NeonNits * 1.4f : Mats.NeonNits);
            if (m == 6) return Mats.Sidewalk;
            return Mats.Plain(c, 0.45f, 0);
        }
        static void Collider(float x0, float y0, float z0, float x1, float y1, float z1)
        {
            { var hb = new Bounds(); hb.SetMinMax(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1)); houses.Add(hb); }
            var bc = colRoot.AddComponent<BoxCollider>();
            bc.center = new Vector3((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2);
            bc.size = new Vector3(x1 - x0, y1 - y0, z1 - z0);
        }
        static void solid(float x0, float y0, float z0, float x1, float y1, float z1, Color32 c, int m = 0)
        {
            Collider(x0, y0, z0, x1, y1, z1);
            deco(x0, y0, z0, x1, y1, z1, c, m);
        }
        // Вывески на стенах ставятся после того, как построен весь город: дома в квартале стоят вплотную,
        // и вывеска одного дома могла торчать из окна соседнего. Если вывеска задевает чужой дом — её нет.
        static readonly List<Bounds> houses = new List<Bounds>();
        struct Sign { public Bounds b; public Color32 c; public int m; }
        static readonly List<Sign> signs = new List<Sign>();
        static void sign(float x0, float y0, float z0, float x1, float y1, float z1, Color32 c, int m, bool place = true)
        {
            Rng.F(); // та же последовательность случайных чисел, что и у deco
            if (!place) return; // случайное число всё равно взято — остальной город не сдвигается
            var b = new Bounds(); b.SetMinMax(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1));
            signs.Add(new Sign { b = b, c = c, m = m });
        }
        static void flushSigns()
        {
            foreach (var s in signs)
            {
                var t = s.b; t.Expand(-0.02f); // своя стена касается вывески вплотную — это не пересечение
                bool hit = false;
                foreach (var h in houses) if (h.Intersects(t)) { hit = true; break; }
                if (hit) continue;
                var mat = Mat(s.c, s.m);
                G.Box(mat, mat, s.b.min, s.b.max);
                float area = Mathf.Max(s.b.size.x, s.b.size.z) * s.b.size.y;
                if (area > 1.2f) Neons.Add((s.b.center, s.c));
            }
            signs.Clear(); houses.Clear();
        }
        static void deco(float x0, float y0, float z0, float x1, float y1, float z1, Color32 c, int m = 0)
        {
            Rng.F(); // в C++ здесь брался случайный оттенок — держим ту же последовательность
            var mat = Mat(c, m);
            G.Box(mat, m == 0 || m == 6 ? null : mat, new Vector3(x0, y0, z0), new Vector3(x1, y1, z1));
            if (m == 4 || m == 5)
            {
                float area = Mathf.Max(x1 - x0, z1 - z0) * (y1 - y0);
                if (area > 1.2f) Neons.Add((new Vector3((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), c));
            }
        }
        static Color32 neonPick()
        {
            Color32[] pal = { NEON_PINK, NEON_CYAN, NEON_YEL, NEON_GRN, NEON_VIO, NEON_RED };
            return pal[Rng.I(0, 5)];
        }
        static Color32 C(int r, int g, int b, int a = 255) { return new Color32((byte)r, (byte)g, (byte)b, (byte)a); }

        static void building(float x0, float z0, float x1, float z1, float h)
        {
            Color32 c = C(Rng.I(34, 62), Rng.I(34, 60), Rng.I(40, 72));
            float cx = (x0 + x1) / 2, cz = (z0 + z1) / 2;
            float h1 = h, inset = 0;
            if (h > 44 && Rng.F() < 0.55f && x1 - x0 > 12 && z1 - z0 > 12) { h1 = h * Rng.R(0.5f, 0.75f); inset = Rng.R(2, 3.5f); }
            float sd = Rng.F();
            var fac = Mats.FacadeTinted(Mathf.Min(5, (int)(sd * 6)), c);
            Collider(x0, 0, z0, x1, h1, z1);
            G.Box(fac, Mats.Roof, new Vector3(x0, 0, z0), new Vector3(x1, h1, z1));
            if (inset > 0)
            {
                Collider(x0 + inset, h1, z0 + inset, x1 - inset, h, z1 - inset);
                G.Box(fac, Mats.Roof, new Vector3(x0 + inset, h1, z0 + inset), new Vector3(x1 - inset, h, z1 - inset));
                deco(x0 - 0.15f, h1, z0 - 0.15f, x1 + 0.15f, h1 + 0.5f, z1 + 0.15f, C(26, 26, 32));
            }
            int signs = Rng.I(1, 2);
            for (int k = 0; k < signs; k++)
            {
                Color32 nc = neonPick();
                float y = Rng.R(5.0f, Mathf.Max(5.5f, Mathf.Min(h1 - 3, 18f))), hh = Rng.R(0.8f, 2.0f);
                float w = Rng.R(2.5f, Mathf.Max(3f, Mathf.Min(x1 - x0, z1 - z0) * 0.5f));
                switch (Rng.I(0, 3))
                {
                    case 0: sign(cx - w / 2, y, z0 - 0.06f, cx + w / 2, y + hh, z0, nc, 4, x1 - x0 >= 10); break; // тонкая световая панель вплотную к стене
                    case 1: sign(cx - w / 2, y, z1, cx + w / 2, y + hh, z1 + 0.06f, nc, 4, x1 - x0 >= 10); break;
                    case 2: sign(x0 - 0.06f, y, cz - w / 2, x0, y + hh, cz + w / 2, nc, 4, z1 - z0 >= 10); break; // на узких торцах вывеска ложится поверх окон — их пропускаем
                    default: sign(x1, y, cz - w / 2, x1 + 0.06f, y + hh, cz + w / 2, nc, 4, z1 - z0 >= 10); break;
                }
            }
            if (Rng.F() < 0.45f)
            {
                Color32 nc = neonPick();
                float top = Mathf.Min(h1, Rng.R(8, 26));
                float px = Rng.F() < 0.5f ? x0 - 0.13f : x1 + 0.13f, pz = Rng.F() < 0.5f ? z0 + 1 : z1 - 1; // столб-вывеска крепится к стене, а не висит в воздухе
                sign(px - 0.12f, 4.5f, pz - 0.5f, px + 0.12f, top, pz + 0.5f, nc, 4);
            }
            if (Rng.F() < 0.7f)
            {
                float d = 1.3f;
                if (Rng.F() < 0.5f) deco(x0 + 1, 3.9f, z0 - d, x1 - 1, 4.05f, z0, C(24, 24, 30));
                else deco(x0 - d, 3.9f, z0 + 1, x0, 4.05f, z1 - 1, C(24, 24, 30));
            }
            float rx0 = x0 + inset, rz0 = z0 + inset, rx1 = x1 - inset, rz1 = z1 - inset;
            deco(rx0 - 0.12f, h, rz0 - 0.12f, rx1 + 0.12f, h + 0.6f, rz0 + 0.2f, C(24, 24, 30));
            deco(rx0 - 0.12f, h, rz1 - 0.2f, rx1 + 0.12f, h + 0.6f, rz1 + 0.12f, C(24, 24, 30));
            deco(rx0 - 0.12f, h, rz0, rx0 + 0.2f, h + 0.6f, rz1, C(24, 24, 30));
            deco(rx1 - 0.2f, h, rz0, rx1 + 0.12f, h + 0.6f, rz1, C(24, 24, 30));
            int units = Rng.I(1, 4);
            for (int k = 0; k < units; k++)
            {
                float ux = Rng.R(rx0 + 1.5f, rx1 - 3.5f), uz = Rng.R(rz0 + 1.5f, rz1 - 3.5f), us = Rng.R(1.2f, 2.6f);
                deco(ux, h, uz, ux + us, h + Rng.R(0.9f, 1.8f), uz + us * Rng.R(0.7f, 1.3f), C(44, 46, 52));
            }
            if (h > 40)
            {
                float ah = Rng.R(6, 16);
                deco(cx - 0.1f, h, cz - 0.1f, cx + 0.1f, h + ah, cz + 0.1f, C(50, 50, 56));
                deco(cx - 0.22f, h + ah, cz - 0.22f, cx + 0.22f, h + ah + 0.4f, cz + 0.22f, NEON_RED, 7);
            }
            if (h > 34 && Rng.F() < 0.4f)
            {
                Color32 nc = neonPick();
                if (Rng.F() < 0.5f) deco(cx - 5, h + 1.2f, cz - 0.15f, cx + 5, h + 6, cz + 0.15f, nc, 5);
                else deco(cx - 0.15f, h + 1.2f, cz - 5, cx + 0.15f, h + 6, cz + 5, nc, 5);
            }
        }

        static void room(float x0, float z0, float x1, float z1, float h, int side, float dw, Color32 wc, Color32 neon, float dh = 3) // dh — высота проёма
        {
            const float t = 0.5f;
            float cx = (x0 + x1) / 2, cz = (z0 + z1) / 2;
            for (int s = 0; s < 4; s++)
            {
                if (s < 2)
                {
                    float z = s == 0 ? z0 : z1 - t;
                    if (s == side)
                    {
                        solid(x0, 0, z, cx - dw / 2, h, z + t, wc);
                        solid(cx + dw / 2, 0, z, x1, h, z + t, wc);
                        solid(cx - dw / 2, dh, z, cx + dw / 2, h, z + t, wc);
                        float zo = s == 0 ? z - 0.12f : z + t;
                        deco(cx - dw / 2 - 0.3f, dh, zo, cx + dw / 2 + 0.3f, dh + 0.25f, zo + 0.12f, neon, 4);
                        deco(cx - dw / 2 - 0.3f, 0, zo, cx - dw / 2, dh, zo + 0.12f, neon, 4);
                        deco(cx + dw / 2, 0, zo, cx + dw / 2 + 0.3f, dh, zo + 0.12f, neon, 4);
                    }
                    else solid(x0, 0, z, x1, h, z + t, wc);
                }
                else
                {
                    float x = s == 2 ? x0 : x1 - t;
                    if (s == side)
                    {
                        solid(x, 0, z0, x + t, h, cz - dw / 2, wc);
                        solid(x, 0, cz + dw / 2, x + t, h, z1, wc);
                        solid(x, dh, cz - dw / 2, x + t, h, cz + dw / 2, wc);
                    }
                    else solid(x, 0, z0, x + t, h, z1, wc);
                }
            }
            solid(x0, h, z0, x1, h + 0.5f, z1, C(14, 14, 20));
            deco(x0 + t, 0, z0 + t, x1 - t, 0.14f, z1 - t, C(30, 32, 44));
            for (float x = x0 + 3; x < x1 - 3; x += 6) deco(x, h - 0.12f, cz - 0.15f, x + 2.5f, h - 0.02f, cz + 0.15f, neon, 4);
        }
        static void crate(float x, float z, float s)
        {
            Color32 c = Rng.F() < 0.5f ? C(58, 50, 40) : C(40, 52, 62);
            solid(x - s / 2, 0, z - s / 2, x + s / 2, s, z + s / 2, c);
            deco(x - s / 2 - 0.02f, s * 0.45f, z - s / 2 - 0.02f, x + s / 2 + 0.02f, s * 0.52f, z + s / 2 + 0.02f, NEON_YEL, 4);
        }
        static void wallSeg(float x0, float z0, float x1, float z1, float h)
        {
            solid(x0, 0, z0, x1, h, z1, C(34, 36, 44));
            deco(x0 - 0.03f, h - 0.15f, z0 - 0.03f, x1 + 0.03f, h, z1 + 0.03f, NEON_RED, 4);
        }
        public static int blockKind(int i, int j)
        {
            if (i == 4 && j == 4) return 1;
            if (i == 5 && j == 4) return 2;
            if (i == 4 && j == 5) return 3;
            if (i == 1 && j == 7) return 4;
            if (i == 8 && j == 1) return 5;
            if (i == 8 && j == 8) return 6;
            if (i == 1 && j == 2) return 7;
            if (i == 7 && j == 5) return 8;
            if (i == 2 && j == 8) return 9;
            if (i == 0 && j == 0) return 10;
            return 0;
        }

        public static void Build(Transform root)
        {
            Rng.S = 990017;
            Lamps.Clear(); Neons.Clear();
            G = new Geo();
            colRoot = new GameObject("Colliders");
            colRoot.transform.SetParent(root, false);
            colRoot.isStatic = true;

            // земля: асфальт на всю карту
            G.Quad(Mats.Asphalt, new Vector3(-60, 0, -60), new Vector3(-60, 0, 660), new Vector3(660, 0, 660), new Vector3(660, 0, -60), Vector3.up,
                   new Vector2(-60, -60), new Vector2(-60, 660), new Vector2(660, 660), new Vector2(660, -60), Vector3.right, Vector3.forward);
            var ground = colRoot.AddComponent<BoxCollider>();
            ground.center = new Vector3(300, -0.5f, 300); ground.size = new Vector3(720, 1, 720);
            Color32 wallC = C(16, 16, 24);
            solid(-10, 0, -10, 610, 30, -8, wallC, 2); solid(-10, 0, 608, 610, 30, 610, wallC, 2);
            solid(-10, 0, -8, -8, 30, 608, wallC, 2); solid(608, 0, -8, 610, 30, 608, wallC, 2);

            for (int i = 0; i < NB; i++)
                for (int j = 0; j < NB; j++)
                {
                    float bx = i * PITCH + 8, bz = j * PITCH + 8;
                    solid(bx, 0, bz, bx + 44, 0.12f, bz + 44, C(58, 58, 64), 6); // тротуар с бордюром
                    Color32 wc = C(40, 42, 54);
                    switch (blockKind(i, j))
                    {
                        case 1:
                            room(258, 258, 282, 274, 4.5f, 1, 3, C(44, 52, 56), NEON_GRN);
                            solid(262, 0, 262.5f, 266, 0.9f, 264.5f, C(70, 80, 90));
                            deco(262, 0.9f, 262.5f, 266, 0.95f, 264.5f, NEON_GRN, 4);
                            solid(276, 0, 259, 281, 2.2f, 260.5f, C(36, 40, 50));
                            deco(276.2f, 1.2f, 260.5f, 280.8f, 1.9f, 260.56f, NEON_CYAN, 5);
                            deco(269, 5.3f, 274.2f, 271, 8.3f, 274.5f, NEON_GRN, 4);
                            deco(267.5f, 6.3f, 274.2f, 272.5f, 7.3f, 274.5f, NEON_GRN, 4);
                            building(252, 250, 288, 257.5f, 46);
                            building(250, 262, 256, 290, 22);
                            building(284, 262, 290, 290, 30);
                            break;
                        case 2:
                            room(316, 258, 344, 276, 5, 1, 3, C(48, 34, 52), NEON_PINK);
                            solid(320, 0, 261.5f, 334, 1.1f, 262.7f, C(60, 40, 60));
                            deco(320, 1.1f, 261.5f, 334, 1.16f, 262.7f, NEON_PINK, 4);
                            for (int k = 0; k < 3; k++) solid(321 + k * 5, 0, 269, 322.6f + k * 5, 0.8f, 270.6f, C(50, 40, 56));
                            deco(322, 5.8f, 276.2f, 338, 8.2f, 276.5f, NEON_PINK, 5);
                            building(312, 250, 348, 257.5f, 60);
                            building(310, 262, 314.5f, 290, 26);
                            building(346, 262, 350, 290, 18);
                            break;
                        case 3:
                            for (int k = 0; k < 6; k++)
                            {
                                float x = 256 + (k % 3) * 14, z = k < 3 ? 316 : 331;
                                Color32 nc = neonPick();
                                solid(x - 1.6f, 0, z - 0.5f, x + 1.6f, 1.1f, z + 0.5f, C(50, 46, 40));
                                deco(x - 2.2f, 2.7f, z - 1.6f, x + 2.2f, 2.85f, z + 1.6f, nc, 4);
                                deco(x - 2.1f, 0, z - 1.5f, x - 1.95f, 2.7f, z - 1.35f, wc); deco(x + 1.95f, 0, z - 1.5f, x + 2.1f, 2.7f, z - 1.35f, wc);
                                deco(x - 1.2f, 1.1f, z - 0.3f, x + 1.2f, 1.4f, z + 0.3f, nc, 5);
                            }
                            building(250, 342, 290, 350, 28);
                            solid(275.4f, 0, 350, 276.6f, 1.3f, 350.6f, C(44, 46, 40));
                            deco(275.9f, 1.3f, 350.2f, 276.1f, 2.7f, 350.4f, C(36, 38, 44));
                            deco(275.82f, 2.7f, 350.12f, 276.18f, 2.95f, 350.48f, NEON_VIO, 7);
                            deco(275.5f, 0.7f, 350.6f, 276.5f, 1.2f, 350.64f, NEON_VIO, 5);
                            break;
                        case 4:
                            wallSeg(70, 430, 86, 430.4f, 3); wallSeg(92, 430, 110, 430.4f, 3);
                            wallSeg(70, 469.6f, 110, 470, 3); wallSeg(70, 430, 70.4f, 470, 3);
                            wallSeg(109.6f, 430, 110, 446, 3); wallSeg(109.6f, 454, 110, 470, 3);
                            room(74, 434, 94, 450, 6, 1, 4, C(50, 44, 38), NEON_YEL);
                            solid(77, 0, 437, 79, 1.2f, 439, C(30, 60, 70));
                            deco(76.98f, 0.5f, 436.98f, 79.02f, 0.7f, 439.02f, NEON_CYAN, 4);
                            crate(88, 438, 1.6f); crate(90, 444, 1.4f); crate(82, 445, 1.5f);
                            for (int k = 0; k < 9; k++) crate(Rng.R(97, 107), Rng.R(433, 467), Rng.R(1.3f, 1.9f));
                            for (int k = 0; k < 5; k++) crate(Rng.R(74, 94), Rng.R(455, 467), Rng.R(1.3f, 1.9f));
                            break;
                        case 5:
                            wallSeg(490, 70, 530, 70.4f, 3.5f); wallSeg(490, 109.6f, 506, 110, 3.5f); wallSeg(514, 109.6f, 530, 110, 3.5f);
                            wallSeg(490, 70, 490.4f, 86, 3.5f); wallSeg(490, 91, 490.4f, 110, 3.5f); wallSeg(529.6f, 70, 530, 110, 3.5f);
                            for (int a = 0; a < 3; a++)
                                for (int b = 0; b < 2; b++)
                                {
                                    float x = 498 + a * 12, z = 80 + b * 14;
                                    solid(x - 2, 0, z - 2, x + 2, 5, z + 2, C(38, 44, 52));
                                    deco(x - 2.05f, 3.6f, z - 2.05f, x + 2.05f, 3.9f, z + 2.05f, NEON_CYAN, 4);
                                    deco(x - 0.3f, 5, z - 0.3f, x + 0.3f, 8, z + 0.3f, NEON_CYAN, 5);
                                }
                            solid(509, 0, 71, 511, 1.4f, 72.6f, C(30, 34, 44));
                            deco(509.1f, 0.9f, 72.6f, 510.9f, 1.4f, 72.66f, NEON_CYAN, 5);
                            solid(501.4f, 0, 103.4f, 502.6f, 1.2f, 104.6f, wc); solid(517.4f, 0, 103.4f, 518.6f, 1.2f, 104.6f, wc);
                            break;
                        case 6:
                            room(490, 490, 530, 530, 10, 0, 5, C(30, 32, 44), NEON_YEL);
                            for (int a = 0; a < 2; a++)
                                for (int b = 0; b < 3; b++)
                                {
                                    float x = 500 + a * 20, z = 500 + b * 10;
                                    solid(x - 0.9f, 0, z - 0.9f, x + 0.9f, 10, z + 0.9f, C(40, 40, 54));
                                    deco(x - 0.95f, 1, z - 0.95f, x + 0.95f, 1.2f, z + 0.95f, NEON_YEL, 4);
                                }
                            solid(508.5f, 0, 528, 511.5f, 1.5f, 529.5f, C(26, 28, 40));
                            deco(508.7f, 0.9f, 527.94f, 511.3f, 1.5f, 528, NEON_YEL, 5);
                            deco(505, 2.2f, 529.3f, 515, 7.5f, 529.5f, NEON_YEL, 5);
                            {
                                var fac = Mats.FacadeTinted(1, C(20, 22, 32));
                                Collider(494, 10.5f, 494, 526, 160, 526);
                                G.Box(fac, Mats.Roof, new Vector3(494, 10.5f, 494), new Vector3(526, 160, 526));
                            }
                            for (float y = 30; y < 160; y += 26) deco(493.7f, y, 493.7f, 526.3f, y + 0.8f, 526.3f, NEON_YEL, 4);
                            deco(506, 12, 493.6f, 514, 20, 494, NEON_YEL, 5);
                            break;
                        case 7:
                            building(72, 132, 88, 144, 22); building(92, 132, 108, 144, 30);
                            wallSeg(70, 168, 84, 168.4f, 2.5f); wallSeg(96, 168, 110, 168.4f, 2.5f);
                            for (int k = 0; k < 10; k++) crate(Rng.R(73, 107), Rng.R(148, 165), Rng.R(1.3f, 1.9f));
                            break;
                        case 8:
                            building(432, 312, 468, 320, 34);
                            for (int k = 0; k < 5; k++)
                            {
                                float x = 434 + k * 7.5f, z = (k % 2) == 1 ? 338 : 345;
                                solid(x, 0, z - 1.3f, x + 6, 2.6f, z + 1.3f, C(Rng.I(40, 90), 40, Rng.I(40, 80)));
                            }
                            for (int k = 0; k < 6; k++) crate(Rng.R(432, 468), Rng.R(324, 333), 1.5f);
                            break;
                        case 9:
                            building(132, 520, 168, 528, 24);
                            wallSeg(130, 492, 130.4f, 520, 2.5f); wallSeg(169.6f, 492, 170, 520, 2.5f);
                            for (int k = 0; k < 6; k++) crate(Rng.R(133, 167), Rng.R(512, 518), 1.5f);
                            break;
                        case 10:
                            wallSeg(10, 10, 50, 10.4f, 4); wallSeg(10, 49.6f, 50, 50, 4); wallSeg(10, 10, 10.4f, 50, 4);
                            wallSeg(49.6f, 10, 50, 24, 4); wallSeg(49.6f, 32, 50, 50, 4);
                            room(13, 17, 31, 39, 7.5f, 3, 6, C(46, 46, 40), NEON_YEL, 5); // ворота склада высокие: в них проходят «Атлант» и Молох
                            solid(14.5f, 0, 24.6f, 21.6f, 0.3f, 31.4f, C(30, 30, 34));
                            deco(14.5f, 0.3f, 24.6f, 21.6f, 0.32f, 24.72f, NEON_RED, 4); deco(14.5f, 0.3f, 31.28f, 21.6f, 0.32f, 31.4f, NEON_RED, 4);
                            deco(21.48f, 0.3f, 24.6f, 21.6f, 0.32f, 31.4f, NEON_RED, 4);
                            for (int k = 0; k < 5; k++) deco(15.2f + k * 1.3f, 0.3f, 25.2f, 15.32f + k * 1.3f, 0.315f, 30.8f, C(255, 50, 40, 254));
                            solid(13.5f, 0, 26.6f, 14.5f, 5.2f, 29.4f, C(40, 40, 44));
                            for (int k = 0; k < 4; k++) { float z = 25.4f + k * 1.75f; deco(21.6f, 0.02f, z, 24.0f + (k % 2) * 1.5f, 0.14f, z + 0.14f, C(20, 20, 24)); }
                            deco(16, 0.02f, 17.5f, 16.16f, 0.14f, 24.6f, C(20, 20, 24)); deco(19, 0.02f, 31.4f, 19.16f, 0.14f, 38.5f, C(20, 20, 24));
                            for (int k = 0; k < 3; k++)
                            {
                                deco(15.5f + k * 2.2f, 1.6f, 17.5f, 17.1f + k * 2.2f, 2.7f, 17.56f, k == 1 ? NEON_RED : C(255, 150, 40), 5);
                                deco(15.5f + k * 2.2f, 1.6f, 38.44f, 17.1f + k * 2.2f, 2.7f, 38.5f, k == 1 ? C(255, 150, 40) : NEON_RED, 5);
                            }
                            deco(13.5f, 5.6f, 21, 13.56f, 6.6f, 35, NEON_YEL, 5);
                            crate(21, 20, 1.6f); crate(27, 36, 1.5f); crate(23, 36.5f, 1.3f);
                            for (int k = 0; k < 9; k++) crate(Rng.R(35, 46), Rng.R(13, 47), Rng.R(1.3f, 1.9f));
                            break;
                        default:
                            {
                                float x0 = bx + 4, z0 = bz + 4, x1 = bx + 40, z1 = bz + 40;
                                float tall = 1.0f + 1.6f * Mathf.Exp(-(Mathf.Pow(bc(i) - 300, 2) + Mathf.Pow(bc(j) - 300, 2)) / 60000f);
                                int lay = Rng.I(0, 3);
                                if (lay == 0) building(x0, z0, x1, z1, Rng.R(30, 70) * tall);
                                else if (lay == 1) { building(x0, z0, x0 + 16, z1, Rng.R(14, 50) * tall); building(x0 + 20, z0, x1, z1, Rng.R(14, 50) * tall); }
                                else if (lay == 2) { building(x0, z0, x1, z0 + 16, Rng.R(14, 50) * tall); building(x0, z0 + 20, x1, z1, Rng.R(14, 50) * tall); }
                                else
                                    for (int a = 0; a < 2; a++)
                                        for (int b = 0; b < 2; b++) building(x0 + a * 20, z0 + b * 20, x0 + a * 20 + 16, z0 + b * 20 + 16, Rng.R(10, 44) * tall);
                            }
                            break;
                    }
                }

            // Фонари вдоль всех дорог: шаг 20 м, по обе стороны.
            for (int k = 0; k <= NB; k++)
                for (int n = 0; n < 30; n++)
                    for (int sgn = -1; sgn <= 1; sgn += 2)
                    {
                        float c0 = k * PITCH, a = n * 20 + 10f, off = sgn * 8.6f, hd = sgn * 7.3f;
                        Lamp(new Vector3(c0 + off, 0, a), new Vector3(c0 + hd, 0, a));
                        Lamp(new Vector3(a, 0, c0 + off), new Vector3(a, 0, c0 + hd));
                    }
            // Автоматы и урны на тротуарах.
            for (int i = 0; i < NB; i++)
                for (int j = 0; j < NB; j++)
                {
                    if (blockKind(i, j) != 0) continue;
                    float bx = i * PITCH + 8, bz = j * PITCH + 8;
                    for (int k = 0; k < 3; k++)
                    {
                        float t = Rng.R(6, 38);
                        bool vend = Rng.F() < 0.5f;
                        float w = vend ? 1.0f : 0.5f, hh = vend ? 1.9f : 0.9f;
                        float px = (k % 2) == 1 ? bx + t : bx + 2.6f, pz = (k % 2) == 1 ? bz + 2.6f : bz + t;
                        solid(px, 0.12f, pz, px + w, hh, pz + w * 0.7f, vend ? C(30, 32, 40) : C(40, 44, 40));
                        if (vend)
                        {
                            if (k % 2 == 1) deco(px + 0.08f, 0.6f, pz - 0.03f, px + w - 0.08f, 1.7f, pz, neonPick(), 5);
                            else deco(px - 0.03f, 0.6f, pz + 0.06f, px, 1.7f, pz + w * 0.7f - 0.06f, neonPick(), 5);
                        }
                    }
                }
            flushSigns();
            RoadMarkings();
            G.Build(root);
        }

        // Столб у тротуара, консоль над дорогой и плафон.
        static void Lamp(Vector3 pole, Vector3 head)
        {
            Collider(pole.x - 0.09f, 0, pole.z - 0.09f, pole.x + 0.09f, 6.7f, pole.z + 0.09f);
            G.Box(Mats.DarkMetal, null, new Vector3(pole.x - 0.09f, 0, pole.z - 0.09f), new Vector3(pole.x + 0.09f, 6.7f, pole.z + 0.09f));
            G.Box(Mats.DarkMetal, null, new Vector3(Mathf.Min(pole.x, head.x) - 0.05f, 6.55f, Mathf.Min(pole.z, head.z) - 0.05f),
                  new Vector3(Mathf.Max(pole.x, head.x) + 0.05f, 6.67f, Mathf.Max(pole.z, head.z) + 0.05f));
            bool alongZ = Mathf.Abs(pole.x - head.x) > 0.1f;
            float hx = alongZ ? 0.3f : 0.14f, hz = alongZ ? 0.14f : 0.3f;
            G.Box(Mats.DarkMetal, null, new Vector3(head.x - hx - 0.03f, 6.5f, head.z - hz - 0.03f), new Vector3(head.x + hx + 0.03f, 6.6f, head.z + hz + 0.03f));
            G.Box(Mats.LampHead, null, new Vector3(head.x - hx, 6.44f, head.z - hz), new Vector3(head.x + hx, 6.5f, head.z + hz));
            Lamps.Add(new Vector3(head.x, 6.4f, head.z));
        }

        // Разметка: прерывистая осевая и зебры у перекрёстков.
        static void RoadMarkings()
        {
            for (int k = 0; k <= NB; k++)
            {
                float c0 = k * PITCH;
                for (float a = 0; a < WORLD; a += 9)
                {
                    float m = a % PITCH;
                    if (m < 10 || m > 48) continue;
                    G.Box(Mats.Paint, null, new Vector3(c0 - 0.08f, 0, a), new Vector3(c0 + 0.08f, 0.006f, a + 4));
                    G.Box(Mats.Paint, null, new Vector3(a, 0, c0 - 0.08f), new Vector3(a + 4, 0.006f, c0 + 0.08f));
                }
                for (int j = 0; j < NB; j++)
                {
                    float s = j * PITCH;
                    for (int q = 0; q < 2; q++)
                    {
                        float zc = q == 0 ? s + 10 : s + 48; // зебра у входа на перекрёсток
                        for (float x = -6.5f; x < 6.5f; x += 1.2f)
                        {
                            G.Box(Mats.Paint, null, new Vector3(c0 + x, 0, zc), new Vector3(c0 + x + 0.6f, 0.006f, zc + 2.5f));
                            G.Box(Mats.Paint, null, new Vector3(zc, 0, c0 + x), new Vector3(zc + 2.5f, 0.006f, c0 + x + 0.6f));
                        }
                    }
                }
            }
        }
    }
}
