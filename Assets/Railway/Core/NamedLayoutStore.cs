using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace ModelRailway
{
    /// <summary>Represents Named Layout Summary data and behavior.</summary>
    public sealed class NamedLayoutSummary
    {
        /// <summary>Stores id and name and saved At Utc and error for named Layout Summary.</summary>
        public readonly string id,
            name,
            savedAtUtc,
            error;

        /// <summary>Stores is Legacy and available for named Layout Summary.</summary>
        public readonly bool isLegacy,
            available;

        /// <summary>Creates a Named Layout Summary from the supplied values.</summary>
        /// <param name="id">Stable identifier of the item to use.</param>
        /// <param name="name">Text used as the name for this operation.</param>
        /// <param name="savedAtUtc">Text used as the saved At Utc for this operation.</param>
        /// <param name="isLegacy">Whether is Legacy is enabled.</param>
        /// <param name="available">Whether available is enabled.</param>
        /// <param name="error">Text used as the error for this operation.</param>
        public NamedLayoutSummary(
            string id,
            string name,
            string savedAtUtc,
            bool isLegacy = false,
            bool available = true,
            string error = null
        )
        {
            this.id = id;
            this.name = name;
            this.savedAtUtc = savedAtUtc;
            this.isLegacy = isLegacy;
            this.available = available;
            this.error = error;
        }
    }

    // Named files wrap the authoritative layout JSON without changing its schema or precision.
    /// <summary>Lists, saves, loads, and deletes named layout files.</summary>
    public sealed class NamedLayoutStore
    {
        /// <summary>Format Version for this named Layout Store.</summary>
        const int FormatVersion = 1;

        /// <summary>Legacy ID for this named Layout Store.</summary>
        public const string LegacyId = "legacy";

        /// <summary>Stores directory and legacy Path for named Layout Store.</summary>
        readonly string directory,
            legacyPath;

        /// <summary>Represents Save File data and behavior.</summary>
        [DataContract]
        sealed class SaveFile
        {
            /// <summary>Format Version for this save File.</summary>
            [DataMember(Order = 0)]
            public int formatVersion;

            /// <summary>Stable identifier for this save File.</summary>
            [DataMember(Order = 1)]
            public string id;

            /// <summary>Display name for this item.</summary>
            [DataMember(Order = 2)]
            public string name;

            /// <summary>Saved At Utc for this save File.</summary>
            [DataMember(Order = 3)]
            public string savedAtUtc;

            /// <summary>Layout Json for this save File.</summary>
            [DataMember(Order = 4)]
            public string layoutJson;
        }

        /// <summary>Creates a Named Layout Store from the supplied values.</summary>
        /// <param name="directory">Text used as the directory for this operation.</param>
        /// <param name="legacyPath">Text used as the legacy Path for this operation.</param>
        public NamedLayoutStore(string directory, string legacyPath)
        {
            this.directory = Path.GetFullPath(directory);
            this.legacyPath = Path.GetFullPath(legacyPath);
        }

        /// <summary>Returns list from named Layout Store.</summary>
        /// <returns>The collection of Named Layout Summary values produced by this operation.</returns>
        public IReadOnlyList<NamedLayoutSummary> List()
        {
            var result = new List<NamedLayoutSummary>();
            if (Directory.Exists(directory))
                foreach (var path in Directory.GetFiles(directory, "*.json"))
                {
                    string id = Path.GetFileNameWithoutExtension(path);
                    if (!Guid.TryParseExact(id, "N", out _))
                        continue;
                    if (TryReadFile(path, id, out var file, out string error))
                        result.Add(Summary(file));
                    else
                        result.Add(
                            new NamedLayoutSummary(
                                id,
                                "Unreadable layout",
                                File.GetLastWriteTimeUtc(path).ToString("O", CultureInfo.InvariantCulture),
                                available: false,
                                error: error
                            )
                        );
                }

            if (File.Exists(legacyPath))
            {
                string text = File.ReadAllText(legacyPath);
                if (TryReadEnvelope(text, out var file) && file.id == LegacyId)
                    result.Add(Summary(file));
                else
                {
                    try
                    {
                        LayoutPersistence.Deserialize(text);
                        result.Add(
                            new NamedLayoutSummary(
                                LegacyId,
                                "Garage layout",
                                File.GetLastWriteTimeUtc(legacyPath).ToString("O", CultureInfo.InvariantCulture),
                                isLegacy: true
                            )
                        );
                    }
                    catch (Exception e)
                    {
                        result.Add(
                            new NamedLayoutSummary(
                                LegacyId,
                                "Unreadable garage layout",
                                File.GetLastWriteTimeUtc(legacyPath).ToString("O", CultureInfo.InvariantCulture),
                                isLegacy: true,
                                available: false,
                                error: e.Message
                            )
                        );
                    }
                }
            }
            return result
                .OrderBy(x => x.name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.savedAtUtc, StringComparer.Ordinal)
                .ToArray();
        }

        /// <summary>Attempts to create.</summary>
        /// <param name="name">Text used as the name for this operation.</param>
        /// <param name="layoutJson">Text used as the layout Json for this operation.</param>
        /// <param name="created">Output Named Layout Summary stored in created.</param>
        /// <param name="error">Output validation failure detail, or null when validation succeeds.</param>
        /// <returns>True when create succeeds; otherwise false.</returns>
        public bool TryCreate(string name, string layoutJson, out NamedLayoutSummary created, out string error)
        {
            created = null;
            error = ValidateName(name);
            if (error != null)
                return false;
            name = name.Trim();
            if (List().Any(x => x.available && string.Equals(x.name, name, StringComparison.OrdinalIgnoreCase)))
            {
                error = "A saved layout with that name already exists.";
                return false;
            }
            var file = new SaveFile
            {
                formatVersion = FormatVersion,
                id = Guid.NewGuid().ToString("N"),
                name = name,
                savedAtUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                layoutJson = layoutJson,
            };
            if (!Write(file, out error))
                return false;
            created = Summary(file);
            return true;
        }

        /// <summary>Attempts to overwrite.</summary>
        /// <param name="id">Stable identifier of the item to use.</param>
        /// <param name="layoutJson">Text used as the layout Json for this operation.</param>
        /// <param name="updated">Output Named Layout Summary stored in updated.</param>
        /// <param name="error">Output validation failure detail, or null when validation succeeds.</param>
        /// <returns>True when overwrite succeeds; otherwise false.</returns>
        public bool TryOverwrite(string id, string layoutJson, out NamedLayoutSummary updated, out string error)
        {
            updated = null;
            error = null;
            if (!TryLoad(id, out var current, out _, out error))
                return false;
            if (!current.available)
            {
                error = current.error ?? "This saved layout cannot be read.";
                return false;
            }
            if (!TryReadById(id, out var file, out error))
                return false;
            file.layoutJson = layoutJson;
            file.savedAtUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
            if (!Write(file, out error))
                return false;
            updated = Summary(file);
            return true;
        }

        /// <summary>Attempts to load.</summary>
        /// <param name="id">Stable identifier of the item to use.</param>
        /// <param name="summary">Output Named Layout Summary stored in summary.</param>
        /// <param name="layoutJson">Output string stored in layout Json.</param>
        /// <param name="error">Output validation failure detail, or null when validation succeeds.</param>
        /// <returns>True when load succeeds; otherwise false.</returns>
        public bool TryLoad(string id, out NamedLayoutSummary summary, out string layoutJson, out string error)
        {
            summary = null;
            layoutJson = null;
            error = null;
            if (id == LegacyId)
            {
                if (!File.Exists(legacyPath))
                {
                    error = "The legacy garage layout no longer exists.";
                    return false;
                }
                string text = File.ReadAllText(legacyPath);
                if (TryReadEnvelope(text, out var envelope) && envelope.id == LegacyId)
                {
                    summary = Summary(envelope);
                    layoutJson = envelope.layoutJson;
                }
                else
                {
                    summary = new NamedLayoutSummary(
                        LegacyId,
                        "Garage layout",
                        File.GetLastWriteTimeUtc(legacyPath).ToString("O", CultureInfo.InvariantCulture),
                        isLegacy: true
                    );
                    layoutJson = text;
                }
            }
            else
            {
                if (!Guid.TryParseExact(id, "N", out _))
                {
                    error = "Invalid saved layout identity.";
                    return false;
                }
                string path = Path.Combine(directory, id + ".json");
                if (!TryReadFile(path, id, out var file, out error))
                    return false;
                summary = Summary(file);
                layoutJson = file.layoutJson;
            }
            if (!summary.available)
            {
                error = summary.error ?? "This saved layout cannot be read.";
                return false;
            }
            try
            {
                LayoutPersistence.Deserialize(layoutJson);
            }
            catch (Exception e)
            {
                error = "Saved layout data is invalid: " + e.Message;
                return false;
            }
            return true;
        }

        /// <summary>Returns a name validation error, or null when the name is valid.</summary>
        /// <param name="name">Text used as the name for this operation.</param>
        /// <returns>Validation message when the name is invalid; otherwise null.</returns>
        static string ValidateName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return "Enter a name for this layout.";
            string trimmed = name.Trim();
            if (trimmed.Length > 64)
                return "Layout names can be at most 64 characters.";
            if (trimmed.Any(char.IsControl))
                return "Layout names cannot contain control characters.";
            return null;
        }

        /// <summary>Attempts to read By ID.</summary>
        /// <param name="id">Stable identifier of the item to use.</param>
        /// <param name="file">Output Save File stored in file.</param>
        /// <param name="error">Output validation failure detail, or null when validation succeeds.</param>
        /// <returns>True when read By ID succeeds; otherwise false.</returns>
        bool TryReadById(string id, out SaveFile file, out string error)
        {
            file = null;
            error = null;
            if (id == LegacyId)
            {
                if (!File.Exists(legacyPath))
                {
                    error = "The garage layout no longer exists.";
                    return false;
                }
                string text = File.ReadAllText(legacyPath);
                if (TryReadEnvelope(text, out file) && file.id == LegacyId)
                    return true;
                try
                {
                    LayoutPersistence.Deserialize(text);
                    file = new SaveFile
                    {
                        formatVersion = FormatVersion,
                        id = LegacyId,
                        name = "Garage layout",
                        savedAtUtc = File.GetLastWriteTimeUtc(legacyPath).ToString("O", CultureInfo.InvariantCulture),
                        layoutJson = text,
                    };
                    return true;
                }
                catch (Exception e)
                {
                    error = e.Message;
                    return false;
                }
            }
            if (!Guid.TryParseExact(id, "N", out _))
            {
                error = "Invalid saved layout identity.";
                return false;
            }
            return TryReadFile(Path.Combine(directory, id + ".json"), id, out file, out error);
        }

        /// <summary>Checks whether write is allowed by the current model state.</summary>
        /// <param name="file">Save File value supplied as file.</param>
        /// <param name="error">Output validation failure detail, or null when validation succeeds.</param>
        /// <returns>True when write holds; otherwise false.</returns>
        bool Write(SaveFile file, out string error)
        {
            error = null;
            string path = file.id == LegacyId ? legacyPath : Path.Combine(directory, file.id + ".json");
            try
            {
                var serializer = new DataContractJsonSerializer(typeof(SaveFile));
                using (var stream = new MemoryStream())
                {
                    serializer.WriteObject(stream, file);
                    LayoutPersistence.SaveAtomic(path, Encoding.UTF8.GetString(stream.ToArray()));
                }
                return true;
            }
            catch (Exception e)
            {
                error = "Save failed: " + e.Message;
                return false;
            }
        }

        /// <summary>Attempts to read File.</summary>
        /// <param name="path">Text used as the path for this operation.</param>
        /// <param name="expectedId">Text used as the expected ID for this operation.</param>
        /// <param name="file">Output Save File stored in file.</param>
        /// <param name="error">Output validation failure detail, or null when validation succeeds.</param>
        /// <returns>True when read File succeeds; otherwise false.</returns>
        static bool TryReadFile(string path, string expectedId, out SaveFile file, out string error)
        {
            file = null;
            error = null;
            if (!File.Exists(path))
            {
                error = "Saved layout file not found.";
                return false;
            }
            try
            {
                if (!TryReadEnvelope(File.ReadAllText(path), out file) || file.id != expectedId)
                {
                    file = null;
                    error = "Saved layout file has an invalid format or identity.";
                    return false;
                }
                return true;
            }
            catch (Exception e)
            {
                file = null;
                error = e.Message;
                return false;
            }
        }

        /// <summary>Attempts to read Envelope.</summary>
        /// <param name="text">Text used as the text for this operation.</param>
        /// <param name="file">Output Save File stored in file.</param>
        /// <returns>True when read Envelope succeeds; otherwise false.</returns>
        static bool TryReadEnvelope(string text, out SaveFile file)
        {
            file = null;
            try
            {
                var serializer = new DataContractJsonSerializer(typeof(SaveFile));
                using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(text ?? "")))
                    file = serializer.ReadObject(stream) as SaveFile;
                return file != null
                    && file.formatVersion == FormatVersion
                    && !string.IsNullOrWhiteSpace(file.id)
                    && !string.IsNullOrWhiteSpace(file.name)
                    && !string.IsNullOrEmpty(file.layoutJson);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>Returns summary from named Layout Store.</summary>
        /// <param name="file">Save File value supplied as file.</param>
        /// <returns>The Summary Named Layout Summary returned by this operation.</returns>
        static NamedLayoutSummary Summary(SaveFile file) =>
            new NamedLayoutSummary(file.id, file.name, file.savedAtUtc, file.id == LegacyId);
    }
}
