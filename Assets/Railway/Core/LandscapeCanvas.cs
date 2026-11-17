using System;
using System.Collections.Generic;
using System.Linq;

namespace ModelRailway
{
    /// <summary>Stores a bounded double-precision terrain grid on the baseboard.</summary>
    public sealed class LandscapeCanvas
    {
        /// <summary>Horizontal spacing of coarse and fine terrain samples, in millimetres.</summary>
        public const double CoarseStep = 2,
            FineStep = 0.25;

        /// <summary>Supported canvas side bounds and maximum terrain height, in millimetres.</summary>
        public const double MinimumSideMm = 20,
            MaximumSideMm = 2400,
            MaximumHeightMm = 300;

        /// <summary>Maximum terrain sample count and canvas count allowed in one layout.</summary>
        public const int MaximumSamples = 250000,
            MaximumCanvases = 16;

        /// <summary>Gets the stable canvas identifier saved with the layout.</summary>
        /// <value>The stable canvas identifier saved with the layout.</value>
        public string Id { get; }

        /// <summary>Gets the canvas centre in board X/Z millimetres.</summary>
        /// <value>The canvas centre in board X/Z millimetres.</value>
        public MmPoint Center { get; }

        /// <summary>Gets the square canvas side length, in millimetres.</summary>
        /// <value>The square canvas side length, in millimetres.</value>
        public double SideMm { get; }

        /// <summary>Gets the left canvas boundary in board millimetres.</summary>
        /// <value>The left canvas boundary in board millimetres.</value>
        public double Left => Center.x - SideMm / 2;

        /// <summary>Gets the right canvas boundary in board millimetres.</summary>
        /// <value>The right canvas boundary in board millimetres.</value>
        public double Right => Center.x + SideMm / 2;

        /// <summary>Gets the front canvas boundary in board millimetres.</summary>
        /// <value>The front canvas boundary in board millimetres.</value>
        public double Near => Center.z - SideMm / 2;

        /// <summary>Gets the back canvas boundary in board millimetres.</summary>
        /// <value>The back canvas boundary in board millimetres.</value>
        public double Far => Center.z + SideMm / 2;

        // Both lattices move with the terrain, keeping the original sample indices.
        /// <summary>Gets the original centre of the terrain sample lattice in board millimetres.</summary>
        /// <value>The original centre of the terrain sample lattice in board millimetres.</value>
        internal MmPoint GridCenter { get; }

        /// <summary>Gets the left edge of the terrain sample lattice in board millimetres.</summary>
        /// <value>The left edge of the terrain sample lattice in board millimetres.</value>
        internal double GridLeft => GridCenter.x - SideMm / 2;

        /// <summary>Gets the right edge of the terrain sample lattice in board millimetres.</summary>
        /// <value>The right edge of the terrain sample lattice in board millimetres.</value>
        internal double GridRight => GridCenter.x + SideMm / 2;

        /// <summary>Gets the front edge of the terrain sample lattice in board millimetres.</summary>
        /// <value>The front edge of the terrain sample lattice in board millimetres.</value>
        internal double GridNear => GridCenter.z - SideMm / 2;

        /// <summary>Gets the back edge of the terrain sample lattice in board millimetres.</summary>
        /// <value>The back edge of the terrain sample lattice in board millimetres.</value>
        internal double GridFar => GridCenter.z + SideMm / 2;

        // Fine samples store offsets from the coarse surface.
        /// <summary>Coarse and fine terrain sample heights keyed by their grid coordinates.</summary>
        readonly Dictionary<(int x, int z), double> coarse,
            fine;

        /// <summary>Gets the read-only coarse height samples keyed by grid coordinates.</summary>
        /// <value>The read-only coarse height samples keyed by grid coordinates.</value>
        internal IReadOnlyDictionary<(int x, int z), double> Coarse => coarse;

        /// <summary>Gets the read-only fine height offsets keyed by grid coordinates.</summary>
        /// <value>The read-only fine height offsets keyed by grid coordinates.</value>
        internal IReadOnlyDictionary<(int x, int z), double> Fine => fine;

