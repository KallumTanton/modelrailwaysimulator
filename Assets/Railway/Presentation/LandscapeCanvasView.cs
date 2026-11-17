using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace ModelRailway
{
    /// <summary>Renders the Landscape Canvas model in Unity.</summary>
    public sealed class LandscapeCanvasView : MonoBehaviour
    {
        /// <summary>Tile in millimetres.</summary>
        const double TileMm = 32;

        /// <summary>Tiles for this landscape Canvas View.</summary>
        readonly Dictionary<(int x, int z), MeshFilter> tiles = new();

        /// <summary>Stroke Tiles for this landscape Canvas View.</summary>
        readonly HashSet<(int x, int z)> strokeTiles = new();

        /// <summary>Floor for this landscape Canvas View.</summary>
        MeshFilter floor;

        /// <summary>Tint for this landscape Canvas View.</summary>
        Color tint;

        /// <summary>Gets or sets model for landscape Canvas View.</summary>
        /// <value>Model for landscape Canvas View.</value>
        public LandscapeCanvas Model { get; private set; }

        /// <summary>Updates show for landscape Canvas View.</summary>
        /// <param name="canvas">Landscape Canvas value supplied as canvas.</param>
        /// <param name="color">Color value supplied as color.</param>
        public void Show(LandscapeCanvas canvas, Color color)
        {
            bool sameGeometry = canvas.SharesGeometry(Model);
            Model = canvas;
            var offset = canvas.Center - canvas.GridCenter;
            transform.localPosition = new TrackPoint3(offset.x, 0, offset.z).Render(0);
            if (sameGeometry)
            {
                if (tint == color)
                    return;
                tint = color;
                var material = RailVisual.Material(color);
                floor.GetComponent<MeshRenderer>().sharedMaterial = material;
                foreach (var tile in tiles.Values)
                    tile.GetComponent<MeshRenderer>().sharedMaterial = material;
                return;
            }
            tint = color;
            if (!floor)
                floor = CreateMesh("Canvas base");
            Build(floor.sharedMesh, canvas.GridLeft, canvas.GridNear, canvas.GridRight, canvas.GridFar, 0, true);
            floor.GetComponent<MeshRenderer>().sharedMaterial = RailVisual.Material(tint);
            var needed = new HashSet<(int x, int z)>();
            AddSamples(canvas.Coarse.Keys, LandscapeCanvas.CoarseStep);
            AddSamples(canvas.Fine.Keys, LandscapeCanvas.FineStep);
            foreach (var key in tiles.Keys.ToArray())
                if (!needed.Contains(key))
                    Remove(key);
            foreach (var key in needed)
                UpdateTile(key);

            void AddSamples(IEnumerable<(int x, int z)> samples, double step)
            {
                foreach (var p in samples)
                {
                    int x0 = Tile(p.x * step - step),
                        x1 = Tile(p.x * step + step);
                    int z0 = Tile(p.z * step - step),
                        z1 = Tile(p.z * step + step);
                    for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++)
                        needed.Add((x, z));
                }
            }
        }

        /// <summary>Begins brush.</summary>
        /// <param name="preview">Landscape Canvas value supplied as preview.</param>
        public void BeginBrush(LandscapeCanvas preview)
        {
            Model = preview;
            strokeTiles.Clear();
        }

        /// <summary>Updates finish Brush for landscape Canvas View.</summary>
        /// <param name="canvas">Landscape Canvas value supplied as canvas.</param>
        /// <param name="restore">Whether restore is enabled.</param>
        public void FinishBrush(LandscapeCanvas canvas, bool restore)
        {
            Model = canvas;
            if (restore)
                foreach (var tile in strokeTiles)
                    UpdateTile(tile);
            strokeTiles.Clear();
        }

        /// <summary>Updates brush.</summary>
        /// <param name="points">Collection of millimetre Point values processed by this operation.</param>
        /// <param name="radius">Numeric radius supplied to this operation.</param>
        public void UpdateBrush(IEnumerable<MmPoint> points, double radius)
        {
            var dirty = new HashSet<(int x, int z)>();
            foreach (var boardPoint in points)
            {
                var point = Model.ToGrid(boardPoint);
                int x0 = Tile(point.x - radius - LandscapeCanvas.CoarseStep);
                int z0 = Tile(point.z - radius - LandscapeCanvas.CoarseStep);
                int x1 = Tile(point.x + radius + LandscapeCanvas.CoarseStep);
                int z1 = Tile(point.z + radius + LandscapeCanvas.CoarseStep);
                for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                    dirty.Add((x, z));
            }
            strokeTiles.UnionWith(dirty);
            foreach (var tile in dirty)
                UpdateTile(tile);
        }

        /// <summary>Returns tile from landscape Canvas View.</summary>
        /// <param name="position">Numeric position supplied to this operation.</param>
        /// <returns>The tile index or integer result.</returns>
        static int Tile(double position) => (int)Math.Floor(position / TileMm);

        /// <summary>Updates tile.</summary>
        /// <param name="key">(int x, int z) value supplied as key.</param>
        void UpdateTile((int x, int z) key)
        {
            double left = Math.Max(key.x * TileMm, Model.GridLeft);
            double near = Math.Max(key.z * TileMm, Model.GridNear);
            double right = Math.Min((key.x + 1) * TileMm, Model.GridRight);
            double far = Math.Min((key.z + 1) * TileMm, Model.GridFar);
            if (right <= left || far <= near)
            {
                Remove(key);
                return;
            }
            double step = Model.GridHasDetail(left, near, right, far)
                ? LandscapeCanvas.FineStep
                : LandscapeCanvas.CoarseStep;
            if (!tiles.TryGetValue(key, out var tile))
                tiles.Add(key, tile = CreateMesh("Terrain tile"));
            tile.GetComponent<MeshRenderer>().sharedMaterial = RailVisual.Material(tint);
            Build(tile.sharedMesh, left, near, right, far, step, false);
        }

        /// <summary>Creates mesh.</summary>
        /// <param name="label">Text used as the label for this operation.</param>
        /// <returns>The Create Mesh Mesh Filter returned by this operation.</returns>
        MeshFilter CreateMesh(string label)
        {
            var child = new GameObject(label);
            child.transform.SetParent(transform, false);
            var filter = child.AddComponent<MeshFilter>();
            filter.sharedMesh = new Mesh { name = label, indexFormat = IndexFormat.UInt32 };
            filter.sharedMesh.MarkDynamic();
            child.AddComponent<MeshRenderer>();
            return filter;
        }

        /// <summary>Returns axis from landscape Canvas View.</summary>
        /// <param name="start">Numeric start supplied to this operation.</param>
        /// <param name="end">End point of the segment or route.</param>
        /// <param name="step">Spacing between terrain sample locations, in millimetres.</param>
        /// <returns>The Axis double[] returned by this operation.</returns>
        static double[] Axis(double start, double end, double step)
        {
            if (step == 0)
                return new[] { start, end };
            var points = new List<double> { start };
            for (double p = (Math.Floor(start / step) + 1) * step; p < end; p += step)
                points.Add(p);
            points.Add(end);
            return points.ToArray();
        }

        /// <summary>Updates build for landscape Canvas View.</summary>
        /// <param name="mesh">Mesh value supplied as mesh.</param>
        /// <param name="left">Numeric left supplied to this operation.</param>
        /// <param name="near">Numeric near supplied to this operation.</param>
        /// <param name="right">Numeric right supplied to this operation.</param>
        /// <param name="far">Numeric far supplied to this operation.</param>
        /// <param name="step">Spacing between terrain sample locations, in millimetres.</param>
        /// <param name="baseSurface">Whether base Surface is enabled.</param>
        void Build(Mesh mesh, double left, double near, double right, double far, double step, bool baseSurface)
        {
            double[] xs = Axis(left, right, step),
                zs = Axis(near, far, step);
            var positions = new List<Vector3>(xs.Length * zs.Length);
            var normals = new List<Vector3>(xs.Length * zs.Length);
            var faces = new List<int>((xs.Length - 1) * (zs.Length - 1) * 6);
            foreach (double z in zs)
            foreach (double x in xs)
            {
                double h = baseSurface ? 0 : Model.GridHeight(x, z);
                positions.Add(
                    new TrackPoint3(x, h, z).Render(RailVisual.BoardTop + (baseSurface ? 0.000025 : 0.00005))
                );
                if (baseSurface)
                {
                    normals.Add(Vector3.up);
                    continue;
                }
                const double d = LandscapeCanvas.FineStep;
                double west = Model.GridHeight(Math.Max(x - d, Model.GridLeft), z),
                    east = Model.GridHeight(Math.Min(x + d, Model.GridRight), z);
                double south = Model.GridHeight(x, Math.Max(z - d, Model.GridNear)),
                    north = Model.GridHeight(x, Math.Min(z + d, Model.GridFar));
                normals.Add(new Vector3((float)(west - east), (float)(2 * d), (float)(south - north)).normalized);
            }
            for (int z = 0; z < zs.Length - 1; z++)
            for (int x = 0; x < xs.Length - 1; x++)
            {
                int a = z * xs.Length + x,
                    b = a + 1,
                    c = a + xs.Length,
                    d = c + 1;
                faces.Add(a);
                faces.Add(c);
                faces.Add(b);
                faces.Add(b);
                faces.Add(c);
                faces.Add(d);
            }
            if (!baseSurface)
            {
                if (left == Model.GridLeft)
                    Side(0, zs.Length, xs.Length, Vector3.left, false);
                if (right == Model.GridRight)
                    Side(xs.Length - 1, zs.Length, xs.Length, Vector3.right, true);
                if (near == Model.GridNear)
                    Side(0, xs.Length, 1, Vector3.back, true);
                if (far == Model.GridFar)
                    Side((zs.Length - 1) * xs.Length, xs.Length, 1, Vector3.forward, false);
            }
            mesh.Clear();
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetTriangles(faces, 0);

            void Side(int start, int count, int stride, Vector3 normal, bool reverse)
            {
                for (int i = 1; i < count; i++)
                {
                    var a = positions[start + stride * (i - 1)];
                    var b = positions[start + stride * i];
                    const double baseHeight = RailVisual.BoardTop + 0.00005;
                    if (a.y <= baseHeight + 1e-7 && b.y <= baseHeight + 1e-7)
                        continue;
                    if (reverse)
                        (a, b) = (b, a);
                    int p = positions.Count;
                    positions.Add(a);
                    positions.Add(b);
                    positions.Add(new Vector3(a.x, (float)baseHeight, a.z));
                    positions.Add(new Vector3(b.x, (float)baseHeight, b.z));
                    for (int j = 0; j < 4; j++)
                        normals.Add(normal);
                    faces.Add(p);
                    faces.Add(p + 1);
                    faces.Add(p + 2);
                    faces.Add(p + 1);
                    faces.Add(p + 3);
                    faces.Add(p + 2);
                }
            }
        }

        /// <summary>Updates remove for landscape Canvas View.</summary>
        /// <param name="key">(int x, int z) value supplied as key.</param>
        void Remove((int x, int z) key)
        {
            if (!tiles.Remove(key, out var tile))
                return;
            tile.gameObject.SetActive(false);
            Destroy(tile.sharedMesh);
            Destroy(tile.gameObject);
        }

        /// <summary>Updates on Destroy for landscape Canvas View.</summary>
        void OnDestroy()
        {
            if (floor)
                Destroy(floor.sharedMesh);
            foreach (var tile in tiles.Values)
                if (tile)
                    Destroy(tile.sharedMesh);
        }
    }
}
