using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ModelRailway
{
    public sealed partial class RailwayHud
    {
        /// <summary>Builds named Save Dialogs.</summary>
        void BuildNamedSaveDialogs()
        {
            var saveShade = Panel("Save layout modal", canvas, 0, 0, 0, 0, new Color(0, 0, 0, 0.72f), true);
            saveNameModal = saveShade.gameObject;
            saveShade.rectTransform.anchorMin = Vector2.zero;
            saveShade.rectTransform.anchorMax = Vector2.one;
            saveShade.rectTransform.offsetMin = saveShade.rectTransform.offsetMax = Vector2.zero;
            saveNameModal.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            var saveWindow = Panel(
                "Save layout window",
                saveNameModal.transform,
                0,
                0,
                740,
                350,
                Palette.Ink,
                true
            ).rectTransform;
            saveWindow.anchorMin = saveWindow.anchorMax = new Vector2(0.5f, 0.5f);
            saveWindow.pivot = new Vector2(0.5f, 0.5f);
            saveWindow.anchoredPosition = Vector2.zero;
            Text("Save layout title", saveWindow, "SAVE LAYOUT", 24, 20, 500, 34, 25, Palette.Accent);
            Button("Cancel save layout", saveWindow, "Cancel [Esc]", 588, 20, 128, 36, CloseModal);
            Text(
                "Save layout instructions",
                saveWindow,
                "Give this layout a name.",
                24,
                68,
                692,
                48,
                15,
                Palette.Muted
            );
            Text("Layout name label", saveWindow, "LAYOUT NAME", 24, 126, 692, 24, 13, Palette.Accent);
            saveNameInput = Input("Layout name", saveWindow, "", 24, 158, 692);
            saveNameFeedback = Text("Save layout feedback", saveWindow, "", 24, 208, 692, 42, 14, Palette.Fault);
            Button("Confirm save layout", saveWindow, "Save layout", 24, 278, 332, 42, CommitSaveName, Palette.Green);
            Button("Cancel save layout footer", saveWindow, "Cancel", 384, 278, 332, 42, CloseModal);
            saveNameModal.SetActive(false);

            var loadShade = Panel("Load layouts modal", canvas, 0, 0, 0, 0, new Color(0, 0, 0, 0.72f), true);
            loadLayoutsModal = loadShade.gameObject;
            loadShade.rectTransform.anchorMin = Vector2.zero;
            loadShade.rectTransform.anchorMax = Vector2.one;
            loadShade.rectTransform.offsetMin = loadShade.rectTransform.offsetMax = Vector2.zero;
            loadLayoutsModal.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            var loadWindow = Panel(
                "Load layouts window",
                loadLayoutsModal.transform,
                0,
                0,
                800,
                650,
                Palette.Ink,
                true
            ).rectTransform;
            loadWindow.anchorMin = loadWindow.anchorMax = new Vector2(0.5f, 0.5f);
            loadWindow.pivot = new Vector2(0.5f, 0.5f);
            loadWindow.anchoredPosition = Vector2.zero;
            Text("Load layouts title", loadWindow, "LOAD A LAYOUT", 24, 20, 560, 34, 25, Palette.Accent);
            Button("Close load layouts", loadWindow, "Close [Esc]", 648, 20, 128, 36, CloseModal);
            Text(
                "Load layouts instructions",
                loadWindow,
                "Select a saved layout to open.",
                24,
                64,
                752,
                34,
                15,
                Palette.Muted
            );
            var scroll = ScrollArea("Saved layouts scroll", loadWindow, 108);
            var scrollRect = (RectTransform)scroll.transform;
            scrollRect.anchorMin = scrollRect.anchorMax = new Vector2(0, 1);
            scrollRect.pivot = new Vector2(0, 1);
            scrollRect.anchoredPosition = new Vector2(24, -106);
            scrollRect.sizeDelta = new Vector2(752, 458);
            savedLayoutsContent = scroll.content;
            var rows = savedLayoutsContent.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
            rows.spacing = 8;
            rows.padding = new RectOffset(2, 8, 2, 8);
            loadLayoutsFeedback = Text("Load layouts feedback", loadWindow, "", 24, 574, 752, 44, 14, Palette.Fault);
            loadLayoutsModal.SetActive(false);
        }
    }
}
