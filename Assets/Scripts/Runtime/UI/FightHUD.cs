using System;
using System.Collections;
using IronKnuckle.Combat;
using IronKnuckle.Core;
using IronKnuckle.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace IronKnuckle.UI
{
    public class FightHUD : MonoBehaviour
    {
        [Header("Player Bars")]
        public Text playerNameText;
        public Image playerHpFill;
        public Image playerHpTrailFill;
        public Image playerStaminaFill;
        public Image playerOverdriveFill;
        public Image playerGuardFill;

        [Header("Opponent Bars")]
        public Text opponentNameText;
        public Image opponentHpFill;
        public Image opponentHpTrailFill;
        public Image opponentStaminaFill;
        public Image opponentOverdriveFill;

        [Header("Match Info & Live Telemetry")]
        public Text roundText;
        public Text timerText;
        public Text comboText;
        public Text bannerText;
        public Image dangerVignette;
        public Image rangeBadgeBg;
        public Text rangeBadgeText;
        public Image crowdHypeFill;
        public Text crowdHypeText;

        [Header("Action Buttons")]
        public Button slipLeftButton;
        public Button slipRightButton;
        public EventTrigger guardHoldTrigger;
        public Button jabButton;
        public Button hookButton;
        public Button uppercutButton;
        public Button special1Button;
        public Text special1Label;
        public Button special2Button;
        public Text special2Label;
        public Button partSignatureButton;
        public Text partSignatureLabel;
        public Image partSignatureCooldownFill;
        public Button pauseButton;
        public Button dashButton;
        public Button lockOnButton;
        public Text lockOnLabel;
        public EventTrigger hookHoldTrigger;
        public EventTrigger upperHoldTrigger;
        public Text armorIntegrityText;

        [Header("Cornerman Between-Rounds Panel")]
        public GameObject cornermanPanel;
        public Text cornermanTitleText;
        public Text cornermanTipText;
        public Text cornermanTimerText;
        public Button cornerRepairButton;
        public Button cornerOverclockButton;
        public Button cornerTuneButton;

        [Header("Overlays")]
        public GameObject rebootPanel;
        public Text rebootTimerText;
        public Image rebootProgressFill;
        public Button rebootTapButton;

        public GameObject tutorialBanner;
        public Text tutorialHintText;
        public Button skipTutorialButton;

        public GameObject pausePanel;
        public Button resumeButton;
        public Button graphicsButton;
        public Button quitToMenuButton;
        public GraphicsSettingsUI graphicsModal;

        public GameObject resultPanel;
        public Text resultTitleText;
        public Text resultStatsText;
        public Text resultRewardsText;
        public Image[] resultStars;
        public Sprite starFilled;
        public Sprite starEmpty;
        public Button rematchButton;
        public Button workshopButton;
        public Button menuButton;

        public CombatManager combatManager;
        public PlayerInputController playerInput;

        private FighterController player;
        private FighterController opponent;
        private CombatAbilityData sp1;
        private CombatAbilityData sp2;
        private Coroutine bannerRoutine;
        private Action<int> cornerCallback;

        private int tutStep;
        private bool tutActive;

        // Zero-GC cached telemetry state (only rebuild strings when integers change)
        private int cachedHd = -1, cachedTr = -1, cachedAr = -1;
        private int cachedRound = -1;
        private int cachedTimer = -1;
        private int cachedHype = -1;
        private bool cachedHypeOverload;
        private int cachedCombo = -1;
        private int cachedRangeZone = -1;
        private int cachedRangeTenths = -1;
        private int cachedLockedOn = -1;
        private int cachedSigReady = -1;

        private void Start()
        {
            if (rebootPanel != null) rebootPanel.SetActive(false);
            if (cornermanPanel != null) cornermanPanel.SetActive(false);
            if (pausePanel != null) pausePanel.SetActive(false);
            if (graphicsModal != null) graphicsModal.gameObject.SetActive(false);
            if (resultPanel != null) resultPanel.SetActive(false);
            if (tutorialBanner != null) tutorialBanner.SetActive(false);
            if (bannerText != null) bannerText.gameObject.SetActive(false);

            WireButtons();
        }

        private void WireButtons()
        {
            slipLeftButton?.onClick.AddListener(() => playerInput?.TriggerSlipLeft());
            slipRightButton?.onClick.AddListener(() => playerInput?.TriggerSlipRight());
            jabButton?.onClick.AddListener(() => playerInput?.TriggerJab());
            if (hookHoldTrigger != null)
            {
                var hd = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
                hd.callback.AddListener(_ => playerInput?.BeginCharge(PunchType.LeftHook));
                hookHoldTrigger.triggers.Add(hd);
                var hu = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
                hu.callback.AddListener(_ => playerInput?.ReleaseCharge());
                hookHoldTrigger.triggers.Add(hu);
            }
            else
            {
                hookButton?.onClick.AddListener(() => playerInput?.TriggerHookCombo());
            }
            if (upperHoldTrigger != null)
            {
                var ud = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
                ud.callback.AddListener(_ => playerInput?.BeginCharge(PunchType.Uppercut));
                upperHoldTrigger.triggers.Add(ud);
                var uu = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
                uu.callback.AddListener(_ => playerInput?.ReleaseCharge());
                upperHoldTrigger.triggers.Add(uu);
            }
            else
            {
                uppercutButton?.onClick.AddListener(() => playerInput?.TriggerUppercut());
            }
            dashButton?.onClick.AddListener(() => playerInput?.TriggerDash());
            lockOnButton?.onClick.AddListener(() =>
            {
                if (playerInput == null) return;
                bool locked = playerInput.ToggleLockOn();
                if (lockOnLabel != null) lockOnLabel.text = locked ? "LOCK: ON" : "FREE ROAM";
            });
            special1Button?.onClick.AddListener(() => playerInput?.TriggerSpecial1());
            special2Button?.onClick.AddListener(() => playerInput?.TriggerSpecial2());
            partSignatureButton?.onClick.AddListener(() => playerInput?.TriggerPartSignature());

            if (guardHoldTrigger != null)
            {
                var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
                down.callback.AddListener(_ => playerInput?.SetGuardHeld(true));
                guardHoldTrigger.triggers.Add(down);

                var up = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
                up.callback.AddListener(_ => playerInput?.SetGuardHeld(false));
                guardHoldTrigger.triggers.Add(up);
            }

            cornerRepairButton?.onClick.AddListener(() => SelectCornerTactic(0));
            cornerOverclockButton?.onClick.AddListener(() => SelectCornerTactic(1));
            cornerTuneButton?.onClick.AddListener(() => SelectCornerTactic(2));

            rebootTapButton?.onClick.AddListener(() => combatManager?.OnRebootTap());
            pauseButton?.onClick.AddListener(() => combatManager?.SetPaused(true));
            resumeButton?.onClick.AddListener(() => combatManager?.SetPaused(false));
            graphicsButton?.onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlaySFX("sfx_ui_click");
                graphicsModal?.Open();
            });
            quitToMenuButton?.onClick.AddListener(() => GameManager.Instance?.LoadMainMenu());

            rematchButton?.onClick.AddListener(() =>
            {
                Time.timeScale = 1f;
                var gm = GameManager.Instance;
                if (gm != null && gm.IsTournamentMatch && gm.Tournaments != null && gm.Tournaments.HasActiveBracket)
                    gm.StartTournamentNextMatch();
                else
                    UnityEngine.SceneManagement.SceneManager.LoadScene("Arena");
            });
            workshopButton?.onClick.AddListener(() => GameManager.Instance?.LoadGarage());
            menuButton?.onClick.AddListener(() => GameManager.Instance?.LoadMainMenu());
            skipTutorialButton?.onClick.AddListener(CompleteTutorial);
        }

        public void BindFighters(FighterController p, FighterController o, CombatAbilityData s1, CombatAbilityData s2)
        {
            player = p;
            opponent = o;
            sp1 = s1;
            sp2 = s2;

            if (playerNameText != null) playerNameText.text = p.FighterName;
            if (opponentNameText != null) opponentNameText.text = o.FighterName;

            if (special1Label != null) special1Label.text = s1 != null ? s1.displayName.ToUpperInvariant() : "NO SPECIAL";
            if (special2Label != null) special2Label.text = s2 != null ? s2.displayName.ToUpperInvariant() : "SLOT 2 EMPTY";
            if (partSignatureLabel != null)
            {
                partSignatureLabel.text = p.EquippedSignature != null
                    ? p.EquippedSignature.shortLabel.ToUpperInvariant()
                    : "NO PART SKILL";
            }
            cachedHd = cachedTr = cachedAr = cachedRound = cachedTimer = cachedHype = cachedCombo = cachedRangeZone = cachedRangeTenths = cachedLockedOn = cachedSigReady = -1;
        }

        private void Update()
        {
            if (player == null || opponent == null) return;

            float dt = Time.deltaTime;
            float pHp = player.CurrentHp / player.MaxHp;
            float oHp = opponent.CurrentHp / opponent.MaxHp;

            if (playerHpFill != null) playerHpFill.fillAmount = pHp;
            if (playerHpTrailFill != null) playerHpTrailFill.fillAmount = Mathf.Lerp(playerHpTrailFill.fillAmount, pHp, dt * 4f);
            if (playerStaminaFill != null)
            {
                playerStaminaFill.fillAmount = player.CurrentStamina / player.MaxStamina;
                playerStaminaFill.color = player.IsOverheated ? UIThemeHelper.AccentRed : UIThemeHelper.AccentGold;
            }
            if (playerOverdriveFill != null) playerOverdriveFill.fillAmount = player.Overdrive / 100f;
            if (playerGuardFill != null) playerGuardFill.fillAmount = player.GuardStability / player.MaxGuardStability;

            if (armorIntegrityText != null)
            {
                int hd = Mathf.RoundToInt(player.HeadArmor);
                int tr = Mathf.RoundToInt(player.TorsoArmor);
                int ar = Mathf.RoundToInt(player.ArmsArmor);
                if (hd != cachedHd || tr != cachedTr || ar != cachedAr)
                {
                    cachedHd = hd; cachedTr = tr; cachedAr = ar;
                    armorIntegrityText.text = $"ARMOR  HD:{hd}%  TR:{tr}%  AR:{ar}%";
                }
            }

            if (lockOnLabel != null)
            {
                int lk = player.IsLockedOn ? 1 : 0;
                if (lk != cachedLockedOn)
                {
                    cachedLockedOn = lk;
                    lockOnLabel.text = lk == 1 ? "LOCK: ON" : "FREE ROAM";
                }
            }

            if (opponentHpFill != null) opponentHpFill.fillAmount = oHp;
            if (opponentHpTrailFill != null) opponentHpTrailFill.fillAmount = Mathf.Lerp(opponentHpTrailFill.fillAmount, oHp, dt * 4f);
            if (opponentStaminaFill != null) opponentStaminaFill.fillAmount = opponent.CurrentStamina / opponent.MaxStamina;
            if (opponentOverdriveFill != null) opponentOverdriveFill.fillAmount = opponent.Overdrive / 100f;

            if (special1Button != null)
                special1Button.interactable = sp1 != null && player.Overdrive >= sp1.overdriveCost;
            if (special2Button != null)
                special2Button.interactable = sp2 != null && player.Overdrive >= sp2.overdriveCost;

            if (partSignatureButton != null)
            {
                var sig = player.EquippedSignature;
                bool canSig = player.CanUsePartSignature();
                partSignatureButton.interactable = canSig;
                if (partSignatureCooldownFill != null && sig != null && sig.cooldown > 0.1f)
                {
                    partSignatureCooldownFill.fillAmount = 1f - Mathf.Clamp01(player.SignatureCooldownRemaining / sig.cooldown);
                }
                int sigState = canSig ? 1 : (sig == null ? 0 : 2);
                if (partSignatureLabel != null && sigState != cachedSigReady)
                {
                    cachedSigReady = sigState;
                    partSignatureLabel.text = sig == null
                        ? "NO PART SKILL"
                        : (player.SignatureCooldownRemaining > 0.1f
                            ? $"{sig.shortLabel} ({Mathf.CeilToInt(player.SignatureCooldownRemaining)}s)"
                            : $"{sig.shortLabel} [R]");
                }
                else if (sig != null && player.SignatureCooldownRemaining > 0.1f && partSignatureLabel != null)
                {
                    int sec = Mathf.CeilToInt(player.SignatureCooldownRemaining);
                    if (sec != cachedSigReady - 10)
                    {
                        cachedSigReady = 10 + sec;
                        partSignatureLabel.text = $"{sig.shortLabel} ({sec}s)";
                    }
                }
            }

            if (combatManager != null)
            {
                if (roundText != null && combatManager.CurrentRound != cachedRound)
                {
                    cachedRound = combatManager.CurrentRound;
                    roundText.text = $"ROUND {cachedRound}/3";
                }
                if (timerText != null)
                {
                    int tSec = Mathf.CeilToInt(combatManager.RoundTimer);
                    if (tSec != cachedTimer)
                    {
                        cachedTimer = tSec;
                        timerText.text = tSec.ToString("00");
                    }
                }

                bool overload = combatManager.IsHypeOverload;
                int hypeInt = Mathf.RoundToInt(combatManager.CrowdHype);
                if (crowdHypeFill != null)
                {
                    crowdHypeFill.fillAmount = combatManager.CrowdHype / 100f;
                    crowdHypeFill.color = overload ? UIThemeHelper.AccentGold : UIThemeHelper.PrimaryCyan;
                }
                if (crowdHypeText != null && (hypeInt != cachedHype || overload != cachedHypeOverload))
                {
                    cachedHype = hypeInt;
                    cachedHypeOverload = overload;
                    crowdHypeText.text = overload
                        ? "★ HYPE OVERLOAD! (+35% STAM)"
                        : $"CROWD HYPE {hypeInt}%";
                    crowdHypeText.color = overload ? UIThemeHelper.AccentGold : Color.white;
                }
            }

            if (rangeBadgeText != null)
            {
                float d = player.DistanceToOpponent;
                int tenths = Mathf.RoundToInt(d * 10f);
                int zone = d < 1.50f ? 0 : (d <= 2.20f ? 1 : (d <= 2.65f ? 2 : 3));
                if (zone != cachedRangeZone || tenths != cachedRangeTenths)
                {
                    cachedRangeZone = zone;
                    cachedRangeTenths = tenths;
                    if (zone == 0)
                    {
                        rangeBadgeText.text = $"INSIDE POCKET ({d:0.0}m)";
                        rangeBadgeText.color = UIThemeHelper.AccentOrange;
                    }
                    else if (zone == 1)
                    {
                        rangeBadgeText.text = $"★ SWEET SPOT +18% ({d:0.0}m)";
                        rangeBadgeText.color = UIThemeHelper.AccentGold;
                    }
                    else if (zone == 2)
                    {
                        rangeBadgeText.text = $"STRIKE RANGE ({d:0.0}m)";
                        rangeBadgeText.color = UIThemeHelper.PrimaryCyan;
                    }
                    else
                    {
                        rangeBadgeText.text = $"OUT OF RANGE ({d:0.0}m)";
                        rangeBadgeText.color = new Color(0.65f, 0.72f, 0.82f);
                    }
                }
            }

            if (dangerVignette != null)
            {
                if (pHp < 0.28f && pHp > 0.001f)
                {
                    float pulse = Mathf.Lerp(0.18f, 0.48f, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7f));
                    dangerVignette.color = new Color(0.95f, 0.08f, 0.12f, pulse);
                }
                else
                {
                    dangerVignette.color = new Color(0.95f, 0.08f, 0.12f, 0f);
                }
            }

            if (comboText != null && player.ComboCount != cachedCombo)
            {
                cachedCombo = player.ComboCount;
                comboText.gameObject.SetActive(cachedCombo >= 2);
                if (cachedCombo >= 2) comboText.text = $"{cachedCombo}x COMBO!";
            }
        }

        public void ShowCornermanPanel(int completedRound, string tip, Action<int> onSelected)
        {
            if (cornermanPanel == null) return;
            cornerCallback = onSelected;
            cornermanPanel.SetActive(true);
            if (cornermanTitleText != null)
                cornermanTitleText.text = $"ROUND {completedRound} CORNERMAN PIT-STOP — CHOOSE TACTIC";
            if (cornermanTipText != null)
                cornermanTipText.text = tip;
        }

        public void UpdateCornermanTimer(int secondsLeft)
        {
            if (cornermanTimerText != null)
                cornermanTimerText.text = $"NEXT ROUND IN {secondsLeft}s";
        }

        public void HideCornermanPanel()
        {
            if (cornermanPanel != null) cornermanPanel.SetActive(false);
            cornerCallback = null;
        }

        private void SelectCornerTactic(int index)
        {
            AudioManager.Instance?.PlaySFX("sfx_upgrade");
            var cb = cornerCallback;
            HideCornermanPanel();
            cb?.Invoke(index);
        }

        public void ShowBanner(string message, float duration)
        {
            if (bannerText == null) return;
            if (bannerRoutine != null) StopCoroutine(bannerRoutine);
            bannerRoutine = StartCoroutine(BannerCoroutine(message, duration));
        }

        private IEnumerator BannerCoroutine(string msg, float dur)
        {
            bannerText.gameObject.SetActive(true);
            bannerText.text = msg;
            yield return new WaitForSecondsRealtime(dur);
            bannerText.gameObject.SetActive(false);
            bannerRoutine = null;
        }

        public void ShowRebootPanel(bool show, float progress)
        {
            if (rebootPanel != null) rebootPanel.SetActive(show);
            if (rebootProgressFill != null) rebootProgressFill.fillAmount = progress;
        }

        public void UpdateRebootTimer(int countLeft, float progress)
        {
            if (rebootTimerText != null) rebootTimerText.text = $"SYSTEM DOWN! TAP REBOOT! ({countLeft})";
            if (rebootProgressFill != null) rebootProgressFill.fillAmount = progress;
        }

        public void ShowPausePanel(bool show)
        {
            if (pausePanel != null) pausePanel.SetActive(show);
        }

        public void ShowResultPanel(bool won, bool byKO, int stars, int scrap, int shards)
        {
            var summary = new ProgressionService.MatchRewardSummary
            {
                scrapEarned = scrap,
                shardsEarned = shards
            };
            ShowResultPanel(won, byKO, stars, summary, null);
        }

        public void ShowResultPanel(bool won, bool byKO, int stars, ProgressionService.MatchRewardSummary summary, MatchFightStats stats = null)
        {
            if (resultPanel == null) return;
            resultPanel.SetActive(true);
            if (resultTitleText != null)
            {
                resultTitleText.text = won ? (byKO ? "KNOCKOUT VICTORY!" : "VICTORY BY DECISION!") : "DEFEATED!";
                resultTitleText.color = won ? UIThemeHelper.AccentGold : UIThemeHelper.AccentRed;
            }
            if (resultStatsText != null)
            {
                if (stats != null)
                {
                    int acc = stats.punchesThrown > 0 ? Mathf.RoundToInt(100f * stats.punchesLanded / stats.punchesThrown) : 0;
                    string cards = string.IsNullOrEmpty(stats.roundScoreSummary) ? "" : $"\nSCORECARD: {stats.roundScoreSummary}";
                    resultStatsText.text = $"PUNCHES {stats.punchesLanded}/{stats.punchesThrown} ({acc}%)  |  MAX COMBO {stats.maxCombo}x  |  DAMAGE {stats.damageDealt}\n"
                        + $"COUNTERS {stats.countersLanded}  |  PARRIES {stats.parriesLanded}  |  SWEET SPOTS {stats.sweetSpotsLanded}  |  FINISHERS {stats.comboFinishersLanded}{cards}";
                }
                else
                {
                    resultStatsText.text = "";
                }
            }
            if (resultRewardsText != null)
            {
                string line1 = $"+{summary.scrapEarned} SCRAP   |   +{summary.shardsEarned} SHARDS   |   +{summary.xpEarned} PILOT XP";
                string extra = "";
                if (summary.leveledUp)
                    extra += $"\n★ PILOT RANK UP! NOW LV.{summary.newPilotLevel} ({ProgressionService.GetPilotTitle(summary.newPilotLevel)}) ★";
                if (!string.IsNullOrEmpty(summary.salvageHeadline))
                    extra += $"\n{summary.salvageHeadline}";
                resultRewardsText.text = line1 + extra;
            }
            if (resultStars != null)
            {
                for (int i = 0; i < resultStars.Length; i++)
                {
                    resultStars[i].sprite = (i < stars) ? starFilled : starEmpty;
                }
            }
            if (rematchButton != null)
            {
                var lbl = rematchButton.GetComponentInChildren<Text>();
                var gm = GameManager.Instance;
                if (lbl != null)
                {
                    bool nextBracket = gm != null && gm.IsTournamentMatch && gm.Tournaments != null && gm.Tournaments.HasActiveBracket;
                    lbl.text = nextBracket ? (gm.IsEndlessMatch ? "NEXT WAVE" : "NEXT BOUT") : "REMATCH";
                }
            }
        }

        public void StartOnboardingTutorial(PlayerInputController input)
        {
            if (tutorialBanner == null || input == null) return;
            tutActive = true;
            tutStep = 0;
            tutorialBanner.SetActive(true);
            UpdateTutorialPrompt();
            input.OnPlayerActionPerformed += HandleTutorialAction;
        }

        private void HandleTutorialAction(string action)
        {
            if (!tutActive) return;
            if (tutStep == 0 && (action == "JAB" || action == "CROSS")) { tutStep = 1; UpdateTutorialPrompt(); }
            else if (tutStep == 1 && (action == "HOOK" || action == "UPPER")) { tutStep = 2; UpdateTutorialPrompt(); }
            else if (tutStep == 2 && (action == "SLIP" || action == "GUARD")) { CompleteTutorial(); }
        }

        private void UpdateTutorialPrompt()
        {
            if (tutorialHintText == null) return;
            switch (tutStep)
            {
                case 0:
                    tutorialHintText.text = "TIP 1/3: MOVE into the SWEET SPOT (+18%) and tap JAB to throw 1-2 combos!";
                    break;
                case 1:
                    tutorialHintText.text = "TIP 2/3: Chain JAB -> JAB -> HOOK or UPPER for a Combo Finisher!";
                    break;
                case 2:
                    tutorialHintText.text = "TIP 3/3: HOLD GUARD to Parry or tap SLIP L/R to dodge & COUNTER!";
                    break;
            }
        }

        private void CompleteTutorial()
        {
            tutActive = false;
            if (playerInput != null) playerInput.OnPlayerActionPerformed -= HandleTutorialAction;
            if (tutorialBanner != null) tutorialBanner.SetActive(false);
            if (GameManager.Instance != null)
            {
                GameManager.Instance.SaveData.tutorialCompleted = true;
                GameManager.Instance.PersistSave();
            }
        }
    }
}
