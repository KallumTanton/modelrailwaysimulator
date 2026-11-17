using System;
using TMPro;
using UnityEngine;

namespace ModelRailway
{
    public sealed partial class RailwayHud
    {
        /// <summary>Cached Unity UI elements used to build and update the workshop HUD.</summary>
        GameObject pauseModal,
            exitModal,
            departureModal;

        /// <summary>New Game Wizard for this railway Hud.</summary>
        RailwayStartMenu newGameWizard;

        /// <summary>Cached Unity UI elements used to build and update the workshop HUD.</summary>
        TMP_Text pauseFeedback,
            departureFeedback;

        /// <summary>Departure for this railway Hud.</summary>
        Action departure;

        /// <summary>Builds pause Menus.</summary>
        void BuildPauseMenus()
        {
            pauseModal = PauseShade("Pause menu");
            var menu = PauseWindow(pauseModal, "Pause window", 470, 521);
            Text("Pause title", menu, "PAUSED", 24, 22, 420, 40, 30, Palette.Accent);
            Button("Resume", menu, "Resume [Esc]", 24, 78, 422, 46, CloseModal, Palette.Green);
            Button("Pause save", menu, "Save", 24, 140, 205, 46, () => SaveFromPause(OpenPauseMenu, pauseFeedback));
            Button(
                "Pause save as",
                menu,
                "Save As",
                241,
                140,
                205,
                46,
                () => OpenSaveNameDialog(OpenPauseMenu, OpenPauseMenu)
            );
            Button("Pause load", menu, "Load", 24, 198, 422, 46, OpenPauseLoad);
            Button("Pause new", menu, "New", 24, 254, 422, 46, () => ConfirmDeparture(OpenPauseNewGame));
            Button("Pause settings", menu, "Settings", 24, 310, 422, 46).interactable = false;
            Button("Pause exit", menu, "Exit", 24, 366, 422, 46, () => OpenModal(exitModal, OpenPauseMenu));
            pauseFeedback = Text("Pause feedback", menu, "", 24, 437, 422, 62, 15, Palette.Fault);

            exitModal = PauseShade("Exit choices");
            var exit = PauseWindow(exitModal, "Exit window", 470, 152);
            Button(
                "Return to Main Menu",
                exit,
                "Return to Main Menu",
                24,
                24,
                422,
                46,
                () => ConfirmDeparture(WorkshopLaunch.OpenMainMenu)
            );
            Button("Exit Game", exit, "Exit Game", 24, 82, 422, 46, () => ConfirmDeparture(WorkshopLaunch.Exit));

            departureModal = PauseShade("Unsaved changes");
            var confirm = PauseWindow(departureModal, "Unsaved changes window", 684, 222);
            Text(
                "Unsaved changes title",
                confirm,
                "Any unsaved changes will be lost",
                24,
                22,
                636,
                42,
                26,
                Palette.Paper
            );
            departureFeedback = Text("Unsaved changes feedback", confirm, "", 24, 79, 636, 46, 15, Palette.Fault);
            Button("Discard Changes", confirm, "Discard Changes", 24, 148, 202, 46, () => departure?.Invoke());
            Button(
                "Save Changes",
                confirm,
                "Save Changes",
                238,
                148,
                202,
                46,
                () => SaveFromPause(departure, departureFeedback),
                Palette.Green
            );
            Button("Cancel departure", confirm, "Cancel", 452, 148, 208, 46, CloseModal);

            var wizard = PauseShade("New game wizard");
            newGameWizard = wizard.AddComponent<RailwayStartMenu>();
        }

        /// <summary>Updates open Pause Menu for railway Hud.</summary>
        public void OpenPauseMenu()
        {
            RailwaySimulator.IsPaused = true;
            departure = null;
            saveCompleted = null;
            pauseFeedback.text = "";
            OpenModal(pauseModal);
        }

        /// <summary>Updates open Pause Load for railway Hud.</summary>
        public void OpenPauseLoad()
        {
            RailwaySimulator.IsPaused = true;
            loadLayoutsFeedback.text = "";
            OpenModal(loadLayoutsModal, OpenPauseMenu);
            RefreshSavedLayouts();
        }

        /// <summary>Updates confirm Departure for railway Hud.</summary>
        /// <param name="next">Action value supplied as next.</param>
        void ConfirmDeparture(Action next)
        {
            departure = next;
            departureFeedback.text = "";
            OpenModal(departureModal, OpenPauseMenu);
        }

        /// <summary>Saves from Pause.</summary>
        /// <param name="next">Action value supplied as next.</param>
        /// <param name="feedback">TMP_Text value supplied as feedback.</param>
        void SaveFromPause(Action next, TMP_Text feedback)
        {
            if (string.IsNullOrEmpty(sim.ActiveSaveId))
            {
                OpenSaveNameDialog(next, OpenPauseMenu);
                return;
            }
            if (sim.TrySaveActive())
                next?.Invoke();
            else
                feedback.text = sim.Message;
        }

        /// <summary>Loads from Pause.</summary>
        /// <param name="id">Stable identifier of the item to use.</param>
        void LoadFromPause(string id)
        {
            if (WorkshopLaunch.TryReadSave(id, out var session, out var save, out string error))
            {
                try
                {
                    WorkshopLaunch.Open(session, save);
                    return;
                }
                catch (Exception e)
                {
                    error = e.Message;
                }
            }
            OpenPauseMenu();
            pauseFeedback.text = "Could not load the layout. " + error;
        }

        /// <summary>Updates open Pause New Game for railway Hud.</summary>
        void OpenPauseNewGame()
        {
            newGameWizard.OpenNewGameWizard(font, OpenPauseMenu);
            OpenModal(newGameWizard.gameObject, newGameWizard.GoBack);
        }

        /// <summary>Returns pause Shade from railway Hud.</summary>
        /// <param name="name">Text used as the name for this operation.</param>
        /// <returns>The Pause Shade Game Object returned by this operation.</returns>
        GameObject PauseShade(string name)
        {
            var shade = Panel(name, canvas, 0, 0, 0, 0, new Color(0, 0, 0, 0.72f), true);
            var rect = shade.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            shade.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            shade.gameObject.SetActive(false);
            return shade.gameObject;
        }

        /// <summary>Returns pause Window from railway Hud.</summary>
        /// <param name="shade">Game Object value supplied as shade.</param>
        /// <param name="name">Text used as the name for this operation.</param>
        /// <param name="width">Numeric width supplied to this operation.</param>
        /// <param name="height">Output height of the terrain or rail surface, in millimetres.</param>
        /// <returns>The Pause Window Rect Transform returned by this operation.</returns>
        RectTransform PauseWindow(GameObject shade, string name, float width, float height)
        {
            var rect = Panel(name, shade.transform, 0, 0, width, height, Palette.Ink, true).rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            return rect;
        }
    }
}
