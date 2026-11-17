using UnityEngine;

namespace ModelRailway
{
    /// <summary>Renders the Scenic model in Unity.</summary>
    public sealed class ScenicView : MonoBehaviour
    {
        /// <summary>Gets or sets model for scenic View.</summary>
        /// <value>Model for scenic View.</value>
        public ScenicModel Model { get; private set; }

        /// <summary>Highlight for this scenic View.</summary>
        GameObject highlight;

        /// <summary>Highlight Renderer for this scenic View.</summary>
        Renderer highlightRenderer;

        /// <summary>Ramp Mesh for this scenic View.</summary>
        Mesh rampMesh;

        /// <summary>Semaphore Arm for this scenic View.</summary>
        Transform semaphoreArm;

        /// <summary>Crossing Pivots for this scenic View.</summary>
        Transform[] crossingPivots;

        /// <summary>Displayed Crossing Closed for this scenic View.</summary>
        bool? displayedCrossingClosed;

        /// <summary>Signal Lamps for this scenic View.</summary>
        Renderer[] signalLamps;

        /// <summary>Displayed Aspect for this scenic View.</summary>
        int displayedAspect;

        /// <summary>Lit Aspect for this scenic View.</summary>
        static readonly Color[] LitAspect =
        {
            new Color(.95f, .12f, .08f),
            new Color(1f, .75f, .08f),
            new Color(.17f, .92f, .30f),
        };

        /// <summary>Updates rebind for scenic View.</summary>
        /// <param name="model">Scenic Model value supplied as model.</param>
        public void Rebind(ScenicModel model)
        {
            var old = Model?.Definition;
            var next = model.Definition;
            if (
                old != null
                && (
                    old.widthMm != next.widthMm
                    || old.heightMm != next.heightMm
                    || old.lengthMm != next.lengthMm
                    || old.visualKind != next.visualKind
                )
            )
            {
                foreach (Transform child in transform)
                {
                    child.gameObject.SetActive(false);
                    Destroy(child.gameObject);
                }
                if (rampMesh)
                    Destroy(rampMesh);
                socketDirection = null;
                Build(model);
            }
            Model = model;
            gameObject.SetActive(true);
            Present(false);
        }

