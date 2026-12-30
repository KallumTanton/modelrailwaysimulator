# Editing the Model Railway Simulator UI

The game uses **Unity UI (uGUI)** for the interface, **TextMesh Pro (TMP)** for text and inputs, and the **Input System** for pointer and keyboard input. The project uses Unity 6000.6.6f1, uGUI 2.6.0 and Input System 1.20.0. The menus and workshop controls are built in C# when the game runs. Inspect them in Play mode, then make lasting changes in the C# that creates or updates them. [Project version](../ProjectSettings/ProjectVersion.txt) · [Package manifest](../Packages/manifest.json)

## Find a control in Unity

1. In the **Project** window, open `Assets/Railway/Scenes/Garage.unity` and press **Play** for a direct route to the workshop. To exercise the full launch flow, start from `StartMenu.unity` in the same folder and choose **New Game** or **Load Game**.
2. In the **Game** view, open the panel you want to change. Turn off **Maximize On Play** if the Game view is hiding the Hierarchy and Inspector. In the **Hierarchy**, expand **Model Railway Simulator → Workshop UI**. For the main menu, look under **Railway start menu → Start menu UI**.
3. Select the object in the Hierarchy. The **Inspector** shows its `RectTransform` (position and size) and components such as `Image`, `Button` and `TextMeshProUGUI`. Expand buttons to see their **Label** child. For a visual look at the anchors, select the object in the **Scene** view and use the **Rect Tool**.
4. Search the C# for the GameObject name or the displayed text. The first argument to the HUD's `Text` and `Button` helpers names the object in the Hierarchy. The third argument supplies the initial label. If the label changes while playing, search the relevant `Refresh...` method for assignments to `.text`, `.color` or `.interactable`.
5. Try a property in the Inspector during Play mode, record the value you like, then stop Play and write it into the corresponding C# call. Runtime objects are recreated on the next run. Let Unity finish recompiling, check the **Console**, then press **Play** again to confirm the change.

## Translate from HTML and CSS

| Web mental model | What to look for in this project |
| --- | --- |
| DOM tree and DevTools | **Hierarchy** for the GameObject tree and **Inspector** for the selected object's components. |
| Root container and viewport scaling | A screen-space overlay **Canvas** draws above the camera view. Its **Canvas Scaler** defines the relationship between design units and the Game view. |
| Absolute positioning and edge insets | **RectTransform** anchors are fractions of the parent's width and height, from bottom-left `(0, 0)` to top-right `(1, 1)`. Equal min/max anchors pin the rectangle to a point. Separated anchors let it stretch, with offsets defining the insets. The **pivot** is the point on the child used for positioning and rotation. |
| `left`, `top`, `width`, `height` | The HUD's `Rect(name, parent, x, y, w, h)` starts with top-left anchors and pivot. Positive `y` in the helper goes down because it assigns `anchoredPosition = (x, -y)`. These values are in canvas units. |
| A column with a gap and content-driven height | A **VerticalLayoutGroup** controls its immediate children. A **ContentSizeFitter** can size the container to their preferred height. A **LayoutElement** supplies a child's preferred size. Start with the parent if a child's size keeps snapping back. |
| `overflow: auto` | A **ScrollRect** moves its `Content` inside a clipped `Viewport`. The content must be taller than the viewport for vertical scrolling. |
| Styles, design tokens and state classes | C# assigns colors and text styles directly on components. `Palette` holds shared hex colors. `Button` configures hover and press tints, and refresh methods apply selected, disabled and other state-specific styles. |
| `addEventListener` | `Button.onClick.AddListener` registers a callback. `EventSystem` and `InputSystemUIInputModule` deliver input, with `GraphicRaycaster` finding UI objects under the pointer. |

