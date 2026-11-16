using System;
using System.Collections.Generic;
using System.Linq;

namespace ModelRailway
{
    public sealed class LandscapeCanvas
    {
        public const double CoarseStep = 2, FineStep = 0.25;
        public const double MinimumSideMm = 20, MaximumSideMm = 2400, MaximumHeightMm = 300;
        public const int MaximumSamples = 250000, MaximumCanvases = 16;

        public string Id { get; }
        public MmPoint Center { get; }
        public double SideMm { get; }
        public double Left => Center.x - SideMm / 2;
        public double Right => Center.x + SideMm / 2;
        public double Near => Center.z - SideMm / 2;
        public double Far => Center.z + SideMm / 2;

        // Both lattices move with the terrain, keeping the original sample indices.
        internal MmPoint GridCenter { get; }
        internal double GridLeft => GridCenter.x - SideMm / 2;
        internal double GridRight => GridCenter.x + SideMm / 2;
        internal double GridNear => GridCenter.z - SideMm / 2;
        internal double GridFar => GridCenter.z + SideMm / 2;
        // Fine samples store offsets from the coarse surface.
        readonly Dictionary<(int x, int z), double> coarse, fine;
        internal IReadOnlyDictionary<(int x, int z), double> Coarse => coarse;
        internal IReadOnlyDictionary<(int x, int z), double> Fine => fine;
        internal int SampleCount => coarse.Count + fine.Count;
        internal readonly Dictionary<(int x, int z), string> EncodedChunks;
        internal const double StorageChunkMm = 64;

        internal static (int x, int z) StorageChunk(int x, int z, bool detail)
        {
            double ratio = (detail ? FineStep : CoarseStep) / StorageChunkMm;
            return ((int)Math.Floor(x * ratio), (int)Math.Floor(z * ratio));
        }

        public LandscapeCanvas(string id, MmPoint center, double sideMm) : this(id, center, sideMm, center) { }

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

        LandscapeCanvas(LandscapeCanvas source, double sideMm) : this(source.Id, source.Center, sideMm, source.GridCenter)
        {
            foreach (var chunk in source.EncodedChunks) EncodedChunks.Add(chunk.Key, chunk.Value);
            CopyGrid(source.coarse, coarse, CoarseStep, false);
            CopyGrid(source.fine, fine, FineStep, true);

            void CopyGrid(Dictionary<(int x, int z), double> from, Dictionary<(int, int), double> to,
                double step, bool detail)
            {
                to.EnsureCapacity(from.Count);
                foreach (var node in from)
                {
                    if (sideMm == source.SideMm || IncludesSample(node.Key.x, node.Key.z, step)) to.Add(node.Key, node.Value);
                    else EncodedChunks.Remove(StorageChunk(node.Key.x, node.Key.z, detail));
                }
            }
        }

        internal LandscapeCanvas Copy() => new LandscapeCanvas(this, SideMm);
        internal LandscapeCanvas MoveTo(MmPoint center) => new LandscapeCanvas(this, center);
        internal bool SharesGeometry(LandscapeCanvas other) =>
            other != null && SideMm == other.SideMm && GridCenter.Equals(other.GridCenter) &&
            ReferenceEquals(coarse, other.coarse) && ReferenceEquals(fine, other.fine);
        internal MmPoint ToGrid(MmPoint point) => point - (Center - GridCenter);
        internal MmPoint ToBoard(MmPoint point) => point + (Center - GridCenter);
        public LandscapeCanvas Resize(double sideMm) => new LandscapeCanvas(this, sideMm);
        public bool Contains(double x, double z) => x >= Left && x <= Right && z >= Near && z <= Far;
        internal bool IncludesSample(int x, int z, double step) =>
            x >= Math.Floor(GridLeft / step) && x <= Math.Ceiling(GridRight / step) &&
            z >= Math.Floor(GridNear / step) && z <= Math.Ceiling(GridFar / step);

        public bool Fits(LayoutModel board) => double.IsFinite(SideMm) && SideMm >= MinimumSideMm &&
            SideMm <= MaximumSideMm && Left >= -board.widthMm / 2 && Right <= board.widthMm / 2 &&
            Near >= -board.depthMm / 2 && Far <= board.depthMm / 2;

        public bool Overlaps(LandscapeCanvas other) => Left < other.Right && Right > other.Left &&
            Near < other.Far && Far > other.Near;

        static double Lerp(double a, double b, double t) => a + (b - a) * t;

        static double Sample(IReadOnlyDictionary<(int, int), double> grid, double x, double z, double step)
        {
            x /= step;
            z /= step;
            int ix = (int)Math.Floor(x), iz = (int)Math.Floor(z);
            double south = Lerp(grid.GetValueOrDefault((ix, iz)), grid.GetValueOrDefault((ix + 1, iz)), x - ix);
            double north = Lerp(grid.GetValueOrDefault((ix, iz + 1)), grid.GetValueOrDefault((ix + 1, iz + 1)), x - ix);
            return Lerp(south, north, z - iz);
        }

        internal double CoarseGridHeight(double x, double z) => Sample(coarse, x, z, CoarseStep);
        internal double GridHeight(double x, double z) =>
            Math.Clamp(CoarseGridHeight(x, z) + Sample(fine, x, z, FineStep), 0, MaximumHeightMm);

        internal double Surface(double x, double z)
        {
            var point = ToGrid(new MmPoint(x, z));
            return GridHeight(point.x, point.z);
        }
        public double Height(double x, double z) => Contains(x, z) ? Surface(x, z) : 0;

