using System.Text;
using IronKnuckle.Core;
using IronKnuckle.Data;
using UnityEngine;
using UnityEngine.UI;

namespace IronKnuckle.UI
{
    public class TournamentUI : MonoBehaviour
    {
        public Button closeButton;
        public Transform cardsContainer;
        public Text detailsTitleText;
        public Text detailsBodyText;
        public Button primaryActionButton;
        public Text primaryActionLabel;
        public Button abandonButton;
        public Sprite cardSprite;
        public Sprite buttonSprite;

        private string selectedTournamentId;

        private void Start()
        {
            closeButton?.onClick.AddListener(Close);
            primaryActionButton?.onClick.AddListener(OnPrimaryAction);
            abandonButton?.onClick.AddListener(OnAbandon);
        }

        public void Open(string focusTournamentId = null)
        {
            gameObject.SetActive(true);
            var gm = GameManager.Instance;
            if (!string.IsNullOrEmpty(focusTournamentId))
            {
                selectedTournamentId = focusTournamentId;
            }
            else if (gm != null && gm.Tournaments != null && gm.Tournaments.HasActiveBracket)
            {
                selectedTournamentId = gm.SaveData.activeTournamentId;
            }
            else if (gm != null && gm.Database != null && gm.Database.tournaments.Count > 0 && string.IsNullOrEmpty(selectedTournamentId))
            {
                selectedTournamentId = gm.Database.tournaments[0].id;
            }
            Refresh();
        }

        public void Close()
        {
            AudioManager.Instance?.PlaySFX("sfx_ui_click");
            gameObject.SetActive(false);
        }

        public void Refresh()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Database == null || gm.Tournaments == null) return;

            if (cardsContainer != null)
            {
                for (int i = cardsContainer.childCount - 1; i >= 0; i--)
                    Destroy(cardsContainer.GetChild(i).gameObject);

                foreach (var t in gm.Database.tournaments)
                {
                    if (t == null) continue;
                    bool unlocked = gm.Tournaments.IsUnlocked(t);
                    bool active = gm.SaveData.activeTournamentId == t.id;
                    bool wonBefore = gm.SaveData.completedTournamentIds != null && gm.SaveData.completedTournamentIds.Contains(t.id);
                    bool selected = selectedTournamentId == t.id;

                    Color bg = active ? new Color(0.18f, 0.34f, 0.24f, 0.96f)
                        : (selected ? new Color(0.28f, 0.17f, 0.10f, 0.96f)
                            : (unlocked ? UIThemeHelper.PanelCard : new Color(0.08f, 0.06f, 0.06f, 0.92f)));

                    var card = UIThemeHelper.CreatePanel("Tourn_" + t.id, cardsContainer, bg, cardSprite);
                    card.gameObject.AddComponent<LayoutElement>().preferredHeight = 96f;
                    var outline = card.gameObject.AddComponent<Outline>();
                    outline.effectColor = selected ? UIThemeHelper.AccentOrange : (wonBefore ? UIThemeHelper.AccentGreen : UIThemeHelper.MutedSlate);
                    outline.effectDistance = selected ? new Vector2(3f, -3f) : new Vector2(1.5f, -1.5f);

                    var btn = card.gameObject.AddComponent<Button>();
                    string tid = t.id;
                    btn.onClick.AddListener(() =>
                    {
                        AudioManager.Instance?.PlaySFX("sfx_ui_click");
                        selectedTournamentId = tid;
                        Refresh();
                    });

                    var vlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
                    vlg.padding = new RectOffset(12, 12, 8, 8);
                    vlg.spacing = 4f;
                    vlg.childControlWidth = true;
                    vlg.childControlHeight = true;
                    vlg.childForceExpandWidth = true;

                    string tag = active ? " [IN PROGRESS]" : (t.isEndless ? $" [BEST STREAK: {gm.SaveData.endlessBestStreak}]" : (wonBefore ? " ★ WON" : (unlocked ? "" : $" [CH.{t.requiredChapterIndex}]")));
                    var title = UIThemeHelper.CreateText("Name", card.transform, $"{t.tournamentName}{tag}", 19, TextAnchor.MiddleLeft,
                        selected ? UIThemeHelper.AccentGold : Color.white);
                    UIThemeHelper.ConfigureTextBestFit(title, 12, 19);

                    string fee = t.entryFeeScrap > 0 ? $"FEE {t.entryFeeScrap}S" : "FREE ENTRY";
                    var subTxt = UIThemeHelper.CreateText("Sub", card.transform,
                        $"{(t.isEndless ? "ENDLESS SURVIVAL" : $"{t.bracketSize}-BOT BRACKET")}  |  {fee}  |  PRIZE +{t.prizeScrap}S / PART DROPS",
                        14, TextAnchor.MiddleLeft, new Color(0.84f, 0.78f, 0.70f));
                    UIThemeHelper.ConfigureTextBestFit(subTxt, 10, 14);
                }
            }

