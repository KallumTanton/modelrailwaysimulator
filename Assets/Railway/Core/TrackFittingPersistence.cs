using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ModelRailway
{
    /// <summary>Stores the fitting-profile assignments serialized with a layout.</summary>
    public static partial class LayoutPersistence
    {
        /// <summary>Associates one fitting profile with a system, catalogue, or component key.</summary>
        public class ProfileAssignment
        {
            /// <summary>Stable key identifying the fitting scope.</summary>
            public string key;

            /// <summary>Profile assigned to the key.</summary>
            public TrackFittingProfile profile;
        }

        /// <summary>Serialized default profile and its scoped overrides.</summary>
        public class FittingSettingsRecord
        {
            /// <summary>Profile used when no scoped override matches.</summary>
            public TrackFittingProfile defaultProfile;

            /// <summary>Profile overrides grouped by track system, catalogue, and component key.</summary>
            public ProfileAssignment[] trackSystems,
                catalogues,
                components;
        }

        /// <summary>Writes one fitting profile as JSON, or JSON null when no override exists.</summary>
        /// <param name="b">JSON builder that receives the profile.</param>
        /// <param name="p">Profile to serialize.</param>
        static void WriteProfile(StringBuilder b, TrackFittingProfile p)
        {
            if (p == null)
            {
                b.Append("null");
                return;
            }
            Require(p.Valid, "Invalid fitting profile.");
            b.Append("{\"id\":")
                .Append(Q(p.id))
                .Append(",\"longitudinalAdjustmentPerJointMm\":")
                .Append(N(p.longitudinalAdjustmentPerJointMm))
                .Append(",\"maximumCircuitAdjustmentMm\":")
                .Append(N(p.maximumCircuitAdjustmentMm))
                .Append(",\"eligible\":")
                .Append(p.eligible ? "true" : "false")
                .Append('}');
        }

        /// <summary>Writes a sorted set of named fitting-profile assignments.</summary>
        /// <param name="b">JSON builder that receives the assignment array.</param>
        /// <param name="name">JSON property name for the assignment set.</param>
        /// <param name="entries">Assignments keyed by stable identifier.</param>
        static void WriteAssignments(StringBuilder b, string name, Dictionary<string, TrackFittingProfile> entries)
        {
            b.Append(',').Append(Q(name)).Append(":[");
            bool comma = false;
            foreach (var entry in entries.OrderBy(e => e.Key, StringComparer.Ordinal))
            {
                if (comma)
                    b.Append(',');
                comma = true;
                b.Append("{\"key\":").Append(Q(entry.Key)).Append(",\"profile\":");
                WriteProfile(b, entry.Value);
                b.Append('}');
            }
            b.Append(']');
        }

        /// <summary>Appends the default and scoped fitting settings to the layout JSON.</summary>
        /// <param name="b">JSON builder that receives the fitting object.</param>
        /// <param name="settings">Fitting settings to serialize.</param>
        static void WriteFittingSettings(StringBuilder b, TrackFittingSettings settings)
        {
            b.Append(",\"fitting\":{\"defaultProfile\":");
            WriteProfile(b, settings.defaultProfile);
            WriteAssignments(b, "trackSystems", settings.trackSystems);
            WriteAssignments(b, "catalogues", settings.catalogues);
            WriteAssignments(b, "components", settings.components);
            b.Append('}');
        }

        /// <summary>Appends a track's catalogue identity, override, and endpoint adjustments.</summary>
        /// <param name="b">JSON builder that receives the track fitting fields.</param>
        /// <param name="track">Track whose fitting data is serialized.</param>
        static void WriteTrackFitting(StringBuilder b, TrackModel track)
        {
            b.Append(",\"trackSystemId\":")
                .Append(Q(track.spec.trackSystemId))
                .Append(",\"catalogueId\":")
                .Append(Q(track.spec.catalogueId));
            b.Append(",\"fittingOverride\":");
            WriteProfile(b, track.fittingOverride);
            b.Append(",\"jointAdjustmentsMm\":[");
            for (int i = 0; i < track.links.Length; i++)
            {
                if (i > 0)
                    b.Append(',');
                b.Append(N(track.jointAdjustmentsMm[i]));
            }
            b.Append(']');
        }

        /// <summary>Validates and restores fitting settings from a layout record.</summary>
        /// <param name="record">Serialized fitting settings.</param>
        /// <returns>A validated settings model with duplicate keys rejected.</returns>
        static TrackFittingSettings ReadFittingSettings(FittingSettingsRecord record)
        {
            Require(
                record != null && record.defaultProfile != null && record.defaultProfile.Valid,
                "Missing or invalid fitting settings."
            );
            var settings = new TrackFittingSettings { defaultProfile = record.defaultProfile };
            void Read(ProfileAssignment[] entries, Dictionary<string, TrackFittingProfile> target)
            {
                Require(entries != null && entries.Length <= 5000, "Invalid profile assignments.");
                foreach (var e in entries)
                {
                    Require(
                        e != null
                            && !string.IsNullOrEmpty(e.key)
                            && !target.ContainsKey(e.key)
                            && e.profile != null
                            && e.profile.Valid,
                        "Invalid or duplicate profile assignment."
                    );
                    target.Add(e.key, e.profile);
                }
            }
            Read(record.trackSystems, settings.trackSystems);
            Read(record.catalogues, settings.catalogues);
            Read(record.components, settings.components);
            return settings;
        }

        /// <summary>Restores version 5 or later fitting metadata for one track.</summary>
        /// <param name="track">Track receiving the persisted fitting values.</param>
        /// <param name="record">Serialized track values.</param>
        /// <param name="version">Layout schema version used to select migration behavior.</param>
        static void ReadTrackFitting(TrackModel track, TrackRecord record, int version)
        {
            if (version < 5)
                return; // Earlier layouts retain their exact geometry and zero adjustments.
            Require(
                record.trackSystemId == track.spec.trackSystemId && record.catalogueId == track.spec.catalogueId,
                "Track system/catalogue metadata differs from its definition."
            );
            Require(
                record.jointAdjustmentsMm != null && record.jointAdjustmentsMm.Length == track.links.Length,
                "Missing joint fitting measurements."
            );
            Require(
                record.fittingOverride == null || record.fittingOverride.Valid,
                "Invalid component fitting override."
            );
            track.fittingOverride = record.fittingOverride;
            Array.Copy(record.jointAdjustmentsMm, track.jointAdjustmentsMm, track.links.Length);
        }
    }
}
