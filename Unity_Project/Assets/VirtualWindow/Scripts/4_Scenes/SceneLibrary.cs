using UnityEngine;

namespace VirtualWindow
{
    public enum SceneId { DepthRoom, FloatingTargets, OutdoorView }

    /// <summary>
    /// Builds the three demonstration scenes from code. All sizes are real metres and depend on
    /// the physical screen size, because the room must start exactly at the screen's edges.
    /// z = 0 is the glass, z > 0 is behind it, z &lt; 0 comes out towards the viewer.
    /// </summary>
    public class SceneLibrary : MonoBehaviour
    {
        public SceneId Current { get; private set; }
        Transform root;
        float w, h;     // window size in metres

        public static string Title(SceneId id) => id == SceneId.DepthRoom ? "Depth Room"
            : id == SceneId.FloatingTargets ? "Floating Targets" : "Outdoor View";

        public void Build(SceneId id, Vector2 window, Camera cam)
        {
            if (root != null) { root.gameObject.SetActive(false); Destroy(root.gameObject); }
            root = new GameObject("Scene - " + Title(id)).transform;
            root.SetParent(transform, false);
            Current = id;
            w = window.x;
            h = window.y;
            RenderSettings.fog = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            QualitySettings.shadowDistance = id == SceneId.OutdoorView ? 30f : 3f;

            if (id == SceneId.DepthRoom) BuildDepthRoom();
            else if (id == SceneId.FloatingTargets) BuildTargets();
            else BuildOutdoor();
            BuildFrame();
        }

        // ---------- Scene 1: a box room with objects at five different depths ----------
        void BuildDepthRoom()
        {
            const float depth = 0.70f;
            Ambient(0.42f, 0.45f, 0.55f);
            Sun(new Vector3(48, -28, 0), new Color(1f, 0.95f, 0.85f), 0.9f);
            Material wall = MaterialFactory.Grid(new Color(0.16f, 0.2f, 0.32f), new Color(0.35f, 0.75f, 1f), h / 5f, 1.0f, 0.25f);
            Box(depth, wall);

            float floor = -h / 2f;
            Pedestal(-w * 0.30f, 0.10f, h * 0.22f);
            Shape(PrimitiveType.Sphere, new Vector3(-w * 0.30f, floor + h * 0.22f + 0.020f, 0.10f), 0.040f, new Color(0.95f, 0.3f, 0.25f));
            Pedestal(w * 0.27f, 0.24f, h * 0.34f);
            GameObject cube = Shape(PrimitiveType.Cube, new Vector3(w * 0.27f, floor + h * 0.34f + 0.030f, 0.24f), 0.036f, new Color(1f, 0.75f, 0.2f));
            Animate(cube, new Vector3(0, 35, 0), Vector3.zero);
            Pedestal(-w * 0.12f, 0.42f, h * 0.45f);
            GameObject cone = MeshObject("Cone", MeshFactory.Cone(0.026f, 0.055f), new Vector3(-w * 0.12f, floor + h * 0.45f, 0.42f), MaterialFactory.Lit(new Color(0.35f, 0.85f, 0.45f)));
            Animate(cone, new Vector3(0, 20, 0), Vector3.zero);
            Shape(PrimitiveType.Sphere, new Vector3(w * 0.12f, h * 0.18f, 0.60f), 0.06f, new Color(0.7f, 0.45f, 1f));

            // This ring floats 7 cm in FRONT of the glass: it seems to leave the screen.
            GameObject ring = MeshObject("Ring in front of screen", MeshFactory.Torus(0.022f, 0.006f), new Vector3(0.015f, -h * 0.05f, -0.07f), MaterialFactory.Lit(new Color(1f, 0.55f, 0.15f), 0.75f, 0.3f));
            Animate(ring, new Vector3(0, 60, 0), new Vector3(0, 0.004f, 0));
        }