            RefreshSelectedDetails(gm);
        }

        private void RefreshSelectedDetails(GameManager gm)
        {
            var t = gm.Database.GetTournament(selectedTournamentId);
            if (t == null) return;

            bool unlocked = gm.Tournaments.IsUnlocked(t);
            bool hasAnyActive = gm.Tournaments.HasActiveBracket;
            bool isThisActive = hasAnyActive && gm.SaveData.activeTournamentId == t.id;

            if (detailsTitleText != null)
            {
                detailsTitleText.text = $"{t.tournamentName.ToUpperInvariant()}  —  {t.arenaTheme}";
            }

            if (detailsBodyText != null)
            {
                var sb = new StringBuilder();
                sb.AppendLine($"{t.subtitle}  (Recommended PWR {t.minPowerRecommended}+)");
                sb.AppendLine();

                if (isThisActive)
                {
                    int totalR = gm.Tournaments.GetTotalRounds(t);
                    sb.AppendLine($"ACTIVE BRACKET — ROUND {gm.SaveData.activeTournamentRound + 1}/{totalR} ({gm.Tournaments.GetRoundLabel(t, gm.SaveData.activeTournamentRound)}):");
                    for (int i = 0; i < gm.SaveData.activeTournamentSeedOpponentIds.Count; i++)
                    {
                        var opp = gm.Database.GetOpponent(gm.SaveData.activeTournamentSeedOpponentIds[i]);
                        string mark = i < gm.SaveData.activeTournamentRound ? "✔ DEFEATED" : (i == gm.SaveData.activeTournamentRound ? "▶ NEXT BOUT" : "WAITLIST");
                        sb.AppendLine($"  [{mark}] {(opp != null ? opp.fighterName : "FIGHTER")}");
                    }
                }
                else
                {
                    sb.AppendLine(t.description);
                    sb.AppendLine();
                    sb.Append("LOOT DROP POOL: ");
                    if (t.dropPartIds != null)
                    {
                        for (int i = 0; i < t.dropPartIds.Length; i++)
                        {
                            var pt = gm.Database.GetPart(t.dropPartIds[i]);
                            if (pt != null) sb.Append((i > 0 ? ", " : "") + pt.displayName);
                        }
                    }
                    if (!string.IsNullOrEmpty(t.guaranteedChampionPartId))
                    {
                        var champPt = gm.Database.GetPart(t.guaranteedChampionPartId);
                        var champSk = gm.Database.GetSkeleton(t.guaranteedChampionPartId);
                        string cname = champSk != null ? champSk.displayName : (champPt != null ? champPt.displayName : t.guaranteedChampionPartId);
                        sb.Append($"\nCHAMPION REWARD: {cname.ToUpperInvariant()}");
                    }
                }

                detailsBodyText.text = sb.ToString();
            }

            if (abandonButton != null)
                abandonButton.gameObject.SetActive(isThisActive);

            if (primaryActionButton != null)
            {
                bool canEnter = unlocked && !hasAnyActive && gm.SaveData.scrapCredits >= t.entryFeeScrap;
                primaryActionButton.interactable = isThisActive || canEnter;
                if (primaryActionLabel != null)
                {
                    if (isThisActive)
                        primaryActionLabel.text = $"FIGHT {gm.Tournaments.GetRoundLabel(t, gm.SaveData.activeTournamentRound)}!";
                    else if (!unlocked)
                        primaryActionLabel.text = $"LOCKED (STORY CH.{t.requiredChapterIndex})";
                    else if (hasAnyActive)
                        primaryActionLabel.text = "FINISH ACTIVE BRACKET FIRST";
                    else
                        primaryActionLabel.text = t.entryFeeScrap > 0 ? $"ENTER TOURNAMENT ({t.entryFeeScrap} SCRAP)" : "ENTER TOURNAMENT (FREE)";
                }
            }
        }

        private void OnPrimaryAction()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Tournaments == null) return;
            AudioManager.Instance?.PlaySFX("sfx_ui_click");

            if (gm.Tournaments.HasActiveBracket && gm.SaveData.activeTournamentId == selectedTournamentId)
            {
                gm.StartTournamentNextMatch();
                return;
            }

            if (gm.Tournaments.TryEnterTournament(selectedTournamentId))
            {
                gm.PersistSave();
                gm.StartTournamentNextMatch();
            }
        }

        private void OnAbandon()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Tournaments == null) return;
            gm.Tournaments.AbandonActiveTournament();
            gm.PersistSave();
            Refresh();
        }
    }
}