The workshop uses a **1920 × 1080** reference canvas scaled by width. At a Game view width of 1280 pixels, 96 canvas units span about 64 pixels. A wider, shorter window gives the same width-based scaling but less vertical room for the dock and flyouts. The start menu uses its own **1280 × 800** reference canvas with **Expand** scaling. [HUD setup](../Assets/Railway/UI/RailwayHud.cs) · [Start menu setup](../Assets/Railway/UI/RailwayStartMenu.cs) · [Unity Canvas Scaler](https://docs.unity3d.com/Packages/com.unity.ugui@2.0/manual/script-CanvasScaler.html)

## Which file to open

The `RailwayHud.*.cs` files are parts of the same `RailwayHud` component. A builder in one file can use helpers and fields declared in another.

| On screen | File and methods |
| --- | --- |
| Main menu, New Game room and board pages, main-menu load list | [RailwayStartMenu.cs](../Assets/Railway/UI/RailwayStartMenu.cs) has `ShowMain`, `ShowRooms`, `ShowBoard`, `ShowSaves` and its own `Text`, `Button` and `Rect` helpers. [WorkshopLaunch.cs](../Assets/Railway/WorkshopLaunch.cs) hands the chosen session to the workshop scene. |
| Header, undo/redo, Export CSV, menu button, left rail and flyout frame | [RailwayHud.Desktop.cs](../Assets/Railway/UI/RailwayHud.Desktop.cs) has `BuildDesktopShell`, `DrawToolIcon`, `ScrollArea`, `FixedScrollBody` and `RefreshDesktopShell`. |
| Room and Board flyouts | [RailwayHud.Desktop.cs](../Assets/Railway/UI/RailwayHud.Desktop.cs) has `BuildRoom` for room rotation, Templates and the undo limit, and `BuildBoard` for dimensions and fitting limits. |
| Templates, Power, Rolling Stock, workshop UI helpers | [RailwayHud.cs](../Assets/Railway/UI/RailwayHud.cs) has `BuildTemplates`, `BuildPower`, `BuildStock`, `ShowTab`, `Refresh` and the common `Rect`, `Panel`, `Text`, `Button`, `Input` and `DragButton` helpers. |
| Track search, Straight/Curve/Point tabs, recent parts, construction and exact pose | [RailwayHud.Construction.cs](../Assets/Railway/UI/RailwayHud.Construction.cs) has `BuildTracks` and `RefreshCatalogue`. `RefreshCatalogue` positions search results and moves the controls beneath them. The grade toolbar also lives here. [PlacementButton.cs](../Assets/Railway/UI/PlacementButton.cs) handles starting a placement on pointer-down. |
| Elevation lift toolbar | [RailwayHud.TrackLift.cs](../Assets/Railway/UI/RailwayHud.TrackLift.cs) has `BuildLiftToolbar` and `RefreshLiftToolbar`. |
| Scenics and Landscape Canvas | [RailwayHud.Scenics.cs](../Assets/Railway/UI/RailwayHud.Scenics.cs) has the scenery categories and placement list. [RailwayHud.Landscape.cs](../Assets/Railway/UI/RailwayHud.Landscape.cs) has the terrain controls opened from Scenics. |
| Planning and Jobs | [RailwayHud.Planning.cs](../Assets/Railway/UI/RailwayHud.Planning.cs) has measurements, clearance and reports. [RailwayHud.Jobs.cs](../Assets/Railway/UI/RailwayHud.Jobs.cs) has the job list and objective display. |
| Bottom dock, controllers, point controls, camera and train follow | `BuildOperatingDock` in [RailwayHud.Desktop.cs](../Assets/Railway/UI/RailwayHud.Desktop.cs) creates the controls. `Refresh` in [RailwayHud.cs](../Assets/Railway/UI/RailwayHud.cs) updates direction, throttle and telemetry. [RotaryDial.cs](../Assets/Railway/UI/RotaryDial.cs) maps clicks and drags to throttle values. |
| Pause menu, exit choices, unsaved changes, workshop save and load dialogs | [RailwayHud.Pause.cs](../Assets/Railway/UI/RailwayHud.Pause.cs) builds the pause flow and embeds the start menu's New Game wizard. [RailwayHud.Saves.cs](../Assets/Railway/UI/RailwayHud.Saves.cs) builds the named layout dialogs. [RailwayHud.cs](../Assets/Railway/UI/RailwayHud.cs) handles the shared modal state and saved rows. |
| Colors and fonts | `Palette` in [RailVisual.cs](../Assets/Railway/Presentation/RailVisual.cs) is shared by the 2D interface and some 3D visuals. Both scenes assign the Liberation Sans SDF font to `uiFont` on their respective root components, with a TMP default fallback in code. To try a font, create a TMP Font Asset and assign it to those fields in Edit mode. |

## Try one small edit

Open the **Board** flyout and find **Board heading** under **Workshop UI → Tool flyout → Board scroll → Viewport → Content → Board content**. In `BuildBoard`, this line creates it:

```csharp
Text("Board heading", parent, "HARDWOOD BASEBOARD", 14, 0, 292, 34, 21, Palette.Accent);
```

Read the last six arguments as **left 14, top 0, width 292, height 34, font size 21, accent color**. Try changing the displayed text to `"BASEBOARD"` and the font size to `24`. Re-enter Play mode and open **Board**. Check that the heading fits and the description below it is readable. This is a local change. Editing the `Text` helper changes the default styling for many controls, and editing `Palette.Accent` affects every caller using that color.

For a behavior trace, find **Build board** in the same method. Its displayed label is **Apply board dimensions**. The callback parses the two TMP fields as doubles and calls `sim.ResizeBoard(w, d)`. Follow that method into [RailwaySimulator.Commands.cs](../Assets/Railway/RailwaySimulator.Commands.cs) for the edit itself. Keep the `sim` calls when rearranging controls so validation and undo still run. The positions used by UI layout are canvas units. Board and track measurements are authored in double millimetres.

## When you rearrange a panel

- **Rows or spacing.** Most tool flyouts use manual coordinates inside a body created by `FixedScrollBody`. If you put a control below the last row, increase that tool's body height in `BuildDesktopShell`. The workshop's saved-layout list instead lays out individual rows directly under `Content`, so use its layout spacing and row sizes.
- **Moving the rail, dock or header.** Start with `RailWidth`, `PanelWidth`, `HeaderHeight` and `DockHeight` in the desktop partial. `RefreshDesktopShell` uses them and the temporary toolbars to size the 3D camera's viewport. Open and close the flyout and try picking track near the UI edges after a shell change.
- **A control appears but a click goes through.** Check `Image.raycastTarget`, `Button.interactable` and any parent `CanvasGroup`. The HUD's `Panel` helper takes a `hit` argument and its `Button` helper enables it. Text labels opt out of raycasts. The simulator uses `IsPointerOverGameObject()` to gate world input and `InputFocused` to gate gameplay shortcuts during typing.
- **A dialog draws over the UI but the workshop still responds.** Follow the existing `OpenModal` and `CloseModal` flow. The modal shade intercepts pointer hits, the workshop CanvasGroup disables background controls, and the simulator checks modal state before running its usual input and train updates. Try both the close button and Escape after changing a dialog.
- **A label clips or a change vanishes.** Check the label's own rectangle and TMP wrapping and overflow, then check whether a refresh method rewrites the property. Preview at **1920 × 1080** and a shorter **Free Aspect** Game view. Scroll to the last row and try hover, active and disabled states on the controls you touched.

## Learn the pieces you need

1. Start with Unity Learn's practical anchors exercise. Try pinning a button to a corner and resizing the Game view, then find the same relationship in the project's **Header actions** object. [Manage screen size and anchors](https://learn.unity.com/pathway/creative-core/unit/creative-core-ui/tutorial/manage-screen-size-and-anchors)
2. Use the uGUI manual to look up Canvas components, anchors or stretching as you edit. The linked package manual is for uGUI 2.0 and covers the layout concepts used here. [Unity UI manual](https://docs.unity3d.com/Packages/com.unity.ugui@2.0/manual/index.html) · [Basic Layout](https://docs.unity3d.com/Packages/com.unity.ugui@2.0/manual/UIBasicLayout.html)
3. For scrolling and list layouts, walk through `ScrollArea` alongside Unity's documentation. [Auto Layout](https://docs.unity3d.com/Packages/com.unity.ugui@2.0/manual/UIAutoLayout.html) · [Scroll Rect](https://docs.unity3d.com/Packages/com.unity.ugui@2.0/manual/script-ScrollRect.html)
4. For font assets, clipping and inline formatting, use the TMP manual. For button states and blocked clicks, start with the Button and Canvas Group pages. [TextMesh Pro](https://docs.unity3d.com/Packages/com.unity.ugui@2.0/manual/TextMeshPro/index.html) · [Button](https://docs.unity3d.com/Packages/com.unity.ugui@2.0/manual/script-Button.html) · [Canvas Group](https://docs.unity3d.com/Packages/com.unity.ugui@2.0/manual/class-CanvasGroup.html)