        /// <summary>Updates build for scenic View.</summary>
        /// <param name="model">Scenic Model value supplied as model.</param>
        public void Build(ScenicModel model)
        {
            Model = model;
            crossingPivots = null;
            displayedCrossingClosed = null;
            semaphoreArm = null;
            signalLamps = null;
            displayedAspect = -1;
            var d = model.Definition;
            float w = (float)(d.widthMm / 1000),
                h = (float)(d.heightMm / 1000),
                l = (float)(d.lengthMm / 1000);
            Color foliage = new Color(0.27f, 0.39f, 0.25f),
                wood = new Color(0.42f, 0.28f, 0.17f),
                roof = new Color(0.29f, 0.25f, 0.21f);
            switch (d.visualKind)
            {
                case "tree":
                    RailVisual.Shape(
                        "Tree trunk",
                        transform,
                        new Vector3(0, h * .27f, 0),
                        new Vector3(w * .16f, h * .55f, w * .16f),
                        wood,
                        collider: true
                    );
                    RailVisual.Shape(
                        "Tree crown",
                        transform,
                        new Vector3(0, h * .68f, 0),
                        new Vector3(w, h * .66f, l),
                        foliage,
                        collider: true
                    );
                    break;
                case "pine":
                    RailVisual.Shape(
                        "Tree trunk",
                        transform,
                        new Vector3(0, h * .3f, 0),
                        new Vector3(w * .16f, h * .6f, w * .16f),
                        wood,
                        collider: true
                    );
                    RailVisual.Shape(
                        "Tree crown",
                        transform,
                        new Vector3(0, h * .68f, 0),
                        new Vector3(w, h * .7f, l),
                        foliage,
                        collider: true
                    );
                    break;
                case "bush":
                case "hedge":
                    RailVisual.Shape(
                        "Foliage",
                        transform,
                        new Vector3(0, h * .48f, 0),
                        new Vector3(w, h, l),
                        foliage,
                        collider: true
                    );
                    break;
                case "person":
                    RailVisual.Shape(
                        "Figure body",
                        transform,
                        new Vector3(0, h * .54f, 0),
                        new Vector3(w * .48f, h * .55f, l * .48f),
                        Palette.Accent,
                        collider: true
                    );
                    RailVisual.Shape(
                        "Figure head",
                        transform,
                        new Vector3(0, h * .88f, 0),
                        new Vector3(w * .52f, h * .24f, l * .52f),
                        Palette.Paper,
                        collider: true
                    );
                    break;
                case "platform-ramp":
                    var ramp = new GameObject("Asymmetric ramp");
                    ramp.transform.SetParent(transform, false);
                    var mesh = new Mesh();
                    rampMesh = mesh;
                    mesh.vertices = new[]
                    {
                        new Vector3(-w / 2, 0, -l / 2),
                        new Vector3(w / 2, 0, -l / 2),
                        new Vector3(-w / 2, 0, l / 2),
                        new Vector3(w / 2, 0, l / 2),
                        new Vector3(-w / 2, h, l / 2),
                        new Vector3(w / 2, h, l / 2),
                    };
                    mesh.triangles = new[] { 0, 4, 5, 0, 5, 1, 0, 2, 4, 1, 5, 3, 2, 3, 5, 2, 5, 4, 0, 1, 3, 0, 3, 2 };
                    mesh.RecalculateNormals();
                    ramp.AddComponent<MeshFilter>().sharedMesh = mesh;
                    ramp.AddComponent<MeshRenderer>().sharedMaterial = RailVisual.Material(Palette.Paper);
                    ramp.AddComponent<MeshCollider>().sharedMesh = mesh;
                    break;
                case "platform":
                    RailVisual.Shape(
                        "Platform",
                        transform,
                        new Vector3(0, h * .5f, 0),
                        new Vector3(w, h, l),
                        Palette.Paper,
                        collider: true
                    );
                    RailVisual.Shape(
                        "Platform edge",
                        transform,
                        new Vector3(0, h * .2f, -l * .48f),
                        new Vector3(w, h * .35f, .012f),
                        Palette.Muted
                    );
                    break;
                case "shed":
                case "building":
                case "shelter":
                    RailVisual.Shape(
                        "Building walls",
                        transform,
                        new Vector3(0, h * .42f, 0),
                        new Vector3(w, h * .8f, l),
                        wood,
                        collider: true
                    );
                    RailVisual.Shape(
                        "Building roof",
                        transform,
                        new Vector3(0, h * .88f, 0),
                        new Vector3(w, h * .18f, l),
                        roof,
                        collider: true
                    );
                    break;
                case "tower":
                    RailVisual.Shape(
                        "Tower legs",
                        transform,
                        new Vector3(0, h * .48f, 0),
                        new Vector3(w * .72f, h * .85f, l * .72f),
                        wood,
                        collider: true
                    );
                    RailVisual.Shape(
                        "Tower tank",
                        transform,
                        new Vector3(0, h * .83f, 0),
                        new Vector3(w, h * .32f, l),
                        Palette.Muted,
                        collider: true
                    );
                    break;
                case "box":
                    RailVisual.Shape(
                        "Store box",
                        transform,
                        new Vector3(0, h * .5f, 0),
                        new Vector3(w, h, l),
                        wood,
                        collider: true
                    );
                    break;
                case "crossing-gates":
                case "crossing-barriers":
                    crossingPivots = LevelCrossingVisual.Build(transform, d);
                    break;
                case "buffer-stop":
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float x = side * w * .32f;
                        RailVisual.Shape(
                            "Buffer shoe",
                            transform,
                            new Vector3(x, .005f, 0),
                            new Vector3(.005f, .004f, l),
                            Palette.Ink,
                            collider: true
                        );
                        RailVisual.Segment(
                            "Buffer brace",
                            transform,
                            new Vector3(x, .006f, l * .42f),
                            new Vector3(x, h * .77f, -l * .20f),
                            .004f,
                            .004f,
                            Palette.Off
                        );
                    }
                    RailVisual.Shape(
                        "Buffer beam",
                        transform,
                        new Vector3(0, h * .73f, -l * .23f),
                        new Vector3(w, h * .29f, .006f),
                        Palette.Fault,
                        collider: true
                    );
                    for (int side = -1; side <= 1; side += 2)
                        RailVisual.Shape(
                            "Buffer head",
                            transform,
                            new Vector3(side * w * .31f, h * .73f, -l * .43f),
                            new Vector3(.005f, .006f, .003f),
                            Palette.Ink
                        );
                    break;
                case "signal-semaphore":
                case "signal-light":
                    bool semaphore = d.visualKind == "signal-semaphore";
                    float postX = semaphore ? -w * .26f : 0;
                    RailVisual.Shape(
                        "Signal footing",
                        transform,
                        new Vector3(0, .002f, 0),
                        new Vector3(w * .65f, .004f, l * .72f),
                        Palette.Off,
                        collider: true
                    );
                    RailVisual.Shape(
                        "Signal post",
                        transform,
                        new Vector3(postX, h * .44f, 0),
                        new Vector3(.004f, h * .84f, .004f),
                        Palette.Paper,
                        collider: true
                    );
                    if (semaphore)
                    {
                        semaphoreArm = new GameObject("Semaphore arm pivot").transform;
                        semaphoreArm.SetParent(transform, false);
                        semaphoreArm.localPosition = new Vector3(postX, h * .80f, 0);
                        RailVisual.Shape(
                            "Semaphore arm",
                            semaphoreArm,
                            new Vector3(w * .35f, 0, 0),
                            new Vector3(w * .70f, .006f, .003f),
                            Palette.Fault,
                            collider: true
                        );
                        RailVisual.Shape(
                            "Semaphore stripe",
                            semaphoreArm,
                            new Vector3(w * .48f, 0, 0),
                            new Vector3(.002f, .006f, .0035f),
                            Palette.Paper
                        );
                    }
                    else
                    {
                        RailVisual.Shape(
                            "Signal head",
                            transform,
                            new Vector3(0, h * .76f, -l * .11f),
                            new Vector3(w * .66f, h * .44f, l * .38f),
                            Palette.Ink,
                            collider: true
                        );
                        signalLamps = new Renderer[3];
                        for (int i = 0; i < 3; i++)
                            signalLamps[i] = RailVisual
                                .Shape(
                                    "Signal lens " + i,
                                    transform,
                                    new Vector3(0, h * (.90f - .14f * i), -l * .32f),
                                    new Vector3(.006f, .006f, .002f),
                                    Palette.Ink,
                                    PrimitiveType.Sphere
                                )
                                .GetComponent<Renderer>();
                    }
                    break;
                default:
                    RailVisual.Shape(
                        "Trackside pump",
                        transform,
                        new Vector3(0, h * .48f, 0),
                        new Vector3(w, h, l),
                        Palette.Accent,
                        collider: true
                    );
                    break;
            }
            highlight = RailVisual.Shape(
                "Selected scenic",
                transform,
                new Vector3(0, .002f, 0),
                new Vector3(w * 1.12f, .004f, l * 1.12f),
                Palette.Accent
            );
            highlightRenderer = highlight.GetComponent<Renderer>();
            Present(false);
        }

