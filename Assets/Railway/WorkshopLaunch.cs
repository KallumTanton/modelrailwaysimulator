using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ModelRailway
{
    /// <summary>Represents Workshop Launch data and behavior.</summary>
    public static class WorkshopLaunch
    {
        /// <summary>Start Menu Scene for this workshop Launch.</summary>
        public const string StartMenuScene = "Assets/Railway/Scenes/StartMenu.unity";

        /// <summary>Workshop Scene for this workshop Launch.</summary>
        public const string WorkshopScene = "Assets/Railway/Scenes/Garage.unity";

        /// <summary>Gets legacy Save Path for workshop Launch.</summary>
        /// <value>Legacy Save Path for workshop Launch.</value>
        public static string LegacySavePath =>
            Path.Combine(Application.persistentDataPath, "Layouts", "garage-layout.json");

        /// <summary>Gets named Saves Path for workshop Launch.</summary>
        /// <value>Named Saves Path for workshop Launch.</value>
        public static string NamedSavesPath => Path.Combine(Application.persistentDataPath, "Layouts", "SavedLayouts");

        /// <summary>Gets save Store for workshop Launch.</summary>
        /// <value>Save Store for workshop Launch.</value>
        public static NamedLayoutStore SaveStore => new NamedLayoutStore(NamedSavesPath, LegacySavePath);

        /// <summary>Pending Session for this workshop Launch.</summary>
        static LayoutSession pendingSession;

        /// <summary>Pending Save for this workshop Launch.</summary>
        static NamedLayoutSummary pendingSave;

        /// <summary>Resets pending.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetPending()
        {
            pendingSession = null;
            pendingSave = null;
        }

        /// <summary>Attempts to read Save.</summary>
        /// <param name="id">Stable identifier of the item to use.</param>
        /// <param name="session">Output Layout Session stored in session.</param>
        /// <param name="save">Output Named Layout Summary stored in save.</param>
        /// <param name="error">Output validation failure detail, or null when validation succeeds.</param>
        /// <returns>True when read Save succeeds; otherwise false.</returns>
        public static bool TryReadSave(
            string id,
            out LayoutSession session,
            out NamedLayoutSummary save,
            out string error
        )
        {
            session = null;
            save = null;
            try
            {
                if (!SaveStore.TryLoad(id, out save, out string json, out error))
                    return false;
                session = LayoutPersistence.Deserialize(json);
                foreach (var controller in session.controllers)
                    controller.direction = TravelDirection.Off;
                return true;
            }
            catch (Exception e)
            {
                error = e.Message;
                return false;
            }
        }

        /// <summary>Updates open for workshop Launch.</summary>
        /// <param name="session">Layout session to use.</param>
        /// <param name="save">Named Layout Summary value supplied as save.</param>
        public static void Open(LayoutSession session, NamedLayoutSummary save = null)
        {
            if (!Application.CanStreamedLevelBeLoaded(WorkshopScene))
                throw new InvalidOperationException("The workshop scene is unavailable.");
            pendingSession = session;
            pendingSave = save;
            try
            {
                SceneManager.LoadScene(WorkshopScene);
            }
            catch
            {
                ResetPending();
                throw;
            }
        }

        /// <summary>Attempts to take.</summary>
        /// <param name="session">Output Layout Session stored in session.</param>
        /// <param name="save">Output Named Layout Summary stored in save.</param>
        /// <returns>True when take succeeds; otherwise false.</returns>
        public static bool TryTake(out LayoutSession session, out NamedLayoutSummary save)
        {
            session = pendingSession;
            save = pendingSave;
            ResetPending();
            return session != null;
        }

        /// <summary>Updates open Main Menu for workshop Launch.</summary>
        public static void OpenMainMenu() => SceneManager.LoadScene(StartMenuScene);

        /// <summary>Updates exit for workshop Launch.</summary>
        public static void Exit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
