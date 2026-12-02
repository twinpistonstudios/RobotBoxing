using IronKnuckle.Data;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace IronKnuckle.Core
{
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        public GameDatabase Database { get; private set; }
        public PlayerSaveData SaveData { get; private set; }
        public ProgressionService Progression { get; private set; }

        public string SelectedOpponentId { get; set; }
        public bool IsQuickSparring { get; set; }
        public int QuickSparDifficultyLevel { get; set; } = 1;

        /// <summary>Venue of the next fight.</summary>
        public ArenaType SelectedArena { get; set; } = ArenaType.SteelDome;
        /// <summary>True while an online versus match is being played (see NetSession).</summary>
        public bool IsOnlineMatch { get; private set; }
        /// <summary>AI vs AI exhibition (attract mode / trailer capture): no input, no rewards.</summary>
        public static bool DemoMode { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void EnsureBootstrapped()
        {
            if (Instance == null)
            {
                var go = new GameObject("[GameManager]");
                go.AddComponent<GameManager>();
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            if (AudioManager.Instance == null)
            {
                var audioGo = new GameObject("[AudioManager]");
                audioGo.AddComponent<AudioManager>();
            }
            if (GraphicsSettingsManager.Instance == null)
            {
                var gfxGo = new GameObject("[GraphicsSettingsManager]");
                gfxGo.AddComponent<GraphicsSettingsManager>();
            }

            Database = Resources.Load<GameDatabase>("GameDatabase");
            SaveData = SaveSystem.Load();
            Progression = new ProgressionService(Database, SaveData);
            bool dirty = Progression.RefreshDailyMission();
            dirty |= GraphicsSettingsManager.UpgradeGraphicsDefaults(SaveData);
            if (dirty) SaveSystem.Save(SaveData);

            AudioManager.Instance?.SetVolumes(SaveData.sfxVolume, SaveData.bgmVolume);
            GraphicsSettingsManager.Instance?.ApplySettings(SaveData);
        }

        public void PersistSave()
        {
            SaveSystem.Save(SaveData);
        }

        public void ResetSaveData()
        {
            SaveData = SaveSystem.CreateDefaultSave();
            Progression = new ProgressionService(Database, SaveData);
            PersistSave();
        }

        public void LoadMainMenu()
        {
            Time.timeScale = 1f;
            if (IsOnlineMatch) EndOnlineSession();
            SceneManager.LoadScene("MainMenu");
        }

        public void LoadGarage()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("Garage");
        }

        public void StartCareerMatch(string opponentId)
        {
            SelectedOpponentId = opponentId;
            IsQuickSparring = false;
            IsOnlineMatch = false;
            var opp = Database != null ? Database.GetOpponent(opponentId) : null;
            SelectedArena = ArenaCatalog.ForLeague(opp != null ? opp.leagueIndex : 0);
            LoadArena(SelectedArena);
        }

        public void StartQuickSparring()
        {
            StartQuickSparring(SaveData.preferredArena >= 0 ? (ArenaType)SaveData.preferredArena : ArenaType.SteelDome);
        }

        public void StartQuickSparring(ArenaType arena)
        {
            IsQuickSparring = true;
            IsOnlineMatch = false;
            SelectedOpponentId = "";
            SelectedArena = arena;
            SaveData.preferredArena = (int)arena;
            PersistSave();
            LoadArena(arena);
        }

        /// <summary>Called by both peers once the NetSession handshake is done.</summary>
        public void StartOnlineMatch(ArenaType arena)
        {
            IsQuickSparring = true;
            IsOnlineMatch = true;
            SelectedOpponentId = "";
            SelectedArena = arena;
            LoadArena(arena);
        }

        /// <summary>Leaves an online match and closes the connection.</summary>
        public void EndOnlineSession()
        {
            IsOnlineMatch = false;
            if (NetSession.Instance != null) NetSession.Instance.Shutdown();
        }

        /// <summary>Plays the current venue again (rematch).</summary>
        public void ReloadArena()
        {
            LoadArena(SelectedArena);
        }

        public void LoadArena(ArenaType arena)
        {
            Time.timeScale = 1f;
            SelectedArena = arena;
            SceneManager.LoadScene(ArenaCatalog.SceneName(arena));
        }

        public OpponentData GetActiveOpponent()
        {
            if (Database == null) return null;
            if (!IsQuickSparring && !string.IsNullOrEmpty(SelectedOpponentId))
            {
                var opp = Database.GetOpponent(SelectedOpponentId);
                if (opp != null) return opp;
            }

            // Pick a sparring opponent matched to player's completed progress
            if (Database.opponents.Count > 0)
            {
                int idx = Mathf.Clamp(SaveData.completedOpponentIds.Count, 0, Database.opponents.Count - 1);
                return Database.opponents[idx];
            }
            return null;
        }
    }
}