        /// <summary>Socket Direction for this scenic View.</summary>
        LineRenderer socketDirection;

        /// <summary>Socket Material for this scenic View.</summary>
        Material socketMaterial;

        /// <summary>Updates on Destroy for scenic View.</summary>
        void OnDestroy()
        {
            if (socketMaterial)
                Destroy(socketMaterial);
            if (rampMesh)
                Destroy(rampMesh);
        }

        /// <summary>Updates show Proposal for scenic View.</summary>
        /// <param name="proposal">Scenic Proposal value supplied as proposal.</param>
        public void ShowProposal(ScenicProposal proposal)
        {
            Present(true);
            highlightRenderer.sharedMaterial = RailVisual.Material(proposal.Allowed ? Palette.Accent : Palette.Fault);
            if (!socketDirection)
            {
                var go = new GameObject("Proposed socket orientation");
                go.transform.SetParent(transform, false);
                socketDirection = go.AddComponent<LineRenderer>();
                socketDirection.positionCount = 8;
                socketDirection.widthMultiplier = .004f;
                socketDirection.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                socketDirection.receiveShadows = false;
            }
            socketDirection.gameObject.SetActive(proposal.targetId != null || proposal.trackEdgeSnapped);
            if (proposal.trackEdgeSnapped)
            {
                socketDirection.positionCount = 2;
                socketDirection.widthMultiplier = .0025f;
                var railEdge =
                    proposal.socketPoint
                    + proposal.trackSide * (proposal.trackGaugeMm / 2 + proposal.railOuterOffsetMm);
                var scenicEdge =
                    proposal.candidate.Position - proposal.trackSide * (proposal.candidate.Definition.widthMm / 2);
                double guideY = RailVisual.BoardTop + .004;
                socketDirection.SetPosition(0, railEdge.Render(guideY));
                socketDirection.SetPosition(1, scenicEdge.Render(guideY));
                if (!socketMaterial)
                    socketMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"))
                    {
                        name = "Scenic socket feedback",
                    };
                socketMaterial.color = proposal.Allowed ? Palette.Accent : Palette.Fault;
                socketDirection.sharedMaterial = socketMaterial;
                return;
            }
            socketDirection.positionCount = 8;
            socketDirection.widthMultiplier = .004f;
            if (proposal.targetId == null)
                return;
            var socket = System.Linq.Enumerable.First(Model.Definition.Sockets, s => s.id == proposal.sourceSocketId);
            var p = proposal.socketPoint;
            double yaw = Model.yawRadians + socket.outwardRadians;
            var dir = new MmPoint(0, 25).Rotate(yaw);
            var side = new MmPoint(7, 0).Rotate(yaw);
            double y = RailVisual.BoardTop + (Model.baseMm + Model.Definition.heightMm + 5) / 1000;
            // Two facing chevrons identify the coincident pair and each outward orientation.
            var points = new[]
            {
                p - dir,
                p - dir * .3,
                p - dir * .55 + side,
                p - dir * .3,
                p - dir * .55 - side,
                p + dir * .55 - side,
                p + dir * .3,
                p + dir * .55 + side,
            };
            for (int i = 0; i < points.Length; i++)
                socketDirection.SetPosition(i, points[i].Render(y));
            if (!socketMaterial)
                socketMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"))
                {
                    name = "Scenic socket feedback",
                };
            socketMaterial.color = proposal.Allowed ? Palette.Accent : Palette.Fault;
            socketDirection.sharedMaterial = socketMaterial;
        }

