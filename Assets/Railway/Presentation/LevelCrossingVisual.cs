using UnityEngine;

namespace ModelRailway
{
    /// <summary>Represents Level Crossing Visual data and behavior.</summary>
    static class LevelCrossingVisual
    {
        /// <summary>Road Half for this level Crossing Visual.</summary>
        const float RoadHalf = .036f;

        /// <summary>Base for this level Crossing Visual.</summary>
        static readonly Color Base = new Color(.055f, .058f, .06f);

        /// <summary>Asphalt for this level Crossing Visual.</summary>
        static readonly Color Asphalt = new Color(.16f, .17f, .17f);

        /// <summary>Lens for this level Crossing Visual.</summary>
        static readonly Color Lens = new Color(.22f, .055f, .045f);

        /// <summary>Returns build from level Crossing Visual.</summary>
        /// <param name="parent">Transform value supplied as parent.</param>
        /// <param name="definition">Scenic Definition value supplied as definition.</param>
        /// <returns>The Build Transform[] returned by this operation.</returns>
        public static Transform[] Build(Transform parent, ScenicDefinition definition)
        {
            bool modern = definition.visualKind == "crossing-barriers";
            float width = (float)(definition.widthMm / 1000);
            float baseLength = (float)(definition.lengthMm / 1000) - .012f;
            float railOffset = definition.crossingTracks == 2 ? (float)(LevelCrossing.TrackSpacingMm / 2000) : 0;
            float gauge = (float)(RailwayCatalogue.Scale("oo").gaugeMm / 1000);
            float previous = -width / 2;
            for (int i = 0; i < definition.crossingTracks; i++)
            {
                float track = i == 0 ? -railOffset : railOffset;
                DeckSection(parent, previous, track - gauge / 2 - .0025f, baseLength);
                DeckSection(parent, track - gauge / 2 + .003f, track + gauge / 2 - .003f, baseLength);
                previous = track + gauge / 2 + .0025f;
            }
            DeckSection(parent, previous, width / 2, baseLength);
            var pivots = new Transform[modern ? 2 : 4];
            int index = 0;
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * (railOffset + .021f);
                if (modern)
                {
                    float z = -side * RoadHalf;
                    pivots[index++] = Barrier(parent, x, z, side);
                    WarningLights(parent, side * (railOffset + .028f), z - side * .006f, side);
                }
                else
                {
                    for (int edge = -1; edge <= 1; edge += 2)
                        pivots[index++] = Gate(parent, x, edge * RoadHalf, edge);
                }
            }
            return pivots;
        }

        /// <summary>Updates deck Section for level Crossing Visual.</summary>
        /// <param name="parent">Transform value supplied as parent.</param>
        /// <param name="start">Numeric start supplied to this operation.</param>
        /// <param name="end">End point of the segment or route.</param>
        /// <param name="baseLength">Numeric base Length supplied to this operation.</param>
        static void DeckSection(Transform parent, float start, float end, float baseLength)
        {
            float centre = (start + end) / 2,
                width = end - start;
            RailVisual.Shape(
                "Crossing base",
                parent,
                new Vector3(centre, .0018f, 0),
                new Vector3(width, .0036f, baseLength),
                Base,
                collider: true
            );
            RailVisual.Shape(
                "Two-lane road deck",
                parent,
                new Vector3(centre, .0038f, 0),
                new Vector3(width, .0006f, 2 * RoadHalf),
                Asphalt
            );
            for (float x = start + .005f; x + .004f < end; x += .018f)
                RailVisual.Shape(
                    "Road centre marking",
                    parent,
                    new Vector3(x, .0042f, 0),
                    new Vector3(.008f, .0003f, .0013f),
                    Palette.Paper
                );
        }