        /// <summary>Gets the number of explicitly stored coarse and fine height samples.</summary>
        /// <value>The number of explicitly stored coarse and fine height samples.</value>
        internal int SampleCount => coarse.Count + fine.Count;

        /// <summary>Compressed terrain chunks retained for untouched parts of the sample grids.</summary>
        internal readonly Dictionary<(int x, int z), string> EncodedChunks;

        /// <summary>Width and depth of each compressed terrain storage chunk, in millimetres.</summary>
        internal const double StorageChunkMm = 64;

        /// <summary>Maps a terrain sample index to its 64 mm storage chunk.</summary>
        /// <param name="x">Sample index along the grid's X axis.</param>
        /// <param name="z">Sample index along the grid's Z axis.</param>
        /// <param name="detail">True to address fine samples; false to address coarse samples.</param>
        /// <returns>The integer X/Z chunk coordinate for this terrain sample.</returns>
        internal static (int x, int z) StorageChunk(int x, int z, bool detail)
        {
            double ratio = (detail ? FineStep : CoarseStep) / StorageChunkMm;
            return ((int)Math.Floor(x * ratio), (int)Math.Floor(z * ratio));
        }

        /// <summary>Creates an empty square terrain canvas centred on the board.</summary>
        /// <param name="id">Stable identifier saved with the layout.</param>
        /// <param name="center">Square canvas centre in board X/Z millimetres.</param>
        /// <param name="sideMm">Canvas side length, in millimetres.</param>
        public LandscapeCanvas(string id, MmPoint center, double sideMm)
            : this(id, center, sideMm, center) { }

        /// <summary>Creates an empty square terrain canvas with an existing sample-grid origin.</summary>
        /// <param name="id">Stable identifier saved with the layout.</param>
        /// <param name="center">Square canvas centre in board X/Z millimetres.</param>
        /// <param name="sideMm">Canvas side length, in millimetres.</param>
        /// <param name="gridCenter">Original centre of the sample lattice in board X/Z millimetres.</param>
        internal LandscapeCanvas(string id, MmPoint center, double sideMm, MmPoint gridCenter)
        {
            Id = id;
            Center = center;
            SideMm = sideMm;
            GridCenter = gridCenter;
            coarse = new Dictionary<(int, int), double>();
            fine = new Dictionary<(int, int), double>();
            EncodedChunks = new Dictionary<(int, int), string>();
        }

        /// <summary>Creates a translated canvas that shares the source terrain sample storage.</summary>
        /// <param name="source">Canvas whose grid origin, dimensions, and terrain samples are retained.</param>
        /// <param name="center">Square canvas centre in board X/Z millimetres.</param>
        LandscapeCanvas(LandscapeCanvas source, MmPoint center)
        {
            Id = source.Id;
            Center = center;
            SideMm = source.SideMm;
            GridCenter = source.GridCenter;
            coarse = source.coarse;
            fine = source.fine;
            EncodedChunks = source.EncodedChunks;
        }

        /// <summary>Copies a canvas at a new side length, retaining only samples within the new bounds.</summary>
        /// <param name="source">Canvas whose sample grids and compressed chunks are copied.</param>
        /// <param name="sideMm">New canvas side length, in millimetres.</param>
        LandscapeCanvas(LandscapeCanvas source, double sideMm)
            : this(source.Id, source.Center, sideMm, source.GridCenter)
        {
            foreach (var chunk in source.EncodedChunks)
                EncodedChunks.Add(chunk.Key, chunk.Value);
            CopyGrid(source.coarse, coarse, CoarseStep, false);
            CopyGrid(source.fine, fine, FineStep, true);

            void CopyGrid(
                Dictionary<(int x, int z), double> from,
                Dictionary<(int, int), double> to,
                double step,
                bool detail
            )
            {
                to.EnsureCapacity(from.Count);
                foreach (var node in from)
                {
                    if (sideMm == source.SideMm || IncludesSample(node.Key.x, node.Key.z, step))
                        to.Add(node.Key, node.Value);
                    else
                        EncodedChunks.Remove(StorageChunk(node.Key.x, node.Key.z, detail));
                }
            }
        }