        /// <summary>Updates preview for scenic View.</summary>
        /// <param name="p">P position in board X/Z millimetres.</param>
        /// <param name="valid">Whether valid is enabled.</param>
        public void Preview(MmPoint p, bool valid)
        {
            transform.position = p.Render(RailVisual.BoardTop);
            highlight.SetActive(!valid);
            highlightRenderer.sharedMaterial = RailVisual.Material(valid ? Palette.Accent : Palette.Fault);
        }

        /// <summary>Updates present for scenic View.</summary>
        /// <param name="selected">Whether selected is enabled.</param>
        public void Present(bool selected)
        {
            if (Model == null)
                return;
            transform.position = Model.Position.Render(RailVisual.BoardTop + Model.BaseMm / 1000);
            transform.rotation =
                Model.IsBufferStop && Model.RailMount is TrackCursor at
                    ? Quaternion.LookRotation(at.Tangent3D.Render())
                    : Quaternion.Euler(0, (float)(Model.YawRadians * 180 / Mathf.PI), 0);
            if (Model.IsSignal && displayedAspect != Model.SignalAspect)
            {
                displayedAspect = Model.SignalAspect;
                if (semaphoreArm)
                    semaphoreArm.localRotation = Quaternion.Euler(0, 0, displayedAspect == 0 ? 0 : 45);
                if (signalLamps != null)
                    for (int i = 0; i < signalLamps.Length; i++)
                        signalLamps[i].sharedMaterial = RailVisual.Material(
                            i == displayedAspect ? LitAspect[i] : LitAspect[i] * .16f
                        );
            }
            if (crossingPivots != null && displayedCrossingClosed != Model.CrossingClosed)
            {
                displayedCrossingClosed = Model.CrossingClosed;
                LevelCrossingVisual.Present(crossingPivots, Model.CrossingClosed);
            }
            if (highlight)
                highlight.SetActive(selected);
        }
    }
}
