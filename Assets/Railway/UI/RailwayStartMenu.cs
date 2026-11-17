using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace ModelRailway
{
    /// <summary>Represents Railway Start Menu data and behavior.</summary>
    public sealed class RailwayStartMenu : MonoBehaviour
    {
        /// <summary>Panel Width for this railway Start Menu.</summary>
        const float PanelWidth = 640;

        /// <summary>Inner Width for this railway Start Menu.</summary>
        const float InnerWidth = 544;

        /// <summary>Ui Font for this railway Start Menu.</summary>
        public TMP_FontAsset uiFont;

        /// <summary>Stores canvas and page for railway Start Menu.</summary>
        RectTransform canvas,
            page;

        /// <summary>Feedback for this railway Start Menu.</summary>
        TMP_Text feedback;

        /// <summary>Stores back and room Back for railway Start Menu.</summary>
        Action back,
            roomBack;

        /// <summary>Room for this railway Start Menu.</summary>
        RoomDefinition room;

        /// <summary>Stores opening and embedded for railway Start Menu.</summary>
        bool opening,
            embedded;

        /// <summary>Updates start for railway Start Menu.</summary>
        void Start()
        {
            if (embedded)
                return;
            Application.runInBackground = true;
            if (!uiFont)
                uiFont = TMP_Settings.defaultFontAsset;
            var ui = new GameObject(
                "Start menu UI",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster)
            );
            canvas = (RectTransform)ui.transform;
            canvas.SetParent(transform, false);
            ui.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = ui.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 800);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var backdrop = Image(canvas, "Backdrop", 0, 0, 0, 0, Palette.Ink);
            Stretch(backdrop.rectTransform);

            var events = new GameObject(
                "Start menu EventSystem",
                typeof(EventSystem),
                typeof(InputSystemUIInputModule)
            );
            events.transform.SetParent(transform, false);
            roomBack = ShowMain;
            ShowMain();
        }

        /// <summary>Updates update for railway Start Menu.</summary>
        void Update()
        {
            if (!embedded && (Keyboard.current?.escapeKey.wasPressedThisFrame ?? false))
                GoBack();
        }

        /// <summary>Updates open New Game Wizard for railway Start Menu.</summary>
        /// <param name="font">TMP_Font Asset value supplied as font.</param>
        /// <param name="returnToPause">Action value supplied as return To Pause.</param>
        internal void OpenNewGameWizard(TMP_FontAsset font, Action returnToPause)
        {
            embedded = true;
            uiFont = font;
            canvas = (RectTransform)transform;
            roomBack = returnToPause;
            ShowRooms();
        }

        /// <summary>Updates go Back for railway Start Menu.</summary>
        internal void GoBack()
        {
            if (!opening)
                back?.Invoke();
        }

        /// <summary>Updates show Main for railway Start Menu.</summary>
        void ShowMain()
        {
            OpenPage("RailFoundary", null);
            Button(page, "New Game", 48, 146, InnerWidth, 59, ShowRooms, primary: true);
            Button(page, "Load Game", 48, 219, InnerWidth, 59, ShowSaves);
            Button(page, "Campaigns", 48, 292, InnerWidth, 59, null);
            Button(page, "Settings", 48, 365, InnerWidth, 59, null);
            Button(page, "Exit", 48, 438, InnerWidth, 59, WorkshopLaunch.Exit);
        }

        /// <summary>Updates show Rooms for railway Start Menu.</summary>
        void ShowRooms()
        {
            OpenPage("Choose a room", roomBack);
            float y = 146;
            foreach (var option in RoomDefinition.All)
            {
                Button(
                    page,
                    option.Name + "   ·   " + option.SizeLabel,
                    48,
                    y,
                    InnerWidth,
                    74,
                    () =>
                    {
                        room = option;
                        ShowBoard();
                    }
                );
                y += 87;
            }
        }

        /// <summary>Updates show Board for railway Start Menu.</summary>
        void ShowBoard()
        {
            OpenPage("Board dimensions", ShowRooms);
            Text(
                page,
                "Selected room",
                room.Name + "   ·   " + room.SizeLabel,
                48,
                112,
                InnerWidth,
                40,
                24,
                Palette.Accent
            );
            Text(page, "Board limits", room.BoardLimits, 48, 165, InnerWidth, 42, 19, Palette.Muted);
            Text(page, "Width label", "Width (mm)", 48, 229, 260, 35, 20, Palette.Paper);
            Text(page, "Depth label", "Depth (mm)", 332, 229, 260, 35, 20, Palette.Paper);
            var width = Input("Width", "1800", 48, 270);
            var depth = Input("Depth", "1200", 332, 270);
            Button(
                page,
                "Build layout",
                48,
                360,
                InnerWidth,
                59,
                () =>
                {
                    if (
                        !double.TryParse(width.text, NumberStyles.Float, CultureInfo.InvariantCulture, out double w)
                        || !double.TryParse(depth.text, NumberStyles.Float, CultureInfo.InvariantCulture, out double d)
                        || !room.FitsBoard(w, d)
                    )
                    {
                        feedback.text = "Enter dimensions within the room limits using a decimal point.";
                        return;
                    }
                    var session = new LayoutSession();
                    session.layout.Room = room;
                    session.layout.widthMm = w;
                    session.layout.depthMm = d;
                    OpenWorkshop(session);
                },
                primary: true
            );
        }

        /// <summary>Updates show Saves for railway Start Menu.</summary>
        void ShowSaves()
        {
            OpenPage("Load game", ShowMain);
            try
            {
                var saves = WorkshopLaunch.SaveStore.List();
                if (saves.Count == 0)
                {
                    Text(page, "Empty list", "No saved layouts yet.", 48, 146, InnerWidth, 55, 22, Palette.Muted);
                    return;
                }
                var content = SaveList();
                foreach (var save in saves)
                {
                    string detail =
                        !save.available ? save.error ?? "Unavailable"
                        : DateTime.TryParse(
                            save.savedAtUtc,
                            CultureInfo.InvariantCulture,
                            DateTimeStyles.AssumeUniversal,
                            out var date
                        )
                            ? date.ToLocalTime().ToString("g", CultureInfo.CurrentCulture)
                        : "Saved layout";
                    var row = Button(
                        content,
                        save.name + "\n" + detail,
                        0,
                        0,
                        InnerWidth,
                        66,
                        save.available ? () => LoadSave(save.id) : null
                    );
                    row.gameObject.AddComponent<LayoutElement>().preferredHeight = 66;
                }
            }
            catch (Exception e)
            {
                feedback.text = "Could not list saves. " + e.Message;
            }
        }

        /// <summary>Loads save.</summary>
        /// <param name="id">Stable identifier of the item to use.</param>
        void LoadSave(string id)
        {
            if (WorkshopLaunch.TryReadSave(id, out var session, out var save, out string error))
                OpenWorkshop(session, save);
            else
                feedback.text = "Could not load the layout. " + error;
        }

        /// <summary>Updates open Workshop for railway Start Menu.</summary>
        /// <param name="session">Layout session to use.</param>
        /// <param name="save">Named Layout Summary value supplied as save.</param>
        void OpenWorkshop(LayoutSession session, NamedLayoutSummary save = null)
        {
            if (opening)
                return;
            opening = true;
            try
            {
                WorkshopLaunch.Open(session, save);
            }
            catch (Exception e)
            {
                opening = false;
                feedback.text = "Could not open the workshop. " + e.Message;
            }
        }

        /// <summary>Updates open Page for railway Start Menu.</summary>
        /// <param name="heading">Text used as the heading for this operation.</param>
        /// <param name="backAction">Action value supplied as back Action.</param>
        void OpenPage(string heading, Action backAction)
        {
            EventSystem.current?.SetSelectedGameObject(null);
            if (page)
            {
                page.gameObject.SetActive(false);
                Destroy(page.gameObject);
            }
            back = backAction;
            page = Image(canvas, heading, 0, 0, PanelWidth, 626, Palette.Panel).rectTransform;
            page.anchorMin = page.anchorMax = page.pivot = new Vector2(0.5f, 0.5f);
            page.anchoredPosition = Vector2.zero;
            Image(page, "Amber rule", 48, 39, 52, 4, Palette.Accent);
            Text(page, "Title", heading, 48, 57, InnerWidth, 52, 43, Palette.Paper);
            feedback = Text(page, "Feedback", "", 48, 441, InnerWidth, 66, 18, Palette.Accent);
            feedback.textWrappingMode = TextWrappingModes.Normal;
            if (backAction != null)
                Button(page, "Back", 48, 521, 128, 52, backAction);
        }

        /// <summary>Saves list.</summary>
        /// <returns>The Save List Rect Transform returned by this operation.</returns>
        RectTransform SaveList()
        {
            var outer = Rect(page, "Saved layouts", 48, 124, InnerWidth, 308);
            var scroll = outer.gameObject.AddComponent<ScrollRect>();
            var viewport = Image(outer, "Viewport", 0, 0, 0, 0, Palette.Panel).rectTransform;
            Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Rect(viewport, "Save rows", 0, 0, 0, 0);
            content.anchorMax = Vector2.one;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 8;
            layout.childControlHeight = layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 42;
            return content;
        }

        /// <summary>Returns input from railway Start Menu.</summary>
        /// <param name="name">Text used as the name for this operation.</param>
        /// <param name="value">Text used as the value for this operation.</param>
        /// <param name="x">Numeric x supplied to this operation.</param>
        /// <param name="y">Numeric y supplied to this operation.</param>
        /// <returns>The Input TMP_Input Field returned by this operation.</returns>
        TMP_InputField Input(string name, string value, float x, float y)
        {
            var image = Image(page, name, x, y, 260, 55, Palette.Ink);
            var field = image.gameObject.AddComponent<TMP_InputField>();
            var viewport = Rect(image.rectTransform, "Text viewport", 0, 0, 0, 0);
            Stretch(viewport);
            viewport.offsetMin = new Vector2(14, 3);
            viewport.offsetMax = new Vector2(-14, -3);
            viewport.gameObject.AddComponent<RectMask2D>();
            var label = Text(viewport, "Value", "", 0, 0, 0, 0, 23, Palette.Paper);
            Stretch(label.rectTransform);
            field.targetGraphic = image;
            field.textViewport = viewport;
            field.textComponent = label;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.characterLimit = 32;
            field.text = value;
            return field;
        }

        /// <summary>Returns button from railway Start Menu.</summary>
        /// <param name="parent">Rect Transform value supplied as parent.</param>
        /// <param name="label">Text used as the label for this operation.</param>
        /// <param name="x">Numeric x supplied to this operation.</param>
        /// <param name="y">Numeric y supplied to this operation.</param>
        /// <param name="w">Numeric w supplied to this operation.</param>
        /// <param name="h">Numeric h supplied to this operation.</param>
        /// <param name="action">Action value supplied as action.</param>
        /// <param name="primary">Whether primary is enabled.</param>
        /// <returns>The Button Unity Engine.UI.Button returned by this operation.</returns>
        UnityEngine.UI.Button Button(
            RectTransform parent,
            string label,
            float x,
            float y,
            float w,
            float h,
            Action action,
            bool primary = false
        )
        {
            var image = Image(parent, label, x, y, w, h, primary ? Palette.Accent : Palette.Ink);
            var button = image.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            colors.disabledColor = new Color(1f, 1f, 1f, 0.5f);
            button.colors = colors;
            button.interactable = action != null;
            if (action != null)
                button.onClick.AddListener(() => action());
            var title = Text(
                image.rectTransform,
                "Label",
                label,
                0,
                0,
                0,
                0,
                22,
                primary ? Palette.Ink
                    : action == null ? Palette.Muted
                    : Palette.Paper
            );
            Stretch(title.rectTransform);
            title.rectTransform.offsetMin = new Vector2(18, 4);
            title.rectTransform.offsetMax = new Vector2(-18, -4);
            return button;
        }

        /// <summary>Returns text from railway Start Menu.</summary>
        /// <param name="parent">Rect Transform value supplied as parent.</param>
        /// <param name="name">Text used as the name for this operation.</param>
        /// <param name="value">Text used as the value for this operation.</param>
        /// <param name="x">Numeric x supplied to this operation.</param>
        /// <param name="y">Numeric y supplied to this operation.</param>
        /// <param name="w">Numeric w supplied to this operation.</param>
        /// <param name="h">Numeric h supplied to this operation.</param>
        /// <param name="size">Numeric size supplied to this operation.</param>
        /// <param name="color">Color value supplied as color.</param>
        /// <returns>The Text Text Mesh Pro UGUI returned by this operation.</returns>
        TextMeshProUGUI Text(
            RectTransform parent,
            string name,
            string value,
            float x,
            float y,
            float w,
            float h,
            float size,
            Color color
        )
        {
            var text = Rect(parent, name, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = uiFont;
            text.fontSize = size;
            text.color = color;
            text.text = value;
            text.richText = false;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>Returns image from railway Start Menu.</summary>
        /// <param name="parent">Rect Transform value supplied as parent.</param>
        /// <param name="name">Text used as the name for this operation.</param>
        /// <param name="x">Numeric x supplied to this operation.</param>
        /// <param name="y">Numeric y supplied to this operation.</param>
        /// <param name="w">Numeric w supplied to this operation.</param>
        /// <param name="h">Numeric h supplied to this operation.</param>
        /// <param name="color">Color value supplied as color.</param>
        /// <returns>The Image Unity Engine.UI.Image returned by this operation.</returns>
        static UnityEngine.UI.Image Image(
            RectTransform parent,
            string name,
            float x,
            float y,
            float w,
            float h,
            Color color
        )
        {
            var image = Rect(parent, name, x, y, w, h).gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = color;
            return image;
        }

        /// <summary>Returns rect from railway Start Menu.</summary>
        /// <param name="parent">Transform value supplied as parent.</param>
        /// <param name="name">Text used as the name for this operation.</param>
        /// <param name="x">Numeric x supplied to this operation.</param>
        /// <param name="y">Numeric y supplied to this operation.</param>
        /// <param name="w">Numeric w supplied to this operation.</param>
        /// <param name="h">Numeric h supplied to this operation.</param>
        /// <returns>The Rect Rect Transform returned by this operation.</returns>
        static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        /// <summary>Updates stretch for railway Start Menu.</summary>
        /// <param name="rect">Rect Transform value supplied as rect.</param>
        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