        /// <summary>Creates a separate canvas copy with independent sample dictionaries.</summary>
        /// <returns>A canvas with the same ID, footprint, sample-grid origin, and terrain values.</returns>
        internal LandscapeCanvas Copy() => new LandscapeCanvas(this, SideMm);

        /// <summary>Moves the canvas while keeping its original terrain sample lattice and heights.</summary>
        /// <param name="center">Square canvas centre in board X/Z millimetres.</param>
        /// <returns>A canvas at <paramref name="center"/> that shares the source terrain sample storage.</returns>
        internal LandscapeCanvas MoveTo(MmPoint center) => new LandscapeCanvas(this, center);

        /// <summary>Checks whether two canvas instances share their stored terrain samples.</summary>
        /// <param name="other">Other canvas footprint to compare with this one.</param>
        /// <returns>True when both canvases have the same grid origin and side length and share both sample dictionaries.</returns>
        internal bool SharesGeometry(LandscapeCanvas other) =>
            other != null
            && SideMm == other.SideMm
            && GridCenter.Equals(other.GridCenter)
            && ReferenceEquals(coarse, other.coarse)
            && ReferenceEquals(fine, other.fine);

        /// <summary>Maps a board position to the canvas&apos;s original sample-grid frame.</summary>
        /// <param name="point">Point position in board X/Z millimetres.</param>
        /// <returns>Position in the original terrain sample-grid frame, in millimetres.</returns>
        internal MmPoint ToGrid(MmPoint point) => point - (Center - GridCenter);

        /// <summary>Maps an original sample-grid position back to board coordinates.</summary>
        /// <param name="point">Point position in board X/Z millimetres.</param>
        /// <returns>Board X/Z position corresponding to the original terrain sample-grid point.</returns>
        internal MmPoint ToBoard(MmPoint point) => point + (Center - GridCenter);

        /// <summary>Creates a canvas with a new side length and retains samples inside its bounds.</summary>
        /// <param name="sideMm">New square canvas side length, in millimetres.</param>
        /// <returns>A resized copy that retains terrain samples inside the new footprint.</returns>
        public LandscapeCanvas Resize(double sideMm) => new LandscapeCanvas(this, sideMm);

        /// <summary>Checks whether an X/Z board position lies within the square canvas bounds.</summary>
        /// <param name="x">X coordinate, in millimetres.</param>
        /// <param name="z">Z coordinate, in millimetres.</param>
        /// <returns>True when the position is on or inside all four canvas edges.</returns>
        public bool Contains(double x, double z) => x >= Left && x <= Right && z >= Near && z <= Far;

        /// <summary>Checks whether a grid sample falls within this canvas at the selected spacing.</summary>
        /// <param name="x">Sample index along the original grid's X axis.</param>
        /// <param name="z">Sample index along the original grid's Z axis.</param>
        /// <param name="step">Spacing between terrain sample locations, in millimetres.</param>
        /// <returns>True when the sample position lies within the original grid bounds at the given spacing.</returns>
        internal bool IncludesSample(int x, int z, double step) =>
            x >= Math.Floor(GridLeft / step)
            && x <= Math.Ceiling(GridRight / step)
            && z >= Math.Floor(GridNear / step)
            && z <= Math.Ceiling(GridFar / step);

        /// <summary>Checks whether the canvas footprint lies within the board bounds.</summary>
        /// <param name="board">Board model whose bounds are checked.</param>
        /// <returns>True when the canvas side length is supported and its complete footprint lies on the board.</returns>
        public bool Fits(LayoutModel board) =>
            double.IsFinite(SideMm)
            && SideMm >= MinimumSideMm
            && SideMm <= MaximumSideMm
            && Left >= -board.widthMm / 2
            && Right <= board.widthMm / 2
            && Near >= -board.depthMm / 2
            && Far <= board.depthMm / 2;

