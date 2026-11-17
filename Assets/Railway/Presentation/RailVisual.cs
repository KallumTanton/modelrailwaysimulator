using System.Collections.Generic;
using UnityEngine;

namespace ModelRailway
{
    /// <summary>Represents Palette data and behavior.</summary>
    public static class Palette
    {
        /// <summary>Returns hex from palette.</summary>
        /// <param name="s">Distance from the authored route start, in millimetres.</param>
        /// <returns>The Hex Color returned by this operation.</returns>
        static Color Hex(string s)
        {
            ColorUtility.TryParseHtmlString(s, out var c);
            return c;
        }

        /// <summary>Workshop colours used by the presentation views.</summary>
        public static readonly Color Ink = Hex("#16262C"),
            Panel = Hex("#20343B"),
            Paper = Hex("#E9E4D8"),
            Muted = Hex("#A7BCBD"),
            Wood = Hex("#BA8756"),
            Sleeper = Hex("#513F34"),
            Rail = Hex("#BFCACC"),
            Floor = Hex("#737E7A"),
            Wall = Hex("#C6C5B5"),
            Green = Hex("#397361"),
            Accent = Hex("#E9B65C"),
            Positive = Hex("#F4A352"),
            Negative = Hex("#50BFD2"),
            Fault = Hex("#E76462"),
            Off = Hex("#658085");
    }

    /// <summary>Represents Rail Visual data and behavior.</summary>
    public static class RailVisual
    {
        /// <summary>Stores board Top and Rail Top for rail Visual.</summary>
        public const double BoardTop = 1.012,
            RailTop = 1.018;

        /// <summary>Garden Sky for this rail Visual.</summary>
        public static readonly Color GardenSky = new Color(0.62f, 0.75f, 0.78f);

        /// <summary>Materials for this rail Visual.</summary>
        static readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();

        /// <summary>Returns material from rail Visual.</summary>
        /// <param name="color">Color value supplied as color.</param>
        /// <returns>The Material Material returned by this operation.</returns>
        public static Material Material(Color color)
        {
            if (materials.TryGetValue(color, out var m) && m)
                return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                name = "Railway palette " + ColorUtility.ToHtmlStringRGB(color),
                color = color,
            };
            m.SetFloat("_Smoothness", 0.25f);
            materials[color] = m;
            return m;
        }