        // ---------- Scene 2: bullseye targets, idea from Johnny Chung Lee's 2007 demo ----------
        void BuildTargets()
        {
            Ambient(0.8f, 0.8f, 0.8f);
            Material wall = MaterialFactory.Grid(new Color(0.01f, 0.012f, 0.02f), new Color(0.2f, 0.9f, 0.6f), h / 4f, 1.4f, 0.45f);
            Box(1.2f, wall);
            Texture2D rings = MaterialFactory.Bullseye();
            // x and y are fractions of the window size, z is the distance behind (+) or in front (-) in metres.
            Vector3[] spots =
            {
                new Vector3(0.05f, 0.10f, -0.12f), new Vector3(-0.20f, -0.18f, -0.05f), new Vector3(0.28f, -0.22f, 0.04f),
                new Vector3(-0.33f, 0.25f, 0.14f), new Vector3(0.36f, 0.28f, 0.28f), new Vector3(0.02f, -0.30f, 0.42f),
                new Vector3(-0.28f, -0.05f, 0.60f), new Vector3(0.20f, 0.05f, 0.80f), new Vector3(-0.05f, 0.30f, 1.00f),
            };
            foreach (Vector3 s in spots)
            {
                Vector3 p = new Vector3(s.x * w, s.y * h, s.z);
                float size = 0.034f;
                GameObject disc = MeshObject("Target", Disc(), p, MaterialFactory.Unlit(Color.Lerp(Color.white, Color.gray, s.z * 0.6f), rings));
                disc.transform.localScale = Vector3.one * size;
                // A thin rod joins every target to the back wall, showing how far forward it is.
                GameObject rod = Shape(PrimitiveType.Cylinder, new Vector3(p.x, p.y, (p.z + 1.2f) / 2f + 0.001f), 1f, new Color(0.45f, 0.5f, 0.55f));
                rod.transform.localRotation = Quaternion.Euler(90, 0, 0);
                rod.transform.localScale = new Vector3(0.0016f, (1.2f - p.z) / 2f, 0.0016f);
            }
        }

        // ---------- Scene 3: a real window onto a landscape, from 5 cm to 90 m away ----------
        void BuildOutdoor()
        {
            Ambient(0.40f, 0.45f, 0.54f);
            Sun(new Vector3(38, 35, 0), new Color(1f, 0.93f, 0.78f), 0.72f);
            Color horizon = new Color(0.80f, 0.89f, 0.96f);
            GameObject sky = Quad("Sky", new Vector3(0, 30, 120), new Vector2(400, 90), MaterialFactory.Unlit(Color.white, MaterialFactory.Gradient(horizon, new Color(0.25f, 0.5f, 0.85f))));
            sky.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            const float ground = -1.3f;     // the viewer looks out from about sitting height
            GameObject grass = Quad("Grass", new Vector3(0, ground, 60), new Vector2(400, 130), MaterialFactory.Lit(new Color(0.36f, 0.58f, 0.28f), 0f));
            grass.transform.localRotation = Quaternion.Euler(90, 0, 0);
            GameObject path = Quad("Path", new Vector3(0.6f, ground + 0.01f, 20), new Vector2(1.1f, 40), MaterialFactory.Lit(new Color(0.74f, 0.66f, 0.52f), 0f));
            path.transform.localRotation = Quaternion.Euler(90, 0, 0);

            // A fixed seed makes the "random" garden identical on every run, so results can be repeated.
            var random = new System.Random(7);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            for (int i = 0; i < 26; i++)
            {
                float z = R(3.5f, 38f);
                float side = i % 2 == 0 ? -1 : 1;
                Tree(new Vector3(side * R(0.9f, 2f + z * 0.55f) + 0.6f, ground, z), R(1.3f, 2.6f), R(0.8f, 1.1f));
            }
            House(new Vector3(-2.6f, ground, 9f), 1.9f, new Color(0.93f, 0.86f, 0.74f), new Color(0.72f, 0.27f, 0.2f));
            House(new Vector3(4.6f, ground, 15f), 2.3f, new Color(0.78f, 0.86f, 0.93f), new Color(0.3f, 0.36f, 0.5f));
            House(new Vector3(-6.5f, ground, 24f), 2.6f, new Color(0.95f, 0.78f, 0.6f), new Color(0.5f, 0.3f, 0.22f));
            for (int i = 0; i < 9; i++)
            {
                float height = R(7f, 15f);
                Color c = Color.Lerp(new Color(0.42f, 0.53f, 0.62f), horizon, 0.25f + 0.05f * (i % 4));   // far = paler
                MeshObject("Mountain", MeshFactory.Cone(height * 1.7f, height, 7), new Vector3(-64 + i * 16 + R(-4, 4), ground, R(72, 95)), MaterialFactory.Lit(c, 0f));
            }

            // Close objects on the window sill give the strongest parallax.
            float sill = -h / 2f;
            GameObject board = Shape(PrimitiveType.Cube, new Vector3(0, sill + 0.003f, 0.06f), 1f, new Color(0.85f, 0.83f, 0.78f));
            board.transform.localScale = new Vector3(w * 1.4f, 0.006f, 0.12f);
            Pot(new Vector3(-w * 0.32f, sill + 0.006f, 0.06f));
            Shape(PrimitiveType.Sphere, new Vector3(w * 0.33f, sill + 0.006f + 0.016f, 0.05f), 0.032f, new Color(0.92f, 0.35f, 0.25f));
        }

