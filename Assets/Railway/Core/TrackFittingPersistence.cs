using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ModelRailway
{
    public static partial class LayoutPersistence
    {
        public class ProfileAssignment { public string key; public TrackFittingProfile profile; }
        public class FittingSettingsRecord
        {
            public TrackFittingProfile defaultProfile;
            public ProfileAssignment[] trackSystems, catalogues, components;
        }
        static void WriteProfile(StringBuilder b, TrackFittingProfile p)
        {
            if (p == null) { b.Append("null"); return; }
            Require(p.Valid, "Invalid fitting profile.");
            b.Append("{\"id\":").Append(Q(p.id)).Append(",\"longitudinalAdjustmentPerJointMm\":").Append(N(p.longitudinalAdjustmentPerJointMm))
             .Append(",\"maximumCircuitAdjustmentMm\":").Append(N(p.maximumCircuitAdjustmentMm)).Append(",\"eligible\":").Append(p.eligible ? "true" : "false").Append('}');
        }
        static void WriteAssignments(StringBuilder b, string name, Dictionary<string, TrackFittingProfile> entries)
        {
            b.Append(',').Append(Q(name)).Append(":["); bool comma = false;
            foreach (var entry in entries.OrderBy(e => e.Key, StringComparer.Ordinal))
            {
                if (comma) b.Append(','); comma = true;
                b.Append("{\"key\":").Append(Q(entry.Key)).Append(",\"profile\":"); WriteProfile(b, entry.Value); b.Append('}');
            }
            b.Append(']');
        }
        static void WriteFittingSettings(StringBuilder b, TrackFittingSettings settings)
        {
            b.Append(",\"fitting\":{\"defaultProfile\":"); WriteProfile(b, settings.defaultProfile);
            WriteAssignments(b, "trackSystems", settings.trackSystems); WriteAssignments(b, "catalogues", settings.catalogues); WriteAssignments(b, "components", settings.components); b.Append('}');
        }
        static void WriteTrackFitting(StringBuilder b, TrackModel track)
        {
            b.Append(",\"trackSystemId\":").Append(Q(track.spec.trackSystemId)).Append(",\"catalogueId\":").Append(Q(track.spec.catalogueId));
            b.Append(",\"fittingOverride\":"); WriteProfile(b, track.fittingOverride);
            b.Append(",\"jointAdjustmentsMm\":[");
            for (int i = 0; i < track.links.Length; i++) { if (i > 0) b.Append(','); b.Append(N(track.jointAdjustmentsMm[i])); }
            b.Append(']');
        }
        static TrackFittingSettings ReadFittingSettings(FittingSettingsRecord record)
        {
            Require(record != null && record.defaultProfile != null && record.defaultProfile.Valid, "Missing or invalid fitting settings.");
            var settings = new TrackFittingSettings { defaultProfile = record.defaultProfile };
            void Read(ProfileAssignment[] entries, Dictionary<string, TrackFittingProfile> target)
            {
                Require(entries != null && entries.Length <= 5000, "Invalid profile assignments.");
                foreach (var e in entries)
                {
                    Require(e != null && !string.IsNullOrEmpty(e.key) && !target.ContainsKey(e.key) && e.profile != null && e.profile.Valid, "Invalid or duplicate profile assignment.");
                    target.Add(e.key, e.profile);
                }
            }
            Read(record.trackSystems, settings.trackSystems); Read(record.catalogues, settings.catalogues); Read(record.components, settings.components);
            return settings;
        }
        static void ReadTrackFitting(TrackModel track, TrackRecord record, int version)
        {
            if (version < 5) return; // Earlier layouts retain their exact geometry and zero adjustments.
            Require(record.trackSystemId == track.spec.trackSystemId && record.catalogueId == track.spec.catalogueId, "Track system/catalogue metadata differs from its definition.");
            Require(record.jointAdjustmentsMm != null && record.jointAdjustmentsMm.Length == track.links.Length, "Missing joint fitting measurements.");
            Require(record.fittingOverride == null || record.fittingOverride.Valid, "Invalid component fitting override.");
            track.fittingOverride = record.fittingOverride;
            Array.Copy(record.jointAdjustmentsMm, track.jointAdjustmentsMm, track.links.Length);
        }
    }
}