        /// <summary>Returns gate from level Crossing Visual.</summary>
        /// <param name="parent">Transform value supplied as parent.</param>
        /// <param name="x">Numeric x supplied to this operation.</param>
        /// <param name="z">Numeric z supplied to this operation.</param>
        /// <param name="edge">Edge index, count, or option used by this operation.</param>
        /// <returns>The Gate Transform returned by this operation.</returns>
        static Transform Gate(Transform parent, float x, float z, int edge)
        {
            RailVisual.Shape(
                "Gate post",
                parent,
                new Vector3(x, .007f, z),
                new Vector3(.003f, .014f, .003f),
                Palette.Paper,
                collider: true
            );
            var pivot = Pivot("Swing gate", parent, x, .007f, z);
            for (int bar = -1; bar <= 1; bar += 2)
                RailVisual.Shape(
                    "Gate crossbar",
                    pivot,
                    new Vector3(0, bar * .003f, -edge * RoadHalf / 2),
                    new Vector3(.0016f, .0015f, RoadHalf),
                    Palette.Paper,
                    collider: true
                );
            for (int i = 1; i <= 6; i++)
                RailVisual.Shape(
                    "Gate slat",
                    pivot,
                    new Vector3(0, 0, -edge * RoadHalf * i / 7),
                    new Vector3(.0015f, .006f, .0012f),
                    Palette.Paper
                );
            RailVisual.Shape(
                "Gate target",
                pivot,
                new Vector3(0, 0, -edge * RoadHalf * .65f),
                new Vector3(.0022f, .0045f, .0045f),
                Palette.Fault,
                PrimitiveType.Sphere
            );
            return pivot;
        }

        /// <summary>Returns barrier from level Crossing Visual.</summary>
        /// <param name="parent">Transform value supplied as parent.</param>
        /// <param name="x">Numeric x supplied to this operation.</param>
        /// <param name="z">Numeric z supplied to this operation.</param>
        /// <param name="side">Side index, count, or option used by this operation.</param>
        /// <returns>The Barrier Transform returned by this operation.</returns>
        static Transform Barrier(Transform parent, float x, float z, int side)
        {
            RailVisual.Shape(
                "Barrier motor",
                parent,
                new Vector3(x, .0035f, z),
                new Vector3(.005f, .007f, .005f),
                Palette.Off,
                collider: true
            );
            var pivot = Pivot("Lifting barrier", parent, x, .0045f, z);
            const int panels = 7;
            float length = RoadHalf / panels;
            for (int i = 0; i < panels; i++)
                RailVisual.Shape(
                    "Barrier panel",
                    pivot,
                    new Vector3(0, 0, side * length * (i + .5f)),
                    new Vector3(.002f, .002f, length),
                    i % 2 == 0 ? Palette.Fault : Palette.Paper,
                    collider: true
                );
            return pivot;
        }

        /// <summary>Updates warning Lights for level Crossing Visual.</summary>
        /// <param name="parent">Transform value supplied as parent.</param>
        /// <param name="x">Numeric x supplied to this operation.</param>
        /// <param name="z">Numeric z supplied to this operation.</param>
        /// <param name="side">Side index, count, or option used by this operation.</param>
        static void WarningLights(Transform parent, float x, float z, int side)
        {
            RailVisual.Shape(
                "Crossing light post",
                parent,
                new Vector3(x, .009f, z),
                new Vector3(.002f, .018f, .002f),
                Palette.Paper,
                collider: true
            );
            RailVisual.Shape(
                "Crossing light backboard",
                parent,
                new Vector3(x, .018f, z),
                new Vector3(.003f, .007f, .010f),
                Palette.Ink,
                collider: true
            );
            for (int lens = -1; lens <= 1; lens += 2)
                RailVisual.Shape(
                    "Unlit crossing lens",
                    parent,
                    new Vector3(x + side * .0018f, .019f, z + lens * .0025f),
                    new Vector3(.0012f, .0026f, .0026f),
                    Lens,
                    PrimitiveType.Sphere
                );
        }

        /// <summary>Returns pivot from level Crossing Visual.</summary>
        /// <param name="name">Text used as the name for this operation.</param>
        /// <param name="parent">Transform value supplied as parent.</param>
        /// <param name="x">Numeric x supplied to this operation.</param>
        /// <param name="y">Numeric y supplied to this operation.</param>
        /// <param name="z">Numeric z supplied to this operation.</param>
        /// <returns>The Pivot Transform returned by this operation.</returns>
        static Transform Pivot(string name, Transform parent, float x, float y, float z)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = new Vector3(x, y, z);
            return pivot;
        }

        /// <summary>Updates present for level Crossing Visual.</summary>
        /// <param name="pivots">Transform[] value supplied as pivots.</param>
        /// <param name="closed">Whether closed is enabled.</param>
        public static void Present(Transform[] pivots, bool closed)
        {
            for (int i = 0; i < pivots.Length; i++)
            {
                if (pivots.Length == 2)
                    pivots[i].localRotation = Quaternion.Euler(
                        closed ? 0
                            : i == 0 ? 82
                            : -82,
                        0,
                        0
                    );
                else
                    pivots[i].localRotation = Quaternion.Euler(0, closed ? 0 : 180, 0);
            }
        }
    }
}