        /// <summary>Checks whether two square canvas footprints intersect.</summary>
        /// <param name="other">Other canvas footprint to compare with this one.</param>
        /// <returns>True when the square footprints share a nonzero area; touching edges alone do not overlap.</returns>
        public bool Overlaps(LandscapeCanvas other) =>
            Left < other.Right && Right > other.Left && Near < other.Far && Far > other.Near;

        /// <summary>Linearly interpolates between two scalar values.</summary>
        /// <param name="a">Value at interpolation fraction zero.</param>
        /// <param name="b">Value at interpolation fraction one.</param>
        /// <param name="t">Interpolation fraction; values outside zero to one extrapolate.</param>
        /// <returns>The interpolated scalar value.</returns>
        static double Lerp(double a, double b, double t) => a + (b - a) * t;

        /// <summary>Bilinearly interpolates a sparse terrain grid at a grid-frame position.</summary>
        /// <param name="grid">Sample heights or offsets keyed by integer grid coordinates; missing entries are zero.</param>
        /// <param name="x">X coordinate, in millimetres.</param>
        /// <param name="z">Z coordinate, in millimetres.</param>
        /// <param name="step">Spacing between terrain sample locations, in millimetres.</param>
        /// <returns>Interpolated grid value in the same units as its stored samples.</returns>
        static double Sample(IReadOnlyDictionary<(int, int), double> grid, double x, double z, double step)
        {
            x /= step;
            z /= step;
            int ix = (int)Math.Floor(x),
                iz = (int)Math.Floor(z);
            double south = Lerp(grid.GetValueOrDefault((ix, iz)), grid.GetValueOrDefault((ix + 1, iz)), x - ix);
            double north = Lerp(grid.GetValueOrDefault((ix, iz + 1)), grid.GetValueOrDefault((ix + 1, iz + 1)), x - ix);
            return Lerp(south, north, z - iz);
        }

        /// <summary>Reads the coarse-grid height at a position in the original sample frame.</summary>
        /// <param name="x">X coordinate, in millimetres.</param>
        /// <param name="z">Z coordinate, in millimetres.</param>
        /// <returns>Bilinearly interpolated coarse terrain height, in millimetres.</returns>
        internal double CoarseGridHeight(double x, double z) => Sample(coarse, x, z, CoarseStep);

        /// <summary>Combines coarse height and fine detail at a grid position.</summary>
        /// <param name="x">X coordinate, in millimetres.</param>
        /// <param name="z">Z coordinate, in millimetres.</param>
        /// <returns>Coarse height plus fine offset, clamped to the supported terrain-height range.</returns>
        internal double GridHeight(double x, double z) =>
            Math.Clamp(CoarseGridHeight(x, z) + Sample(fine, x, z, FineStep), 0, MaximumHeightMm);

        /// <summary>Bilinearly interpolates the terrain surface at an original grid-frame position.</summary>
        /// <param name="x">X coordinate, in millimetres.</param>
        /// <param name="z">Z coordinate, in millimetres.</param>
        /// <returns>Interpolated terrain height in millimetres.</returns>
        internal double Surface(double x, double z)
        {
            var point = ToGrid(new MmPoint(x, z));
            return GridHeight(point.x, point.z);
        }

        /// <summary>Returns interpolated terrain height inside the canvas, or zero outside it.</summary>
        /// <param name="x">X coordinate, in millimetres.</param>
        /// <param name="z">Z coordinate, in millimetres.</param>
        /// <returns>Interpolated terrain height in millimetres, or zero outside the canvas.</returns>
        public double Height(double x, double z) => Contains(x, z) ? Surface(x, z) : 0;

