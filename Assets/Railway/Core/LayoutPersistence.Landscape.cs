using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace ModelRailway
{
    public static partial class LayoutPersistence
    {
        /// <summary>Represents Landscape Record data and behavior.</summary>
        public sealed class LandscapeRecord
        {
            /// <summary>Stable identifier for this landscape Record.</summary>
            public string id;

            /// <summary>Stores x millimetre and z millimetre and side millimetre for landscape Record.</summary>
            public double xMm,
                zMm,
                sideMm;

            /// <summary>Stores grid Center X millimetre and grid Center Z millimetre for landscape Record.</summary>
            public double? gridCenterXMm,
                gridCenterZMm;

            /// <summary>Chunks for this landscape Record.</summary>
            public LandscapeChunkRecord[] chunks;
        }

        /// <summary>Represents Landscape Chunk Record data and behavior.</summary>
        public sealed class LandscapeChunkRecord
        {
            /// <summary>Stores x and z for landscape Chunk Record.</summary>
            public int x,
                z;

            /// <summary>Data for this landscape Chunk Record.</summary>
            public string data;
        }

        /// <summary>Writes landscapes.</summary>
        /// <param name="json">String Builder value supplied as json.</param>
        /// <param name="landscapes">Collection of Landscape Canvas values processed by this operation.</param>
        static void WriteLandscapes(StringBuilder json, IEnumerable<LandscapeCanvas> landscapes)
        {
            json.Append(",\"landscapes\":[");
            bool comma = false;
            foreach (var canvas in landscapes)
            {
                if (comma)
                    json.Append(',');
                comma = true;
                json.Append("{\"id\":")
                    .Append(Q(canvas.Id))
                    .Append(",\"xMm\":")
                    .Append(N(canvas.Center.x))
                    .Append(",\"zMm\":")
                    .Append(N(canvas.Center.z))
                    .Append(",\"sideMm\":")
                    .Append(N(canvas.SideMm));
                if (!canvas.Center.Equals(canvas.GridCenter))
                    json.Append(",\"gridCenterXMm\":")
                        .Append(N(canvas.GridCenter.x))
                        .Append(",\"gridCenterZMm\":")
                        .Append(N(canvas.GridCenter.z));
                json.Append(",\"chunks\":[");
                EncodeChangedChunks(canvas);
                bool chunkComma = false;
                foreach (var chunk in canvas.EncodedChunks.OrderBy(c => c.Key.z).ThenBy(c => c.Key.x))
                {
                    if (chunkComma)
                        json.Append(',');
                    chunkComma = true;
                    json.Append("{\"x\":")
                        .Append(chunk.Key.x)
                        .Append(",\"z\":")
                        .Append(chunk.Key.z)
                        .Append(",\"data\":\"")
                        .Append(chunk.Value)
                        .Append("\"}");
                }
                json.Append("]}");
            }
            json.Append(']');
        }

        /// <summary>Updates encode Changed Chunks for layout Persistence.</summary>
        /// <param name="canvas">Landscape Canvas value supplied as canvas.</param>
        static void EncodeChangedChunks(LandscapeCanvas canvas)
        {
            var dirty = new Dictionary<(int x, int z), List<(bool detail, int x, int z, double height)>>();
            Collect(canvas.Coarse, false);
            Collect(canvas.Fine, true);
            foreach (var chunk in dirty)
            {
                using var bytes = new MemoryStream();
                using (var compressor = new DeflateStream(bytes, CompressionLevel.Fastest, true))
                using (var writer = new StreamWriter(compressor, new UTF8Encoding(false)))
                {
                    foreach (var node in chunk.Value.OrderBy(n => n.detail).ThenBy(n => n.z).ThenBy(n => n.x))
                    {
                        writer.Write(node.detail ? 'f' : 'c');
                        writer.Write(',');
                        writer.Write(node.x.ToString(Invariant));
                        writer.Write(',');
                        writer.Write(node.z.ToString(Invariant));
                        writer.Write(',');
                        writer.Write(N(node.height));
                        writer.Write('\n');
                    }
                }
                canvas.EncodedChunks[chunk.Key] = Convert.ToBase64String(bytes.ToArray());
            }

            void Collect(IReadOnlyDictionary<(int x, int z), double> grid, bool detail)
            {
                foreach (var node in grid)
                {
                    var key = LandscapeCanvas.StorageChunk(node.Key.x, node.Key.z, detail);
                    if (canvas.EncodedChunks.ContainsKey(key))
                        continue;
                    if (!dirty.TryGetValue(key, out var list))
                        dirty.Add(key, list = new List<(bool, int, int, double)>());
                    list.Add((detail, node.Key.x, node.Key.z, node.Value));
                }
            }
        }

        /// <summary>Reads landscapes.</summary>
        /// <param name="records">Landscape Record[] value supplied as records.</param>
        /// <param name="session">Layout session to use.</param>
        /// <param name="ids">Hash Set&lt;string&gt; value supplied as ids.</param>
        /// <param name="version">Layout schema version.</param>
        static void ReadLandscapes(LandscapeRecord[] records, LayoutSession session, HashSet<string> ids, int version)
        {
            records ??= Array.Empty<LandscapeRecord>();
            Require(records.Length <= LandscapeCanvas.MaximumCanvases, "Too many landscape canvases.");
            int remaining = LandscapeCanvas.MaximumSamples;
            foreach (var record in records)
            {
                Require(
                    record != null && !string.IsNullOrWhiteSpace(record.id) && ids.Add(record.id),
                    "Invalid landscape identity."
                );
                var gridCenter = new MmPoint(record.gridCenterXMm ?? record.xMm, record.gridCenterZMm ?? record.zMm);
                const double gridLimit = int.MaxValue * LandscapeCanvas.FineStep - LandscapeCanvas.MaximumSideMm;
                Require(
                    (version >= Version || !record.gridCenterXMm.HasValue)
                        && record.gridCenterXMm.HasValue == record.gridCenterZMm.HasValue
                        && Math.Abs(gridCenter.x) <= gridLimit
                        && Math.Abs(gridCenter.z) <= gridLimit,
                    "Invalid landscape grid centre."
                );
                var canvas = new LandscapeCanvas(
                    record.id,
                    new MmPoint(record.xMm, record.zMm),
                    record.sideMm,
                    gridCenter
                );
                Require(
                    canvas.Fits(session.layout) && session.landscapes.All(c => !c.Overlaps(canvas)),
                    "Invalid or overlapping landscape footprint."
                );
                Require(record.chunks != null && record.chunks.Length <= 1600, "Invalid landscape chunks.");
                foreach (var chunk in record.chunks)
                {
                    Require(
                        chunk != null
                            && !string.IsNullOrEmpty(chunk.data)
                            && chunk.data.Length <= LandscapeCanvas.MaximumSamples * 56L
                            && !canvas.EncodedChunks.ContainsKey((chunk.x, chunk.z)),
                        "Invalid landscape chunk."
                    );
                    ReadChunk(canvas, chunk, ref remaining);
                    canvas.EncodedChunks.Add((chunk.x, chunk.z), chunk.data);
                }
                session.landscapes.Add(canvas);
            }
            Require(LandscapeClearance.Clear(session, session.layout.tracks), "Saved terrain intersects the trackbed.");
        }

        /// <summary>Reads chunk.</summary>
        /// <param name="canvas">Landscape Canvas value supplied as canvas.</param>
        /// <param name="chunk">Landscape Chunk Record value supplied as chunk.</param>
        /// <param name="remaining">Remaining index, count, or option used by this operation.</param>
        static void ReadChunk(LandscapeCanvas canvas, LandscapeChunkRecord chunk, ref int remaining)
        {
            using var bytes = new MemoryStream(Convert.FromBase64String(chunk.data));
            using var data = new DeflateStream(bytes, CompressionMode.Decompress);
            using var reader = new StreamReader(data);
            Span<char> line = stackalloc char[64];
            int length = 0,
                next,
                start = remaining;
            while ((next = reader.Read()) != -1)
            {
                if (next != '\n')
                {
                    Require(next >= 32 && next <= 126 && length < line.Length, "Invalid landscape sample.");
                    line[length++] = (char)next;
                    continue;
                }
                Require(
                    remaining-- > 0 && length >= 7 && (line[0] == 'c' || line[0] == 'f') && line[1] == ',',
                    "Invalid landscape sample."
                );
                var fields = line.Slice(2, length - 2);
                int first = fields.IndexOf(',');
                Require(first > 0, "Invalid landscape sample column.");
                int second = fields.Slice(first + 1).IndexOf(',') + first + 1;
                bool detail = line[0] == 'f';
                Require(
                    second > first + 1
                        && int.TryParse(fields.Slice(0, first), NumberStyles.Integer, Invariant, out int x)
                        && int.TryParse(
                            fields.Slice(first + 1, second - first - 1),
                            NumberStyles.Integer,
                            Invariant,
                            out int z
                        )
                        && double.TryParse(fields.Slice(second + 1), NumberStyles.Float, Invariant, out double height)
                        && LandscapeCanvas.StorageChunk(x, z, detail) == (chunk.x, chunk.z)
                        && canvas.RestoreSample(x, z, height, detail),
                    "Invalid or duplicate landscape sample."
                );
                length = 0;
            }
            Require(length == 0 && remaining < start, "Incomplete landscape chunk.");
        }
    }
}
