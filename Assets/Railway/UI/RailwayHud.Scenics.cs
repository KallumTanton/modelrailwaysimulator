using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ModelRailway
{
    public sealed partial class RailwayHud
    {
        /// <summary>Cached Unity UI elements used to build and update the workshop HUD.</summary>
        RectTransform scenicCategories,
            scenicPickerContent;

        /// <summary>Scenic Picker Scroll for this railway Hud.</summary>
        UnityEngine.UI.ScrollRect scenicPickerScroll;

        /// <summary>Scenic Picker Title for this railway Hud.</summary>
        TMP_Text scenicPickerTitle;

        /// <summary>Active Scenic Category for this railway Hud.</summary>
        string activeScenicCategory;

        /// <summary>Builds scenics.</summary>
        /// <param name="parent">Transform value supplied as parent.</param>
        void BuildScenics(Transform parent)
        {
            scenicCategories = Rect("Scenic category page", parent, 0, 0, 320, 560);
            Text("Scenics heading", scenicCategories, "SCENIC OBJECTS", 14, 0, 292, 32, 23, Palette.Accent);
            Text(
                "Scenics description",
                scenicCategories,
                "Choose a category, then drag an object onto the board.",
                14,
                38,
                292,
                40,
                14,
                Palette.Muted
            );
            int row = 0;
            foreach (string category in ScenicCatalogue.Categories)
            {
                string chosen = category;
                Button(
                    "Scenic category " + category,
                    scenicCategories,
                    category,
                    14,
                    88 + row * 56,
                    292,
                    46,
                    () => ShowScenicCategory(chosen),
                    Palette.Panel
                );
                row++;
            }
            Button(
                "Landscape Canvas",
                scenicCategories,
                "Landscape Canvas",
                14,
                484,
                292,
                34,
                ShowLandscape,
                Palette.Green
            );
            Button(
                "Scenic snap help",
                scenicCategories,
                "Platform socket placement help",
                14,
                522,
                292,
                34,
                () =>
                    sim.SetMessage(
                        "Socket proposals capture within 80 mm; amber is ready, red is rejected. "
                            + "High ramp ends join straight platforms. Q/R rotates; Esc cancels."
                    ),
                Palette.Panel
            );

            var picker = Rect("Scenic object page", parent, 0, 0, 320, 560);
            Button("Back to scenic categories", picker, "‹  Categories", 14, 0, 128, 34, ShowScenicCategories);
            scenicPickerTitle = Text("Scenic category title", picker, "", 14, 42, 292, 28, 19, Palette.Accent);
            scenicPickerScroll = ScrollArea("Scenic objects scroll", picker, 78);
            scenicPickerContent = FixedScrollBody(scenicPickerScroll, "Scenic objects", 320, 520);
            picker.gameObject.SetActive(false);
        }

        /// <summary>Updates show Scenic Category for railway Hud.</summary>
        /// <param name="category">Text used as the category for this operation.</param>
        void ShowScenicCategory(string category)
        {
            activeScenicCategory = category;
            scenicPickerTitle.text = category.ToUpperInvariant();
            foreach (Transform child in scenicPickerContent)
                Destroy(child.gameObject);
            int row = 0;
            foreach (var definition in ScenicCatalogue.Objects.Where(o => o.category == category))
            {
                var button = Button(
                    "Scenic object " + definition.id,
                    scenicPickerContent,
                    definition.label + "\n<size=12>" + definition.widthMm + " × " + definition.lengthMm + " mm</size>",
                    14,
                    row * 58,
                    292,
                    52,
                    null
                );
                button.GetComponentInChildren<TMP_Text>().fontSize = 15;
                var placement = button.gameObject.AddComponent<PlacementButton>();
                string id = definition.id;
                placement.begin = () =>
                {
                    EventSystem.current?.SetSelectedGameObject(null);
                    sim.BeginScenic(id);
                };
                row++;
            }
            scenicPickerContent.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(520, row * 58));
            scenicCategories.gameObject.SetActive(false);
            scenicPickerScroll.transform.parent.gameObject.SetActive(true);
            scenicPickerScroll.verticalNormalizedPosition = 1;
        }

        /// <summary>Updates show Scenic Categories for railway Hud.</summary>
        void ShowScenicCategories()
        {
            scenicPickerScroll.transform.parent.gameObject.SetActive(false);
            scenicCategories.gameObject.SetActive(true);
            activeScenicCategory = null;
        }
    }
}
