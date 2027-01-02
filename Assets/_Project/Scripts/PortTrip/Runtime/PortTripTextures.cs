using UnityEngine;

namespace Game.PortTrip.Runtime
{
    public static class PortTripTextures
    {
        public static Texture2D CreateConcreteTex()
        {
            const int s = 128;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
            var baseCol = new Color(0.71f, 0.68f, 0.59f);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                bool seam = (x % 32 == 0) || (y % 32 == 0);
                float grain = (((x * 73856093) ^ (y * 19349663)) & 15) / 15f * 0.042f - 0.021f;
                float wear = Mathf.Sin(x * 0.12f) * Mathf.Cos(y * 0.15f) * 0.015f;
                float shade = seam ? -0.10f : (grain + wear);
                tex.SetPixel(x, y, new Color(
                    Mathf.Clamp01(baseCol.r + shade),
                    Mathf.Clamp01(baseCol.g + shade),
                    Mathf.Clamp01(baseCol.b + shade)));
            }
            tex.Apply();
            return tex;
        }

        public static Texture2D CreateAsphaltTex()
        {
            const int s = 128;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float n = (((x * 2654435761u) ^ (y * 1597334677u)) & 31) / 31f * 0.05f - 0.025f;
                // Subtle tire wear tracks along lane centers
                float tire = (Mathf.Abs(y - 38) < 10 || Mathf.Abs(y - 90) < 10) ? -0.025f : 0f;
                float r = 0.24f + n + tire;
                float g = 0.26f + n + tire;
                float b = 0.28f + n + tire;
                tex.SetPixel(x, y, new Color(Mathf.Clamp01(r), Mathf.Clamp01(g), Mathf.Clamp01(b)));
            }
            tex.Apply();
            return tex;
        }

        public static Texture2D CreateWaterTex()
        {
            const int s = 128;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float u = x / (float)s * Mathf.PI * 2f;
                float v = y / (float)s * Mathf.PI * 2f;
                float w1 = Mathf.Sin(u * 2f + Mathf.Sin(v * 2f) * 0.7f);
                float w2 = Mathf.Cos(v * 2f - u * 1f);
                float crest = Mathf.Clamp01((w1 * 0.5f + w2 * 0.5f - 0.55f) * 1.4f);
                Color deep = new Color(0.11f, 0.52f, 0.64f);
                Color shallow = new Color(0.17f, 0.64f, 0.72f);
                Color foam = new Color(0.76f, 0.91f, 0.94f);
                Color c = Color.Lerp(deep, shallow, (w1 * 0.5f + 0.5f) * 0.55f);
                c = Color.Lerp(c, foam, crest * 0.14f);
                tex.SetPixel(x, y, c);
            }
            tex.Apply();
            return tex;
        }

        public static Texture2D CreateContainerTex(Color baseCol)
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float rib = Mathf.Sin(x / (float)s * Mathf.PI * 16f) * 0.08f;
                bool border = y < 4 || y >= s - 4 || x < 2 || x >= s - 2;
                float shade = border ? -0.10f : rib;
                tex.SetPixel(x, y, new Color(
                    Mathf.Clamp01(baseCol.r + shade),
                    Mathf.Clamp01(baseCol.g + shade),
                    Mathf.Clamp01(baseCol.b + shade)));
            }
            tex.Apply();
            return tex;
        }

        public static Texture2D CreateCrateTex()
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
            var wood = new Color(0.82f, 0.60f, 0.25f);
            var durian = new Color(0.95f, 0.78f, 0.22f);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                bool frame = x < 6 || x >= s - 6 || y < 6 || y >= s - 6;
                bool slat = (y % 16) < 3;
                Color c = frame ? wood * 0.78f : (slat ? wood * 0.65f : Color.Lerp(wood, durian, 0.52f));
                tex.SetPixel(x, y, c);
            }
            tex.Apply();
            return tex;
        }

        public static Texture2D CreateChevronTex(Color fg)
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var bg = new Color(0.06f, 0.24f, 0.19f, 0.72f);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float u = (x / (float)(s - 1)) * 2f - 1f;
                float v = y / (float)(s - 1);
                float dist = Mathf.Abs(v - (1f - Mathf.Abs(u) * 0.68f) + 0.14f);
                float dist2 = Mathf.Abs(v - (0.62f - Mathf.Abs(u) * 0.68f) + 0.14f);
                bool hit = (dist < 0.13f && v > 0.10f && v < 0.96f) || (dist2 < 0.11f && v > 0.02f && v < 0.64f);
                bool back = (dist < 0.22f && v > 0.04f && v < 0.98f) || (dist2 < 0.20f && v > 0.0f && v < 0.70f);
                tex.SetPixel(x, y, hit ? fg : (back ? bg : new Color(0f, 0f, 0f, 0f)));
            }
            tex.Apply();
            return tex;
        }

        public static Texture2D CreateRingTex(Color col)
        {
            const int s = 128;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            Vector2 c = new Vector2((s - 1) * 0.5f, (s - 1) * 0.5f);
            float maxR = s * 0.5f;
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), c) / maxR;
                float outer = Mathf.Clamp01(1f - Mathf.Abs(d - 0.84f) / 0.11f);
                float inner = Mathf.Clamp01(1f - Mathf.Abs(d - 0.62f) / 0.06f) * 0.55f;
                float a = Mathf.Clamp01(Mathf.Max(outer, inner));
                tex.SetPixel(x, y, new Color(col.r, col.g, col.b, a * col.a));
            }
            tex.Apply();
            return tex;
        }

        public static Texture2D CreateStripeBannerTex(Color c1, Color c2)
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                bool alt = (((x + y) / 10) % 2) == 0;
                tex.SetPixel(x, y, alt ? c1 : c2);
            }
            tex.Apply();
            return tex;
        }

        public static Texture2D CreateContactShadowTex()
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            Vector2 c = new Vector2((s - 1) * 0.5f, (s - 1) * 0.5f);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float nx = (x - c.x) / (s * 0.48f);
                float ny = (y - c.y) / (s * 0.48f);
                float d = Mathf.Sqrt(nx * nx + ny * ny);
                float a = Mathf.Clamp01(1f - d);
                a = a * a; // smooth radial falloff
                tex.SetPixel(x, y, new Color(0f, 0f, 0f, a));
            }
            tex.Apply();
            return tex;
        }

        public static Texture2D CreateSidewalkTex()
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
            var baseCol = new Color(0.80f, 0.77f, 0.71f);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                bool joint = (x % 16 == 0) || (y % 16 == 0);
                float g = (((x * 374761393) ^ (y * 668265263)) & 15) / 15f * 0.03f - 0.015f;
                float shade = joint ? -0.07f : g;
                tex.SetPixel(x, y, new Color(
                    Mathf.Clamp01(baseCol.r + shade),
                    Mathf.Clamp01(baseCol.g + shade),
                    Mathf.Clamp01(baseCol.b + shade)));
            }
            tex.Apply();
            return tex;
        }

        public static Texture2D CreateAwningTex(Color c1, Color c2)
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                bool stripe = ((x / 8) % 2) == 0;
                float hem = y < 6 ? -0.10f : 0f;
                Color c = stripe ? c1 : c2;
                tex.SetPixel(x, y, new Color(
                    Mathf.Clamp01(c.r + hem),
                    Mathf.Clamp01(c.g + hem),
                    Mathf.Clamp01(c.b + hem)));
            }
            tex.Apply();
            return tex;
        }
    }
}
