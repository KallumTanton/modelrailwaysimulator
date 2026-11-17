using UnityEngine;

namespace ModelRailway
{
    /// <summary>Renders the Uncoupling Ramp model in Unity.</summary>
    public sealed class UncouplingRampView : MonoBehaviour
    {
        /// <summary>Gets or sets model for uncoupling Ramp View.</summary>
        /// <value>Model for uncoupling Ramp View.</value>
        public UncouplingRampModel Model { get; private set; }

        /// <summary>Plate for this uncoupling Ramp View.</summary>
        Transform plate;

        /// <summary>Indicator for this uncoupling Ramp View.</summary>
        Renderer indicator;

        /// <summary>Selected for this uncoupling Ramp View.</summary>
        GameObject selected;

        /// <summary>Updates rebind for uncoupling Ramp View.</summary>
        /// <param name="model">Uncoupling Ramp Model value supplied as model.</param>
        public void Rebind(UncouplingRampModel model)
        {
            Model = model;
            Present(false);
        }

        /// <summary>Updates build for uncoupling Ramp View.</summary>
        /// <param name="model">Uncoupling Ramp Model value supplied as model.</param>
        public void Build(UncouplingRampModel model)
        {
            Model = model;
            float length = (float)(model.lengthMm / 1000);
            var selectionArea = gameObject.AddComponent<BoxCollider>();
            selectionArea.center = new Vector3(0, 0.012f, 0);
            selectionArea.size = new Vector3(0.09f, 0.025f, length + 0.08f);
            RailVisual.Shape(
                "Ramp mount",
                transform,
                Vector3.zero,
                new Vector3(0.014f, 0.003f, length),
                Palette.Ink,
                collider: true
            );
            plate = RailVisual
                .Shape(
                    "Sprung lifting plate",
                    transform,
                    new Vector3(0, 0.004f, 0),
                    new Vector3(0.01f, 0.002f, length - 0.006f),
                    Palette.Accent,
                    collider: true
                )
                .transform;
            indicator = RailVisual
                .Shape(
                    "Ramp state",
                    transform,
                    new Vector3(0.013f, 0.001f, 0),
                    new Vector3(0.007f, 0.003f, 0.012f),
                    Palette.Green,
                    collider: true
                )
                .GetComponent<Renderer>();
            selected = RailVisual.Shape(
                "Selected ramp",
                transform,
                Vector3.zero,
                new Vector3(0.021f, 0.001f, length + 0.005f),
                Palette.Negative
            );
            Present(false);
        }

        /// <summary>Updates preview for uncoupling Ramp View.</summary>
        /// <param name="p">P position in board X/Z millimetres.</param>
        /// <param name="valid">Whether valid is enabled.</param>
        public void Preview(MmPoint p, bool valid)
        {
            transform.position = p.Render(RailVisual.RailTop);
            RailVisual.Tint(plate.gameObject, valid ? Palette.Accent : Palette.Fault);
        }

        /// <summary>Updates present for uncoupling Ramp View.</summary>
        /// <param name="highlight">Whether highlight is enabled.</param>
        public void Present(bool highlight)
        {
            if (Model.cursor.track == null)
                return;
            transform.position = Model.cursor.Position3D.Render(RailVisual.RailTop - 0.001);
            transform.rotation = Quaternion.LookRotation(Model.cursor.Tangent3D.Render());
            plate.localPosition = new Vector3(0, Model.raised ? 0.005f : 0.0005f, 0);
            RailVisual.Tint(plate.gameObject, Palette.Accent);
            indicator.sharedMaterial = RailVisual.Material(Model.raised ? Palette.Green : Palette.Off);
            selected.SetActive(highlight);
        }
    }
}
