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
        public TournamentService Tournaments { get; private set; }
        public StoryService Story { get; private set; }

        public string SelectedOpponentId { get; set; }
        public bool IsQuickSparring { get; set; }
        public bool IsTournamentMatch { get; set; }
        public bool IsEndlessMatch { get; set; }
        public ArenaTheme SelectedArenaTheme { get; set; } = ArenaTheme.RustpitCage;
        public int QuickSparDifficultyLevel { get; set; } = 1;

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
            RebuildServices();

            AudioManager.Instance?.SetVolumes(SaveData.sfxVolume, SaveData.bgmVolume);
            GraphicsSettingsManager.Instance?.ApplySettings(SaveData);
        }

        private void RebuildServices()
        {
            Progression = new ProgressionService(Database, SaveData);
            Tournaments = new TournamentService(Database, SaveData);
            Story = new StoryService(Database, SaveData, Progression);
        }

        public void PersistSave()
        {
            SaveSystem.Save(SaveData);
        }

        public void ResetSaveData()
        {
            SaveData = SaveSystem.CreateDefaultSave();
            RebuildServices();
            PersistSave();
        }

        public void LoadMainMenu()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("MainMenu");
        }

        public void LoadWastelandHub()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("WastelandHub");
        }

        public void LoadGarage()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("Garage");
        }

        public void StartCareerMatch(string opponentId, ArenaTheme theme = ArenaTheme.RustpitCage)
        {
            SelectedOpponentId = opponentId;
            IsQuickSparring = false;
            IsTournamentMatch = false;
            IsEndlessMatch = false;
            var opp = Database != null ? Database.GetOpponent(opponentId) : null;
            SelectedArenaTheme = opp != null ? (ArenaTheme)Mathf.Clamp(opp.leagueIndex, 0, 3) : theme;
            Time.timeScale = 1f;
            SceneManager.LoadScene("Arena");
        }

        public void StartQuickSparring(ArenaTheme theme = ArenaTheme.RustpitCage)
        {
            IsQuickSparring = true;
            IsTournamentMatch = false;
            IsEndlessMatch = false;
            SelectedOpponentId = "";
            SelectedArenaTheme = theme;
            Time.timeScale = 1f;
            SceneManager.LoadScene("Arena");
        }

        public bool StartTournamentNextMatch()
        {
            if (Tournaments == null || !Tournaments.HasActiveBracket) return false;
            var t = Tournaments.GetActiveTournament();
            var opp = Tournaments.GetCurrentBracketOpponent();
            if (t == null || opp == null) return false;

            SelectedOpponentId = opp.id;
            IsQuickSparring = false;
            IsTournamentMatch = true;
            IsEndlessMatch = t.isEndless;
            SelectedArenaTheme = t.arenaTheme;
            Time.timeScale = 1f;
            SceneManager.LoadScene("Arena");
            return true;
        }

        public OpponentData GetActiveOpponent()
        {
            if (Database == null) return null;
            if (!IsQuickSparring && !string.IsNullOrEmpty(SelectedOpponentId))
            {
                var opp = Database.GetOpponent(SelectedOpponentId);
                if (opp != null) return opp;
            }

            if (Database.opponents.Count > 0)
            {
                int idx = Mathf.Clamp(SaveData.completedOpponentIds.Count, 0, Database.opponents.Count - 1);
                return Database.opponents[idx];
            }
            return null;
        }
    }
}
