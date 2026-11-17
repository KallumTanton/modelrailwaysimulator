using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ModelRailway
{
    public sealed partial class RailwaySimulator
    {
        /// <summary>Flex Preview Root for this railway Simulator.</summary>
        GameObject flexPreviewRoot;

        /// <summary>Flex Lines for this railway Simulator.</summary>
        LineRenderer[] flexLines;

        /// <summary>Rendered Flex for this railway Simulator.</summary>
        TrackModel renderedFlex;

        /// <summary>Rendered Flex Allowed for this railway Simulator.</summary>
        bool renderedFlexAllowed;

        /// <summary>Toggles flex Construction.</summary>
        public void ToggleFlexConstruction()
        {
            if (Construction.FlexMode)
            {
                EndConstruction();
                return;
            }
            if (PlanningMode)
                ExitPlanningMode();
            if (!Construction.Active)
                ToggleConstruction();
            Construction.SelectFlex();
            RefreshConstruction();
        }

        /// <summary>Updates turn Flex Exit for railway Simulator.</summary>
        /// <param name="direction">Direction index, count, or option used by this operation.</param>
        public void TurnFlexExit(int direction)
        {
            Construction.TurnFlexExit(direction);
            RefreshConstruction();
        }

        /// <summary>Updates flex Pointer.</summary>
        /// <param name="snap">Whether snap is enabled.</param>
        void UpdateFlexPointer(bool snap)
        {
            var start = Construction.Endpoint?.Resolve(Layout);
            if (!start.HasValue)
                return;
            var ray = viewCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
            var plane = new Plane(Vector3.up, start.Value.Position3D.Render(RailVisual.RailTop));
            if (!plane.Raycast(ray, out float distance))
                return;
            var position = ray.GetPoint(distance);
            Construction.AimFlex(new MmPoint(position.x * 1000.0, position.z * 1000.0), snap);
        }

        /// <summary>Converts flex Preview.</summary>
        /// <param name="assessment">Placement Assessment value supplied as assessment.</param>
        void RenderFlexPreview(PlacementAssessment assessment)
        {
            var track = assessment?.preview;
            if (track == null)
            {
                if (flexPreviewRoot)
                    flexPreviewRoot.SetActive(false);
                return;
            }
            if (!flexPreviewRoot)
            {
                flexPreviewRoot = new GameObject("Flex track preview");
                flexPreviewRoot.transform.SetParent(entities, false);
                flexLines = new LineRenderer[3];
                for (int i = 0; i < flexLines.Length; i++)
                {
                    var line = new GameObject(i == 1 ? "Flex centre" : "Flex rail edge");
                    line.transform.SetParent(flexPreviewRoot.transform, false);
                    flexLines[i] = line.AddComponent<LineRenderer>();
                    flexLines[i].widthMultiplier = i == 1 ? 0.001f : 0.0025f;
                }
            }
            flexPreviewRoot.SetActive(true);
            if (renderedFlex == track && renderedFlexAllowed == assessment.Allowed)
                return;
            renderedFlex = track;
            renderedFlexAllowed = assessment.Allowed;
            double gauge = RailwayCatalogue.Scale(track.spec.scaleId).gaugeMm;
            double length = track.RouteLength(0);
            int segments = Math.Max(2, (int)Math.Ceiling(length / 6));
            var material = RailVisual.Material(assessment.Allowed ? Palette.Accent : Palette.Fault);
            foreach (var line in flexLines)
            {
                line.positionCount = segments + 1;
                line.sharedMaterial = material;
            }
            for (int i = 0; i <= segments; i++)
            {
                double distance = i * length / segments;
                var point = track.WorldPoint3(distance);
                var tangent = track.WorldTangent3(distance);
                var right = new TrackVector3(tangent.z, 0, -tangent.x);
                for (int side = -1; side <= 1; side++)
                    flexLines[side + 1]
                        .SetPosition(i, (point + right * (side * gauge / 2)).Render(RailVisual.RailTop + 0.003));
            }
        }
    }
}
