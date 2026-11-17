using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ModelRailway
{
    public sealed partial class RailwaySimulator
    {
        /// <summary>Support Root for this railway Simulator.</summary>
        GameObject supportRoot;

        /// <summary>Support Views for this railway Simulator.</summary>
        readonly List<(Transform column, Transform cap)> supportViews = new();

        /// <summary>Rendered Support Layout for this railway Simulator.</summary>
        LayoutModel renderedSupportLayout;

        /// <summary>Rendered Support Key for this railway Simulator.</summary>
        int renderedSupportKey;

        /// <summary>Updates present Elevation Supports for railway Simulator.</summary>
        /// <param name="assessment">Placement Assessment value supplied as assessment.</param>
        void PresentElevationSupports(PlacementAssessment assessment) =>
            PresentElevationSupports(
                assessment?.proposal?.layout ?? Layout,
                assessment?.proposal == null ? null : assessment.preview.id
            );

        /// <summary>Updates present Elevation Supports for railway Simulator.</summary>
        /// <param name="model">Layout Model value supplied as model.</param>
        /// <param name="previewId">Text used as the preview ID for this operation.</param>
        void PresentElevationSupports(LayoutModel model, string previewId = null)
        {
            if (
                ViewMode != 0
                || !model.tracks.Any(t => (t.CanGrade || t.spec.Flex != null) && TrackElevation.IsElevated(t))
            )
            {
                if (supportRoot && supportRoot.activeSelf)
                    supportRoot.SetActive(false);
                return;
            }
            var key = new HashCode();
            key.Add(previewId);
            key.Add(landscapeRevision);
            foreach (var track in model.tracks)
            {
                key.Add(track.id);
                key.Add(track.spec);
                key.Add(track.origin);
                key.Add(track.yawRadians);
                key.Add(track.elevationMm);
                key.Add(track.GradeProfile);
                key.Add(track.SupportSleeperInterval);
                for (int i = 0; i < track.links.Length; i++)
                {
                    key.Add(track.links[i]?.track.id);
                    key.Add(track.links[i]?.end);
                    key.Add(track.jointAdjustmentsMm[i]);
                }
            }
            int state = key.ToHashCode();
            if (!supportRoot)
            {
                supportRoot = new GameObject("Elevation supports");
                supportRoot.transform.SetParent(entities, false);
            }
            supportRoot.SetActive(true);
            if (model == renderedSupportLayout && state == renderedSupportKey)
                return;
            renderedSupportLayout = model;
            renderedSupportKey = state;
            var supports = TrackElevation.Supports(model);
            for (int i = 0; i < supports.Count; i++)
            {
                if (i == supportViews.Count)
                {
                    var column = RailVisual.Shape(
                        "Support pier",
                        supportRoot.transform,
                        Vector3.zero,
                        Vector3.one,
                        Palette.Off
                    );
                    var cap = RailVisual.Shape(
                        "Sleeper seat",
                        supportRoot.transform,
                        Vector3.zero,
                        Vector3.one,
                        Palette.Off
                    );
                    supportViews.Add((column.transform, cap.transform));
                }
                var support = supports[i];
                var (pier, seat) = supportViews[i];
                if (SupportCovered(model.session, support))
                {
                    pier.gameObject.SetActive(false);
                    seat.gameObject.SetActive(false);
                    continue;
                }
                float height = (float)(support.top.yMm / 1000);
                float capHeight = Mathf.Min(0.003f, height / 2);
                var top = support.top.Render(RailVisual.BoardTop);
                pier.localPosition = top - Vector3.up * (height + capHeight) / 2;
                seat.localPosition = top - Vector3.up * capHeight / 2;
                pier.localScale = new Vector3(0.014f, height - capHeight, 0.012f);
                seat.localScale = new Vector3(0.032f, capHeight, 0.014f);
                pier.localRotation = seat.localRotation = Quaternion.Euler(0, (float)(support.yaw * 180 / Math.PI), 0);
                var material = RailVisual.Material(support.trackId == previewId ? Palette.Accent : Palette.Off);
                pier.GetComponent<Renderer>().sharedMaterial = seat.GetComponent<Renderer>().sharedMaterial = material;
                pier.gameObject.SetActive(true);
                seat.gameObject.SetActive(true);
            }
            for (int i = supports.Count; i < supportViews.Count; i++)
            {
                supportViews[i].column.gameObject.SetActive(false);
                supportViews[i].cap.gameObject.SetActive(false);
            }
        }

        /// <summary>Checks whether support Covered is allowed by the current model state.</summary>
        /// <param name="session">Layout session to use.</param>
        /// <param name="support">Track Elevation.Support value supplied as support.</param>
        /// <returns>True when support Covered holds; otherwise false.</returns>
        bool SupportCovered(LayoutSession session, TrackElevation.Support support)
        {
            var canvases = session?.landscapes;
            if (canvases == null || canvases.Count == 0)
                return false;
            foreach (var canvas in canvases)
            {
                var surface = draftLandscape?.Id == canvas.Id ? draftLandscape : canvas;
                if (
                    !surface.Contains(support.top.xMm, support.top.zMm)
                    || surface.Height(support.top.xMm, support.top.zMm) < support.top.yMm - 0.05
                )
                    continue;
                var center = new MmPoint(support.top.xMm, support.top.zMm);
                double step = surface.HasDetail(center.x - 18, center.z - 18, center.x + 18, center.z + 18)
                    ? LandscapeCanvas.FineStep
                    : LandscapeCanvas.CoarseStep;
                bool covered = true;
                for (double z = -7; z <= 7 && covered; z += step)
                for (double x = -16; x <= 16 && covered; x += step)
                {
                    var point = center + new MmPoint(x, z).Rotate(support.yaw);
                    covered = surface.Height(point.x, point.z) >= support.top.yMm - 0.05;
                }
                if (covered)
                    return true;
            }
            return false;
        }

        /// <summary>Evaluates the point on er Elevated Rail.</summary>
        /// <returns>The Pointer Elevated Rail Track Point3? returned by this operation.</returns>
        TrackPoint3? PointerElevatedRail()
        {
            if (!Layout.tracks.Any(TrackElevation.IsElevated))
                return null;
            var ray = viewCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
            foreach (var hit in Physics.RaycastAll(ray, 50).OrderBy(h => h.distance))
            {
                var view = hit.collider.GetComponentInParent<TrackView>();
                if (!view || !trackViews.ContainsKey(view.Model.id))
                    continue;
                return new TrackPoint3(hit.point.x * 1000.0, (hit.point.y - 1.016) * 1000, hit.point.z * 1000.0);
            }
            return null;
        }
    }
}