        /// <summary>Returns shape from rail Visual.</summary>
        /// <param name="name">Text used as the name for this operation.</param>
        /// <param name="parent">Transform value supplied as parent.</param>
        /// <param name="at">Vector3 value supplied as at.</param>
        /// <param name="size">Vector3 value supplied as size.</param>
        /// <param name="color">Color value supplied as color.</param>
        /// <param name="type">Primitive Type value supplied as type.</param>
        /// <param name="collider">Whether collider is enabled.</param>
        /// <returns>The Shape Game Object returned by this operation.</returns>
        public static GameObject Shape(
            string name,
            Transform parent,
            Vector3 at,
            Vector3 size,
            Color color,
            PrimitiveType type = PrimitiveType.Cube,
            bool collider = false
        )
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = Material(color);
            var c = go.GetComponent<Collider>();
            if (!collider && c)
            {
                if (Application.isPlaying)
                    Object.Destroy(c);
                else
                    Object.DestroyImmediate(c);
            }
            return go;
        }

        /// <summary>Returns segment from rail Visual.</summary>
        /// <param name="name">Text used as the name for this operation.</param>
        /// <param name="parent">Transform value supplied as parent.</param>
        /// <param name="a">Vector3 value supplied as a.</param>
        /// <param name="b">Vector3 value supplied as b.</param>
        /// <param name="width">Numeric width supplied to this operation.</param>
        /// <param name="height">Output height of the terrain or rail surface, in millimetres.</param>
        /// <param name="color">Color value supplied as color.</param>
        /// <param name="collider">Whether collider is enabled.</param>
        /// <returns>The Segment Game Object returned by this operation.</returns>
        public static GameObject Segment(
            string name,
            Transform parent,
            Vector3 a,
            Vector3 b,
            float width,
            float height,
            Color color,
            bool collider = false
        )
        {
            var go = Shape(
                name,
                parent,
                (a + b) / 2,
                new Vector3(width, height, Vector3.Distance(a, b)),
                color,
                collider: collider
            );
            go.transform.localRotation = Quaternion.LookRotation(b - a);
            return go;
        }

        /// <summary>Updates tint for rail Visual.</summary>
        /// <param name="go">Game Object value supplied as go.</param>
        /// <param name="color">Color value supplied as color.</param>
        public static void Tint(GameObject go, Color color)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>())
                r.sharedMaterial = Material(color);
        }

        /// <summary>Updates room for rail Visual.</summary>
        /// <param name="parent">Transform value supplied as parent.</param>
        /// <param name="room">Room Definition value supplied as room.</param>
        public static void Room(Transform parent, RoomDefinition room = null)
        {
            room ??= RoomDefinition.Garage;
            if (room == RoomDefinition.Attic)
                Attic(parent, room);
            else if (room == RoomDefinition.Garden)
                Garden(parent, room);
            else
                Garage(parent);
        }

        /// <summary>Updates garage for rail Visual.</summary>
        /// <param name="parent">Transform value supplied as parent.</param>
        static void Garage(Transform parent)
        {
            Shape("Garage floor · 5 x 6 m", parent, new Vector3(0, -0.06f, 0), new Vector3(5, 0.12f, 6), Palette.Floor);
            Shape("Back wall", parent, new Vector3(0, 1.4f, 3), new Vector3(5, 2.8f, 0.12f), Palette.Wall);
            Shape("Side wall", parent, new Vector3(-2.5f, 1.4f, 0), new Vector3(0.12f, 2.8f, 6), Palette.Wall);
            Shape("Wall trim", parent, new Vector3(0, 0.07f, 2.91f), new Vector3(5, 0.14f, 0.05f), Palette.Ink);
            Shape("Side trim", parent, new Vector3(-2.41f, 0.07f, 0), new Vector3(0.05f, 0.14f, 6), Palette.Ink);
            Shape("Garage door", parent, new Vector3(0, 1.15f, 2.92f), new Vector3(2.8f, 2.3f, 0.05f), Palette.Off);
            for (int i = 1; i < 8; i++)
                Shape(
                    "Door seam",
                    parent,
                    new Vector3(0, i * 0.28f, 2.885f),
                    new Vector3(2.8f, 0.012f, 0.008f),
                    Palette.Ink
                );
            Shape("Door handle", parent, new Vector3(0, 0.7f, 2.84f), new Vector3(0.24f, 0.03f, 0.04f), Palette.Accent);
            Shape(
                "Window frame",
                parent,
                new Vector3(-2.42f, 1.9f, 0.6f),
                new Vector3(0.04f, 0.85f, 1.4f),
                Palette.Ink
            );
            Shape(
                "Window sky",
                parent,
                new Vector3(-2.39f, 1.9f, 0.6f),
                new Vector3(0.02f, 0.72f, 1.25f),
                Palette.Negative
            );
            Shape(
                "Window mullion",
                parent,
                new Vector3(-2.36f, 1.9f, 0.6f),
                new Vector3(0.02f, 0.72f, 0.04f),
                Palette.Paper
            );
            Shape(
                "Tool cabinet",
                parent,
                new Vector3(-2.05f, 0.48f, -1.8f),
                new Vector3(0.65f, 0.96f, 1.15f),
                Palette.Green
            );
            for (int i = 0; i < 4; i++)
                Shape(
                    "Drawer pull",
                    parent,
                    new Vector3(-1.7f, 0.22f + i * 0.20f, -1.8f),
                    new Vector3(0.04f, 0.025f, 0.5f),
                    Palette.Accent
                );
            Shape(
                "Workshop lamp",
                parent,
                new Vector3(-2.1f, 2.5f, -1),
                new Vector3(0.5f, 0.06f, 0.14f),
                Palette.Paper
            );
        }

        /// <summary>Updates attic for rail Visual.</summary>
        /// <param name="parent">Transform value supplied as parent.</param>
        /// <param name="room">Room Definition value supplied as room.</param>
        static void Attic(Transform parent, RoomDefinition room)
        {
            float width = (float)(room.WidthMm / 1000),
                depth = (float)(room.DepthMm / 1000);
            float halfWidth = width / 2,
                halfDepth = depth / 2;
            Shape("Attic floor", parent, new Vector3(0, -0.06f, 0), new Vector3(width, 0.12f, depth), Palette.Wood);
            Shape(
                "Knee wall",
                parent,
                new Vector3(-halfWidth, 0.56f, 0),
                new Vector3(0.1f, 1.12f, depth),
                Palette.Wall
            );
            Shape(
                "Gable base",
                parent,
                new Vector3(0, 0.56f, halfDepth),
                new Vector3(width, 1.12f, 0.1f),
                Palette.Wall
            );
            Vector3 left = new Vector3(-halfWidth, 1.12f, halfDepth);
            Vector3 ridge = new Vector3(0, 2.65f, halfDepth);
            Vector3 right = new Vector3(halfWidth, 1.12f, halfDepth);
            Segment("Left gable rafter", parent, left, ridge, 0.15f, 0.14f, Palette.Sleeper);
            Segment("Right gable rafter", parent, ridge, right, 0.15f, 0.14f, Palette.Sleeper);
            Segment("Roof ridge", parent, ridge, new Vector3(0, 2.65f, 0.8f), 0.14f, 0.14f, Palette.Sleeper);
            Shape(
                "Attic window frame",
                parent,
                new Vector3(0, 1.53f, halfDepth - 0.02f),
                new Vector3(0.68f, 0.69f, 0.12f),
                Palette.Sleeper
            );
            Shape(
                "Attic window",
                parent,
                new Vector3(0, 1.53f, halfDepth - 0.09f),
                new Vector3(0.57f, 0.58f, 0.02f),
                GardenSky
            );
        }

        /// <summary>Updates garden for rail Visual.</summary>
        /// <param name="parent">Transform value supplied as parent.</param>
        /// <param name="room">Room Definition value supplied as room.</param>
        static void Garden(Transform parent, RoomDefinition room)
        {
            float width = (float)(room.WidthMm / 1000),
                depth = (float)(room.DepthMm / 1000);
            float halfWidth = width / 2,
                halfDepth = depth / 2;
            var lawn = new Color(0.34f, 0.49f, 0.27f);
            Shape("Garden lawn", parent, new Vector3(0, -0.08f, 0), new Vector3(width, 0.16f, depth), lawn);
            for (int rail = 0; rail < 3; rail++)
            {
                float height = 0.23f + rail * 0.29f;
                Shape(
                    "Back fence rail",
                    parent,
                    new Vector3(0, height, halfDepth),
                    new Vector3(width, 0.14f, 0.08f),
                    Palette.Wood
                );
                Shape(
                    "Side fence rail",
                    parent,
                    new Vector3(-halfWidth, height, 0),
                    new Vector3(0.08f, 0.14f, depth),
                    Palette.Wood
                );
            }
            for (int post = 0; post <= 8; post++)
            {
                Shape(
                    "Back fence post",
                    parent,
                    new Vector3(-halfWidth + width * post / 8, 0.47f, halfDepth),
                    new Vector3(0.11f, 0.94f, 0.11f),
                    Palette.Sleeper
                );
                if (post < 8)
                    Shape(
                        "Side fence post",
                        parent,
                        new Vector3(-halfWidth, 0.47f, -halfDepth + depth * post / 8),
                        new Vector3(0.11f, 0.94f, 0.11f),
                        Palette.Sleeper
                    );
            }
        }

        /// <summary>Updates board for rail Visual.</summary>
        /// <param name="parent">Transform value supplied as parent.</param>
        /// <param name="layout">Layout model to use.</param>
        public static void Board(Transform parent, LayoutModel layout)
        {
            float w = (float)(layout.widthMm / 1000),
                d = (float)(layout.depthMm / 1000);
            Shape(
                "12 mm hardwood baseboard",
                parent,
                new Vector3(0, 1.006f, 0),
                new Vector3(w, 0.012f, d),
                Palette.Wood,
                collider: true
            );
            for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
                Shape(
                    "1000 mm corner leg",
                    parent,
                    new Vector3(x * (w / 2 - 0.025f), 0.5f, z * (d / 2 - 0.025f)),
                    new Vector3(0.05f, 1, 0.05f),
                    Palette.Sleeper
                );
        }
    }
}
