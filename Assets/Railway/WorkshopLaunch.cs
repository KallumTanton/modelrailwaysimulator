using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ModelRailway
{
    public static class WorkshopLaunch
    {
        public const string StartMenuScene = "Assets/Railway/Scenes/StartMenu.unity";
        public const string WorkshopScene = "Assets/Railway/Scenes/Garage.unity";
        public static string LegacySavePath => Path.Combine(Application.persistentDataPath, "Layouts", "garage-layout.json");
        public static string NamedSavesPath => Path.Combine(Application.persistentDataPath, "Layouts", "SavedLayouts");
        public static NamedLayoutStore SaveStore => new NamedLayoutStore(NamedSavesPath, LegacySavePath);

        static LayoutSession pendingSession;
        static NamedLayoutSummary pendingSave;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetPending()
        {
            pendingSession = null;
            pendingSave = null;
        }

        public static bool TryReadSave(string id, out LayoutSession session, out NamedLayoutSummary save, out string error)
        {
            session = null;
            save = null;
            try
            {
                if (!SaveStore.TryLoad(id, out save, out string json, out error)) return false;
                session = LayoutPersistence.Deserialize(json);
                foreach (var controller in session.controllers) controller.direction = TravelDirection.Off;
                return true;
            }
            catch (Exception e)
            {
                error = e.Message;
                return false;
            }
        }

        public static void Open(LayoutSession session, NamedLayoutSummary save = null)
        {
            if (!Application.CanStreamedLevelBeLoaded(WorkshopScene))
                throw new InvalidOperationException("The workshop scene is unavailable.");
            pendingSession = session;
            pendingSave = save;
            try { SceneManager.LoadScene(WorkshopScene); }
            catch { ResetPending(); throw; }
        }

        public static bool TryTake(out LayoutSession session, out NamedLayoutSummary save)
        {
            session = pendingSession;
            save = pendingSave;
            ResetPending();
            return session != null;
        }

        public static void OpenMainMenu() => SceneManager.LoadScene(StartMenuScene);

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
