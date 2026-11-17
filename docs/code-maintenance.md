# Code maintenance

## Ownership boundaries

- `Assets/Railway/Core` owns the layout model, analytic track paths, topology,
  electrical state, stock constraints, terrain, validation and persistence.
  Authoritative poses and dimensions remain double millimetres in world axes.
- `Assets/Railway/Presentation` reads Core models and creates Unity renderers.
  Float Unity coordinates are presentation values; they are never used to
  derive saved poses, route lengths or snapping results.
- `Assets/Railway/UI` builds uGUI/TMP panels and translates user input into
  simulator commands. It does not own geometry or persistence.
- `RailwaySimulator` coordinates input, transactions and the active session.
  Its partial files group workflows such as placement, editing, construction,
  elevation, planning and landscaping. Shared scene state stays on the
  component because Unity serializes and invokes it as one component.
- `LayoutPersistence` uses partial files for terrain, scenery and measurement
  records. Report construction is separated into Core report types.

Core behavior is split into services where an operation has independent rules
or state, including `PlacementValidation`, `TrackFitting`, `CouplingSystem`,
`ScenicSnapService`, `LandscapeForming` and `LandscapeClearance`. Interfaces
such as `ITrackPath3D` and `IElectricalSystem` define real substitution
boundaries. The code does not introduce extra inheritance for catalogue-only
variants.

`LayoutModel.cs` contains board bounds and reciprocal endpoint topology.
Coordinate primitives live in `Core/Geometry/PrecisionTypes.cs`, catalogue
definitions in `Core/TrackCatalogue.cs`, per-piece pose and endpoint state in
`Core/TrackModel.cs`, and direction-aware route traversal in
`Core/TrackCursor.cs`. Keep these responsibilities in their focused files
when adding related members.

## Source style and documentation

The repository pins CSharpier in `dotnet-tools.json`; `.editorconfig` sets C#
indentation and analyzer preferences. Format the runtime and Editor C# with:

```powershell
dotnet tool restore
dotnet csharpier format Assets/Railway
```

Run the source checks with:

```powershell
.\tools\Lint-Source.ps1
```

The script checks CSharpier formatting and runs `tools/SourceLint`. The linter
requires XML summaries on every non-verification type and member, `<param>`
entries for all method and indexer parameters, `<typeparam>` entries for each
generic parameter, `<returns>` on non-void methods, and `<value>` on properties
and indexers. It excludes `*Verification.cs` and `*LiveVerification.cs` from
documentation coverage. It checks a 140-column maximum across all Railway C#
files, including verification sources.

Keep comments specific to behavior and units. Document method outcomes and
boolean meanings, not just their declared types. Numeric model geometry is in
millimetres and angles are in radians unless a name explicitly says otherwise.
Do not add manufacturer product names or counterpart mappings to source code;
put those in the relevant Markdown documentation.

## Verification

Compile and run the existing verification methods in the running Unity Editor
with the Unity CLI, always passing this project's path. The methods are in
`Assets/Railway/Editor`; `docs/validation.md` records the latest results and
Editor-only checks. Do not treat a successful process connection or a rendered
frame as proof that compilation, assertions or Play-mode advancement succeeded.

Unity-generated `Library`, `Temp`, `Logs` and `Artifacts` content is ignored.
Keep generated verification captures and reports out of source control.