        internal void SetSample(int x, int z, double value, bool detail)
        {
            var grid = detail ? fine : coarse;
            if (Math.Abs(value) < 1e-12)
            {
                if (!grid.Remove((x, z))) return;
            }
            else
            {
                if (grid.TryGetValue((x, z), out double old) && old == value) return;
                grid[(x, z)] = value;
            }
            EncodedChunks.Remove(StorageChunk(x, z, detail));
        }

        internal bool RestoreSample(int x, int z, double value, bool detail)
        {
            double step = detail ? FineStep : CoarseStep;
            var grid = detail ? fine : coarse;
            return IncludesSample(x, z, step) && double.IsFinite(value) && value != 0 &&
                value >= (detail ? -MaximumHeightMm : 0) && value <= MaximumHeightMm &&
                grid.TryAdd((x, z), value);
        }

        // A fine sample affects the immediately adjacent cells, including across a tile edge.
        internal bool HasDetail(double left, double near, double right, double far)
        {
            var start = ToGrid(new MmPoint(left, near));
            var end = ToGrid(new MmPoint(right, far));
            return GridHasDetail(start.x, start.z, end.x, end.z);
        }

        internal bool GridHasDetail(double left, double near, double right, double far)
        {
            if (fine.Count == 0) return false;
            int x0 = (int)Math.Floor(left / FineStep), x1 = (int)Math.Ceiling(right / FineStep);
            int z0 = (int)Math.Floor(near / FineStep), z1 = (int)Math.Ceiling(far / FineStep);
            long area = (long)(x1 - x0 + 1) * (z1 - z0 + 1);
            if (area > fine.Count)
                return fine.Keys.Any(p => p.x >= x0 && p.x <= x1 && p.z >= z0 && p.z <= z1);
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                    if (fine.ContainsKey((x, z))) return true;
            return false;
        }
    }

    public enum LandscapeTool { Raise, Lower, Smooth, Roughen, Flatten, MeetTrack, Slopes }

    public sealed class LandscapeStroke
    {
        public LandscapeCanvas Result { get; }
        readonly LandscapeCanvas original;
        readonly LandscapeClearance clearance;
        readonly LandscapeTool tool;
        readonly double radius, hardness, strength, flattenHeight;

        public LandscapeStroke(LandscapeCanvas canvas, LandscapeClearance clearance, LandscapeTool tool,
            MmPoint start, double diameterMm, double hardness, double strength)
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

        public static double Weight(double fraction, double hardness)
        {
            if (fraction >= 1) return 0;
            if (fraction <= hardness) return 1;
            double t = (fraction - hardness) / (1 - hardness);
            return 1 - t * t * (3 - 2 * t);
        }

        public bool Dab(MmPoint center, double seconds)
        {
            if (!Result.Contains(center.x, center.z) || seconds <= 0 || strength <= 0) return false;
            bool fineOnly = radius < 4;
            var changed = new List<(int x, int z, double height, bool fine)>();
            if (!fineOnly) ReadGrid(false);
            if (fineOnly || Result.HasDetail(center.x - radius, center.z - radius, center.x + radius, center.z + radius))
                ReadGrid(true);
            foreach (var node in changed)
            {
                double value = node.fine
                    ? node.height - Result.CoarseGridHeight(node.x * LandscapeCanvas.FineStep, node.z * LandscapeCanvas.FineStep)
                    : node.height;
                Result.SetSample(node.x, node.z, value, node.fine);
            }
            return changed.Count != 0;

            void ReadGrid(bool detail)
            {
                double step = detail ? LandscapeCanvas.FineStep : LandscapeCanvas.CoarseStep;
                var gridCenter = Result.ToGrid(center);
                int x0 = (int)Math.Ceiling((gridCenter.x - radius) / step), x1 = (int)Math.Floor((gridCenter.x + radius) / step);
                int z0 = (int)Math.Ceiling((gridCenter.z - radius) / step), z1 = (int)Math.Floor((gridCenter.z + radius) / step);
                for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    if (!Result.IncludesSample(x, z, step) ||
                        detail && !fineOnly && !Result.Fine.ContainsKey((x, z))) continue;
                    double px = x * step, pz = z * step;
                    double dx = px - gridCenter.x, dz = pz - gridCenter.z;
                    double influence = Weight(Math.Sqrt(dx * dx + dz * dz) / radius, hardness);
                    if (influence == 0) continue;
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
                        _ => height
                    };
                    var board = Result.ToBoard(new MmPoint(px, pz));
                    next = Math.Clamp(next, 0, clearance.Ceiling(board.x, board.z));
                    if (Math.Abs(next - height) > 1e-12 || detail && !fineOnly)
                        changed.Add((x, z, next, detail));
                }
            }
        }

        double Average(double x, double z, double height, bool detail)
        {
            double distance = Math.Max(LandscapeCanvas.FineStep, radius / 3);
            double H(double px, double pz) => detail ? Result.GridHeight(px, pz) : Result.CoarseGridHeight(px, pz);
            return (4 * height + H(x - distance, z) + H(x + distance, z) +
                H(x, z - distance) + H(x, z + distance)) / 8;
        }

        double Relief(double x, double z)
        {
            double scale = Math.Max(0.75, radius / 3);
            return original.GridHeight(x, z) + Math.Min(4, radius / 4) *
                (0.65 * Math.Sin(x / scale + z / scale * 0.83) + 0.35 * Math.Cos(z / scale * 1.6 - x / scale * 0.54));
        }
    }
}