        /// <summary>Sets a coarse terrain height or fine height offset at one grid sample.</summary>
        /// <param name="x">Sample index along the original grid's X axis.</param>
        /// <param name="z">Sample index along the original grid's Z axis.</param>
        /// <param name="value">Coarse height or fine offset to store, in millimetres; near-zero values remove the sample.</param>
        /// <param name="detail">True to address fine samples; false to address coarse samples.</param>
        internal void SetSample(int x, int z, double value, bool detail)
        {
            var grid = detail ? fine : coarse;
            if (Math.Abs(value) < 1e-12)
            {
                if (!grid.Remove((x, z)))
                    return;
            }
            else
            {
                if (grid.TryGetValue((x, z), out double old) && old == value)
                    return;
                grid[(x, z)] = value;
            }
            EncodedChunks.Remove(StorageChunk(x, z, detail));
        }

        /// <summary>Restores one stored sample and reports whether its value changed.</summary>
        /// <param name="x">Sample index along the original grid's X axis.</param>
        /// <param name="z">Sample index along the original grid's Z axis.</param>
        /// <param name="value">Nonzero coarse height or fine offset to restore, in millimetres.</param>
        /// <param name="detail">True to address fine samples; false to address coarse samples.</param>
        /// <returns>True when the sample is in bounds, finite, within height limits, and its grid key was unused.</returns>
        internal bool RestoreSample(int x, int z, double value, bool detail)
        {
            double step = detail ? FineStep : CoarseStep;
            var grid = detail ? fine : coarse;
            return IncludesSample(x, z, step)
                && double.IsFinite(value)
                && value != 0
                && value >= (detail ? -MaximumHeightMm : 0)
                && value <= MaximumHeightMm
                && grid.TryAdd((x, z), value);
        }

        // A fine sample affects the immediately adjacent cells, including across a tile edge.
        /// <summary>Checks whether fine terrain samples exist within a board-space rectangle.</summary>
        /// <param name="left">Left X boundary of the board-space rectangle, in millimetres.</param>
        /// <param name="near">Near Z boundary of the board-space rectangle, in millimetres.</param>
        /// <param name="right">Right X boundary of the board-space rectangle, in millimetres.</param>
        /// <param name="far">Far Z boundary of the board-space rectangle, in millimetres.</param>
        /// <returns>True when at least one fine sample intersects the rectangle and its interpolation margin.</returns>
        internal bool HasDetail(double left, double near, double right, double far)
        {
            var start = ToGrid(new MmPoint(left, near));
            var end = ToGrid(new MmPoint(right, far));
            return GridHasDetail(start.x, start.z, end.x, end.z);
        }

        /// <summary>Checks whether fine terrain samples exist within a grid-frame rectangle.</summary>
        /// <param name="left">Left X boundary of the original-grid rectangle, in millimetres.</param>
        /// <param name="near">Near Z boundary of the original-grid rectangle, in millimetres.</param>
        /// <param name="right">Right X boundary of the original-grid rectangle, in millimetres.</param>
        /// <param name="far">Far Z boundary of the original-grid rectangle, in millimetres.</param>
        /// <returns>True when a stored fine sample lies in the rectangle or touches an edge interpolation cell.</returns>
        internal bool GridHasDetail(double left, double near, double right, double far)
        {
            if (fine.Count == 0)
                return false;
            int x0 = (int)Math.Floor(left / FineStep),
                x1 = (int)Math.Ceiling(right / FineStep);
            int z0 = (int)Math.Floor(near / FineStep),
                z1 = (int)Math.Ceiling(far / FineStep);
            long area = (long)(x1 - x0 + 1) * (z1 - z0 + 1);
            if (area > fine.Count)
                return fine.Keys.Any(p => p.x >= x0 && p.x <= x1 && p.z >= z0 && p.z <= z1);
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
                if (fine.ContainsKey((x, z)))
                    return true;
            return false;
        }
    }

    /// <summary>Identifies the supported terrain-forming operations.</summary>
    public enum LandscapeTool
    {
        /// <summary>Adds terrain height while the brush is held.</summary>
        Raise,

