using System;
using UnityEngine;

namespace ModelRailway.Editor
{
    public static class NamedLayoutLiveVerification
    {
        static int checks;

        static void Check(bool ok, string message)
        {
            checks++;
            if (!ok)
                throw new Exception("Named layout dialogs: " + message);
        }

        public static string Dialogs()
        {
            checks = 0;
            var sim = UnityEngine.Object.FindAnyObjectByType<RailwaySimulator>();
            var hud = sim.GetComponent<RailwayHud>();
            Check(Application.isPlaying, "Play mode required");
            sim.Save();
            Check(hud.ModalOpen, "First save opens the naming dialog");
            Check(
                hud.transform.Find("Workshop UI/Save layout modal")?.gameObject.activeSelf == true,
                "Save dialog is visible above the workshop"
            );
            hud.CloseModal();
            Check(!hud.ModalOpen, "Save dialog cancels cleanly");
            sim.Load();
            Check(hud.ModalOpen, "Load opens the saved layouts list");
            Check(
                hud.transform.Find("Workshop UI/Load layouts modal")?.gameObject.activeSelf == true,
                "Load dialog is visible above the workshop"
            );
            hud.CloseModal();
            Check(
                hud.transform.Find("Workshop UI/Pause menu")?.gameObject.activeSelf == true,
                "Load returns to the pause menu"
            );
            hud.CloseModal();
            Check(!hud.ModalOpen && !RailwaySimulator.IsPaused, "Closing pause resumes the workshop");
            return "PASS: " + checks + " live named-save dialog assertions.";
        }
    }
}