        // ---------- Building blocks ----------
        void Box(float depth, Material m)
        {
            Quad("Back wall", new Vector3(0, 0, depth), new Vector2(w, h), m);
            Quad("Floor", new Vector3(0, -h / 2, depth / 2), new Vector2(w, depth), m).transform.localRotation = Quaternion.Euler(90, 0, 0);
            Quad("Ceiling", new Vector3(0, h / 2, depth / 2), new Vector2(w, depth), m).transform.localRotation = Quaternion.Euler(-90, 0, 0);
            Quad("Left wall", new Vector3(-w / 2, 0, depth / 2), new Vector2(depth, h), m).transform.localRotation = Quaternion.Euler(0, -90, 0);
            Quad("Right wall", new Vector3(w / 2, 0, depth / 2), new Vector2(depth, h), m).transform.localRotation = Quaternion.Euler(0, 90, 0);
            // Walls must not block the sun lamp, otherwise the closed room would be black.
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>A thin frame exactly on the glass. It must never move, whatever the viewer does.</summary>
        void BuildFrame()
        {
            const float t = 0.003f;
            Material m = MaterialFactory.Unlit(new Color(0.05f, 0.05f, 0.06f));
            Quad("Frame top", new Vector3(0, h / 2 - t / 2, 0), new Vector2(w, t), m);
            Quad("Frame bottom", new Vector3(0, -h / 2 + t / 2, 0), new Vector2(w, t), m);
            Quad("Frame left", new Vector3(-w / 2 + t / 2, 0, 0), new Vector2(t, h), m);
            Quad("Frame right", new Vector3(w / 2 - t / 2, 0, 0), new Vector2(t, h), m);
        }

        void Pedestal(float x, float z, float height)
        {
            GameObject p = Shape(PrimitiveType.Cube, new Vector3(x, -h / 2 + height / 2, z), 1f, new Color(0.78f, 0.8f, 0.86f));
            p.transform.localScale = new Vector3(0.045f, height, 0.045f);
        }

        void Tree(Vector3 foot, float height, float tint)
        {
            GameObject trunk = Shape(PrimitiveType.Cylinder, foot + Vector3.up * height * 0.15f, 1f, new Color(0.42f, 0.3f, 0.2f));
            trunk.transform.localScale = new Vector3(height * 0.08f, height * 0.15f, height * 0.08f);
            Material leaves = MaterialFactory.Lit(new Color(0.18f * tint, 0.46f * tint, 0.22f * tint), 0f);
            for (int i = 0; i < 3; i++)
                MeshObject("Leaves", MeshFactory.Cone(height * (0.30f - i * 0.07f), height * 0.38f, 10), foot + Vector3.up * height * (0.25f + i * 0.2f), leaves);
        }

        void House(Vector3 foot, float size, Color wall, Color roof)
        {
            GameObject body = Shape(PrimitiveType.Cube, foot + Vector3.up * size * 0.35f, 1f, wall);
            body.transform.localScale = new Vector3(size, size * 0.7f, size);
            MeshObject("Roof", MeshFactory.Cone(size * 0.80f, size * 0.45f, 4), foot + Vector3.up * size * 0.7f, MaterialFactory.Lit(roof, 0f));
            Material dark = MaterialFactory.Lit(new Color(0.22f, 0.28f, 0.36f), 0.7f);
            Quad("Door", foot + new Vector3(0, size * 0.2f, -size * 0.505f), new Vector2(size * 0.2f, size * 0.4f), dark);
            Quad("Window", foot + new Vector3(-size * 0.3f, size * 0.42f, -size * 0.505f), new Vector2(size * 0.18f, size * 0.18f), dark);
            Quad("Window", foot + new Vector3(size * 0.3f, size * 0.42f, -size * 0.505f), new Vector2(size * 0.18f, size * 0.18f), dark);
        }

        void Pot(Vector3 foot)
        {
            GameObject pot = Shape(PrimitiveType.Cylinder, foot + Vector3.up * 0.014f, 1f, new Color(0.8f, 0.42f, 0.26f));
            pot.transform.localScale = new Vector3(0.034f, 0.014f, 0.034f);
            for (int i = 0; i < 7; i++)
            {
                GameObject leaf = MeshObject("Leaf", MeshFactory.Cone(0.0045f, 0.05f, 6), foot + Vector3.up * 0.026f, MaterialFactory.Lit(new Color(0.25f, 0.65f, 0.3f), 0.2f));
                leaf.transform.localRotation = Quaternion.Euler(0, i * 51f, i == 0 ? 0 : 32f);
            }
        }

        GameObject Shape(PrimitiveType type, Vector3 position, float size, Color colour)
        {
            GameObject o = GameObject.CreatePrimitive(type);
            Destroy(o.GetComponent<Collider>());      // nothing collides here, so save the work
            o.transform.SetParent(root, false);
            o.transform.localPosition = position;
            o.transform.localScale = Vector3.one * size;
            o.GetComponent<Renderer>().sharedMaterial = MaterialFactory.Lit(colour);
            return o;
        }

        GameObject Quad(string name, Vector3 position, Vector2 size, Material m)
        {
            GameObject o = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(o.GetComponent<Collider>());
            o.name = name;
            o.transform.SetParent(root, false);
            o.transform.localPosition = position;
            o.transform.localScale = new Vector3(size.x, size.y, 1);
            o.GetComponent<Renderer>().sharedMaterial = m;
            return o;
        }

        GameObject MeshObject(string name, Mesh mesh, Vector3 position, Material m)
        {
            var o = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            o.transform.SetParent(root, false);
            o.transform.localPosition = position;
            o.GetComponent<MeshFilter>().sharedMesh = mesh;
            o.GetComponent<MeshRenderer>().sharedMaterial = m;
            return o;
        }

        static Mesh disc;
        /// <summary>A flat circle (diameter 1) facing the viewer, with picture coordinates for the rings.</summary>
        static Mesh Disc()
        {
            if (disc != null) return disc;
            const int n = 48;
            var v = new Vector3[n + 1];
            var uv = new Vector2[n + 1];
            var tri = new int[n * 3];
            uv[0] = Vector2.one * 0.5f;
            for (int i = 0; i < n; i++)
            {
                float a = -i * 2 * Mathf.PI / n;
                v[i + 1] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * 0.5f;
                uv[i + 1] = uv[0] + (Vector2)v[i + 1] * 0.99f;
                tri[i * 3] = 0; tri[i * 3 + 1] = i + 1; tri[i * 3 + 2] = (i + 1) % n + 1;
            }
            disc = new Mesh { vertices = v, uv = uv, triangles = tri };
            disc.RecalculateNormals();
            disc.RecalculateBounds();
            return disc;
        }

        static void Animate(GameObject o, Vector3 spin, Vector3 distance)
        {
            var a = o.AddComponent<DepthAnimator>();
            a.spinDegreesPerSecond = spin;
            a.floatDistance = distance;
        }

        void Sun(Vector3 angles, Color colour, float intensity)
        {
            var o = new GameObject("Sun", typeof(Light));
            o.transform.SetParent(root, false);
            o.transform.localRotation = Quaternion.Euler(angles);
            Light l = o.GetComponent<Light>();
            l.type = LightType.Directional;
            l.color = colour;
            l.intensity = intensity;
            l.shadows = LightShadows.Soft;
            l.shadowStrength = 0.65f;
            l.shadowBias = 0.01f;
            l.shadowNormalBias = 0.1f;
        }

        static void Ambient(float r, float g, float b)
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(r, g, b);
        }
    }
}
