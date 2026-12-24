using UnityEngine;

namespace VirtualWindow
{
    /// <summary>
    /// Makes materials and simple textures from code, so no downloaded art is needed.
    /// The templates live in a Resources folder so that Unity includes their shaders in a build.
    /// </summary>
    public static class MaterialFactory
    {
        static Material Copy(string name) => new Material(Resources.Load<Material>(name));

        public static Material Lit(Color c, float smoothness = 0.4f, float metallic = 0f)
        {
            Material m = Copy("VW_Lit");
            m.color = c;
            m.SetFloat("_Glossiness", smoothness);
            m.SetFloat("_Metallic", metallic);
            return m;
        }

        public static Material Unlit(Color c, Texture tex = null)
        {
            Material m = Copy("VW_Unlit");
            m.color = c;
            if (tex != null) m.mainTexture = tex;
            return m;
        }

        public static Material Grid(Color wall, Color line, float cell, float fadeDepth, float glow)
        {
            Material m = Copy("VW_Grid");
            m.color = wall;
            m.SetColor("_LineColor", line);
            m.SetFloat("_Cell", cell);
            m.SetFloat("_FadeDepth", fadeDepth);
            m.SetFloat("_Glow", glow);
            return m;
        }

        /// <summary>Red and white rings. Colour depends only on the distance from the centre.</summary>
        public static Texture2D Bullseye(int size = 256, int rings = 5)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float r = new Vector2(x - size / 2f + 0.5f, y - size / 2f + 0.5f).magnitude / (size / 2f);
                    bool red = Mathf.FloorToInt(r * rings) % 2 == 0;
                    px[y * size + x] = red ? new Color(0.85f, 0.08f, 0.1f) : Color.white;
                }
            t.SetPixels(px);
            t.Apply();
            t.wrapMode = TextureWrapMode.Clamp;
            return t;
        }

        /// <summary>A smooth vertical colour change, used as the sky.</summary>
        public static Texture2D Gradient(Color bottom, Color top)
        {
            var t = new Texture2D(1, 128, TextureFormat.RGBA32, false);
            for (int y = 0; y < 128; y++) t.SetPixel(0, y, Color.Lerp(bottom, top, y / 127f));
            t.Apply();
            t.wrapMode = TextureWrapMode.Clamp;
            return t;
        }
    }
}