        /// <summary>Removes terrain height while the brush is held.</summary>
        Lower,

        /// <summary>Blends terrain toward the local neighbourhood average.</summary>
        Smooth,

        /// <summary>Adds deterministic surface relief based on the original terrain.</summary>
        Roughen,

        /// <summary>Blends terrain toward the height under the cursor when the stroke began.</summary>
        Flatten,

        /// <summary>Raises terrain beneath track supports while respecting track-clearance limits.</summary>
        MeetTrack,

        /// <summary>Builds tapered terrain slopes around elevated track supports.</summary>
        Slopes,
    }

    /// <summary>Accumulates a held terrain-brush stroke and applies weighted sample edits.</summary>
    public sealed class LandscapeStroke
    {
        /// <summary>Gets the working terrain canvas modified by the current stroke.</summary>
        /// <value>Stroke result, separate from the original canvas.</value>
        public LandscapeCanvas Result { get; }

        /// <summary>Original terrain used to calculate roughening relief.</summary>
        readonly LandscapeCanvas original;

        /// <summary>Track-support clearance model that limits the terrain surface.</summary>
        readonly LandscapeClearance clearance;

        /// <summary>Terrain-forming operation applied by each brush dab.</summary>
        readonly LandscapeTool tool;

        /// <summary>Brush radius, hardness fraction, effect strength, and flatten target height.</summary>
        readonly double radius,
            hardness,
            strength,
            flattenHeight;

        /// <summary>Starts a brush stroke with a private working copy of the terrain canvas.</summary>
        /// <param name="canvas">Canvas to copy and edit during the stroke.</param>
        /// <param name="clearance">Clearance model used to cap terrain below track.</param>
        /// <param name="tool">Operation applied by each dab.</param>
        /// <param name="start">Start position in board X/Z millimetres.</param>
        /// <param name="diameterMm">Brush diameter, clamped to 1–50 mm.</param>
        /// <param name="hardness">Fraction of the brush radius applied at full strength, from zero to one.</param>
        /// <param name="strength">Brush effect strength, from zero to one.</param>
        public LandscapeStroke(
            LandscapeCanvas canvas,
            LandscapeClearance clearance,
            LandscapeTool tool,
            MmPoint start,
            double diameterMm,
            double hardness,
            double strength
        )
        {
            original = canvas;
            Result = canvas.Copy();
            this.clearance = clearance;
            this.tool = tool;
            radius = Math.Clamp(diameterMm, 1, 50) / 2;
            this.hardness = Math.Clamp(hardness, 0, 1);
            this.strength = Math.Clamp(strength, 0, 1);
            flattenHeight = canvas.Height(start.x, start.z);
        }

        /// <summary>Calculates brush strength at a normalized radius using the configured hardness.</summary>
        /// <param name="fraction">Normalized interpolation fraction from zero to one.</param>
        /// <param name="hardness">Fraction of the brush radius applied at full strength, from zero to one.</param>
        /// <returns>Brush strength at the supplied radius fraction, from zero to one.</returns>
        public static double Weight(double fraction, double hardness)
        {
            if (fraction >= 1)
                return 0;
            if (fraction <= hardness)
                return 1;
            double t = (fraction - hardness) / (1 - hardness);
            return 1 - t * t * (3 - 2 * t);
        }

        /// <summary>Applies one time-scaled brush stamp to the working canvas.</summary>
        /// <param name="center">Brush centre in board X/Z millimetres.</param>
        /// <param name="seconds">Elapsed stroke time represented by this dab, in seconds.</param>
        /// <returns>True when at least one terrain sample changed; otherwise false.</returns>
        public bool Dab(MmPoint center, double seconds)
        {
            if (!Result.Contains(center.x, center.z) || seconds <= 0 || strength <= 0)
                return false;
            bool fineOnly = radius < 4;
            var changed = new List<(int x, int z, double height, bool fine)>();
            if (!fineOnly)
                ReadGrid(false);
            if (
                fineOnly || Result.HasDetail(center.x - radius, center.z - radius, center.x + radius, center.z + radius)
            )
                ReadGrid(true);
            foreach (var node in changed)
            {
                double value = node.fine
                    ? node.height
                        - Result.CoarseGridHeight(node.x * LandscapeCanvas.FineStep, node.z * LandscapeCanvas.FineStep)
                    : node.height;
                Result.SetSample(node.x, node.z, value, node.fine);
            }
            return changed.Count != 0;

            void ReadGrid(bool detail)
            {
                double step = detail ? LandscapeCanvas.FineStep : LandscapeCanvas.CoarseStep;
                var gridCenter = Result.ToGrid(center);
                int x0 = (int)Math.Ceiling((gridCenter.x - radius) / step),
                    x1 = (int)Math.Floor((gridCenter.x + radius) / step);
                int z0 = (int)Math.Ceiling((gridCenter.z - radius) / step),
                    z1 = (int)Math.Floor((gridCenter.z + radius) / step);
                for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    if (!Result.IncludesSample(x, z, step) || detail && !fineOnly && !Result.Fine.ContainsKey((x, z)))
                        continue;
                    double px = x * step,
                        pz = z * step;
                    double dx = px - gridCenter.x,
                        dz = pz - gridCenter.z;
                    double influence = Weight(Math.Sqrt(dx * dx + dz * dz) / radius, hardness);
                    if (influence == 0)
                        continue;
                    double height = detail ? Result.GridHeight(px, pz) : Result.CoarseGridHeight(px, pz);
                    double time = seconds * strength * influence;
                    double blend = 1 - Math.Exp(-10 * time);
                    double next = tool switch
                    {
                        LandscapeTool.Raise => height + 32 * time,
                        LandscapeTool.Lower => height - 32 * time,
                        LandscapeTool.Flatten => height + (flattenHeight - height) * blend,
                        LandscapeTool.Smooth => height + (Average(px, pz, height, detail) - height) * blend,
                        LandscapeTool.Roughen => height + (Relief(px, pz) - height) * blend,
                        _ => height,
                    };
                    var board = Result.ToBoard(new MmPoint(px, pz));
                    next = Math.Clamp(next, 0, clearance.Ceiling(board.x, board.z));
                    if (Math.Abs(next - height) > 1e-12 || detail && !fineOnly)
                        changed.Add((x, z, next, detail));
                }
            }
        }

        /// <summary>Calculates a centre-weighted average using the four orthogonal neighbourhood samples.</summary>
        /// <param name="x">X coordinate, in millimetres.</param>
        /// <param name="z">Z coordinate, in millimetres.</param>
        /// <param name="height">Current height at the centre sample, in millimetres.</param>
        /// <param name="detail">True to address fine samples; false to address coarse samples.</param>
        /// <returns>Smoothed target height in millimetres.</returns>
        double Average(double x, double z, double height, bool detail)
        {
            double distance = Math.Max(LandscapeCanvas.FineStep, radius / 3);
            double H(double px, double pz) => detail ? Result.GridHeight(px, pz) : Result.CoarseGridHeight(px, pz);
            return (4 * height + H(x - distance, z) + H(x + distance, z) + H(x, z - distance) + H(x, z + distance)) / 8;
        }

        /// <summary>Calculates deterministic roughened terrain from the original surface and brush position.</summary>
        /// <param name="x">X coordinate, in millimetres.</param>
        /// <param name="z">Z coordinate, in millimetres.</param>
        /// <returns>Target roughened height in millimetres.</returns>
        double Relief(double x, double z)
        {
            double scale = Math.Max(0.75, radius / 3);
            return original.GridHeight(x, z)
                + Math.Min(4, radius / 4)
                    * (
                        0.65 * Math.Sin(x / scale + z / scale * 0.83)
                        + 0.35 * Math.Cos(z / scale * 1.6 - x / scale * 0.54)
                    );
        }
    }
}
