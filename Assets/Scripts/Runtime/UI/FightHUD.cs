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

        [Header("Match Info")]
        public Text roundText;
        public Text timerText;
        public Text comboText;
        public Text bannerText;

        [Header("Action Buttons")]
        public Button slipLeftButton;
        public Button slipRightButton;
        public EventTrigger guardHoldTrigger;
        public Button jabButton;
        public Button crossButton;
        public Button hookButton;
        public Button dodgeButton;
        public VirtualJoystick moveJoystick;
        public GameObject combatControlsRoot;
        public Text opponentTitleText;
        public Text resultSubtitleText;
        public Button uppercutButton;
        public Button special1Button;
        public Text special1Label;
        public Button special2Button;
        public Text special2Label;
        public Button pauseButton;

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

        private int tutStep;
        private bool tutActive;

        private void Start()
        {
            if (rebootPanel != null) rebootPanel.SetActive(false);
            if (pausePanel != null) pausePanel.SetActive(false);
            if (graphicsModal != null) graphicsModal.gameObject.SetActive(false);
            if (resultPanel != null) resultPanel.SetActive(false);
            if (tutorialBanner != null) tutorialBanner.SetActive(false);
            if (bannerText != null) bannerText.gameObject.SetActive(false);

            WireButtons();
            BuildCameraButton();
        }

        private void WireButtons()
        {
            slipLeftButton?.onClick.AddListener(() => playerInput?.TriggerSlipLeft());
            slipRightButton?.onClick.AddListener(() => playerInput?.TriggerSlipRight());
            jabButton?.onClick.AddListener(() => playerInput?.TriggerJab());
            crossButton?.onClick.AddListener(() => playerInput?.TriggerCross());
            hookButton?.onClick.AddListener(() => playerInput?.TriggerHook());
            dodgeButton?.onClick.AddListener(() => playerInput?.TriggerDodge());
            uppercutButton?.onClick.AddListener(() => playerInput?.TriggerUppercut());
            special1Button?.onClick.AddListener(() => playerInput?.TriggerSpecial1());
            special2Button?.onClick.AddListener(() => playerInput?.TriggerSpecial2());

            if (guardHoldTrigger != null)
            {
                var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
                down.callback.AddListener(_ => playerInput?.SetGuardHeld(true));
                guardHoldTrigger.triggers.Add(down);

                var up = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
                up.callback.AddListener(_ => playerInput?.SetGuardHeld(false));
                guardHoldTrigger.triggers.Add(up);

                // Releasing the finger outside the button must also drop the guard.
                var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
                exit.callback.AddListener(_ => playerInput?.SetGuardHeld(false));
                guardHoldTrigger.triggers.Add(exit);
            }

            rebootTapButton?.onClick.AddListener(() => combatManager?.OnRebootTap());
            pauseButton?.onClick.AddListener(() =>
            {
                if (combatManager != null && !combatManager.MatchOver) combatManager.SetPaused(true);
            });
            resumeButton?.onClick.AddListener(() => combatManager?.SetPaused(false));
            graphicsButton?.onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlaySFX("sfx_ui_click");
                graphicsModal?.Open();
            });
            quitToMenuButton?.onClick.AddListener(() =>
            {
                Time.timeScale = 1f;
                if (GameManager.Instance != null) GameManager.Instance.LoadMainMenu();
                else UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
            });

            rematchButton?.onClick.AddListener(() =>
            {
                Time.timeScale = 1f;
                if (GameManager.Instance != null && !GameManager.Instance.IsOnlineMatch) GameManager.Instance.ReloadArena();
                else if (GameManager.Instance != null) GameManager.Instance.LoadMainMenu();
                else UnityEngine.SceneManagement.SceneManager.LoadScene("Arena");
            });
            workshopButton?.onClick.AddListener(() => { Time.timeScale = 1f; GameManager.Instance?.LoadGarage(); });
            menuButton?.onClick.AddListener(() => { Time.timeScale = 1f; GameManager.Instance?.LoadMainMenu(); });
            skipTutorialButton?.onClick.AddListener(CompleteTutorial);
        }

        public void BindFighters(FighterController p, FighterController o, CombatAbilityData s1, CombatAbilityData s2, string opponentTitle = null)
        {
            if (p == null || o == null) return;
            if (opponentTitleText != null)
            {
                opponentTitleText.text = string.IsNullOrEmpty(opponentTitle) ? "" : opponentTitle.ToUpperInvariant();
            }
            if (playerInput != null && moveJoystick != null && playerInput.moveJoystick == null)
            {
                playerInput.moveJoystick = moveJoystick;
            }
            player = p;
            opponent = o;
            sp1 = s1;
            sp2 = s2;

            if (playerNameText != null) playerNameText.text = p.FighterName;
            if (opponentNameText != null) opponentNameText.text = o.FighterName;

            if (special1Label != null) special1Label.text = s1 != null ? s1.displayName.ToUpperInvariant() : "NO SPECIAL";
            if (special2Label != null) special2Label.text = s2 != null ? s2.displayName.ToUpperInvariant() : "SLOT 2 EMPTY";
        }

        private void Update()
        {
            if (player == null || opponent == null) return;

            float pHp = player.CurrentHp / player.MaxHp;
            float oHp = opponent.CurrentHp / opponent.MaxHp;

            if (playerHpFill != null) playerHpFill.fillAmount = pHp;
            if (playerHpTrailFill != null) playerHpTrailFill.fillAmount = Mathf.Lerp(playerHpTrailFill.fillAmount, pHp, Time.deltaTime * 4f);
            if (playerStaminaFill != null)
            {
                playerStaminaFill.fillAmount = player.CurrentStamina / player.MaxStamina;
                playerStaminaFill.color = player.IsOverheated ? UIThemeHelper.AccentRed : UIThemeHelper.AccentGold;
            }
            if (playerOverdriveFill != null) playerOverdriveFill.fillAmount = player.Overdrive / 100f;
            if (playerGuardFill != null) playerGuardFill.fillAmount = player.GuardStability / player.MaxGuardStability;

            if (opponentHpFill != null) opponentHpFill.fillAmount = oHp;
            if (opponentHpTrailFill != null) opponentHpTrailFill.fillAmount = Mathf.Lerp(opponentHpTrailFill.fillAmount, oHp, Time.deltaTime * 4f);
            if (opponentStaminaFill != null) opponentStaminaFill.fillAmount = opponent.CurrentStamina / opponent.MaxStamina;
            if (opponentOverdriveFill != null) opponentOverdriveFill.fillAmount = opponent.Overdrive / 100f;

            if (special1Button != null)
                special1Button.interactable = sp1 != null && player.Overdrive >= sp1.overdriveCost;
            if (special2Button != null)
                special2Button.interactable = sp2 != null && player.Overdrive >= sp2.overdriveCost;

            if (combatManager != null)
            {
                if (roundText != null) roundText.text = $"ROUND {combatManager.CurrentRound}/3";
                if (timerText != null) timerText.text = Mathf.CeilToInt(combatManager.RoundTimer).ToString("00");
            }

            if (comboText != null)
            {
                comboText.gameObject.SetActive(player.ComboCount >= 2);
                comboText.text = $"{player.ComboCount}x COMBO!";
            }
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

        public void SetCombatControlsVisible(bool visible) => SetCombatControlsVisible(visible, true);

        /// <param name="endTutorial">False while a cinematic temporarily hides the controls.</param>
        public void SetCombatControlsVisible(bool visible, bool endTutorial)
        {
            if (combatControlsRoot != null) combatControlsRoot.SetActive(visible);
            if (pauseButton != null) pauseButton.gameObject.SetActive(visible);
            if (cameraButton != null) cameraButton.gameObject.SetActive(visible);
            if (rebootPanel != null && !visible) rebootPanel.SetActive(false);
            if (!visible && endTutorial && tutActive) CompleteTutorial();
        }

        // ------------------------------------------------------------------ intro name cards

        private GameObject fighterCard;
        private Text fighterCardName;
        private Text fighterCardInfo;
        private Image fighterCardStripe;
        private Button cameraButton;

        /// <summary>Big broadcast-style name card shown during the intro cinematic (null hides it).</summary>
        public void ShowFighterCard(FighterController f, bool isPlayer)
        {
            if (f == null)
            {
                if (fighterCard != null) fighterCard.SetActive(false);
                return;
            }
            if (fighterCard == null) BuildFighterCard();
            fighterCard.SetActive(true);
            var rt = (RectTransform)fighterCard.transform;
            // player card bottom-left, opponent card top-right
            rt.anchorMin = rt.anchorMax = isPlayer ? new Vector2(0f, 0f) : new Vector2(1f, 1f);
            rt.pivot = isPlayer ? new Vector2(0f, 0f) : new Vector2(1f, 1f);
            rt.anchoredPosition = isPlayer ? new Vector2(60f, 70f) : new Vector2(-60f, -170f);
            fighterCardStripe.color = isPlayer ? UIThemeHelper.PrimaryCyan : UIThemeHelper.AccentRed;
            fighterCardName.text = f.FighterName;
            fighterCardName.alignment = isPlayer ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
            fighterCardInfo.alignment = fighterCardName.alignment;
            var st = f.Stats;
            fighterCardInfo.text = $"HP {Mathf.RoundToInt(st.maxHp)}   ATK {Mathf.RoundToInt(st.attack)}   DEF {Mathf.RoundToInt(st.defense)}   SPD {Mathf.RoundToInt(st.speed)}   PWR {st.ComputePowerRating()}";
            AudioManager.Instance?.PlaySFX("sfx_whoosh", 0.8f);
        }

        private void BuildFighterCard()
        {
            fighterCard = UIThemeHelper.CreateUIObject("FighterCard", transform);
            var rt = (RectTransform)fighterCard.transform;
            rt.sizeDelta = new Vector2(820f, 150f);
            var bg = fighterCard.AddComponent<Image>();
            bg.color = new Color(0.03f, 0.04f, 0.07f, 0.82f);
            bg.raycastTarget = false;

            fighterCardStripe = UIThemeHelper.CreatePanel("Stripe", fighterCard.transform, UIThemeHelper.PrimaryCyan);
            var srt = fighterCardStripe.rectTransform;
            srt.anchorMin = new Vector2(0f, 0f);
            srt.anchorMax = new Vector2(1f, 0f);
            srt.pivot = new Vector2(0.5f, 0f);
            srt.sizeDelta = new Vector2(0f, 8f);
            fighterCardStripe.raycastTarget = false;

            fighterCardName = UIThemeHelper.CreateText("Name", fighterCard.transform, "", 64, TextAnchor.MiddleLeft, Color.white);
            var nrt = fighterCardName.rectTransform;
            nrt.anchorMin = new Vector2(0f, 0.38f);
            nrt.anchorMax = new Vector2(1f, 1f);
            nrt.offsetMin = new Vector2(28f, 0f);
            nrt.offsetMax = new Vector2(-28f, 0f);
            fighterCardName.horizontalOverflow = HorizontalWrapMode.Overflow;
            fighterCardName.raycastTarget = false;

            fighterCardInfo = UIThemeHelper.CreateText("Info", fighterCard.transform, "", 24, TextAnchor.MiddleLeft, UIThemeHelper.AccentGold);
            var irt = fighterCardInfo.rectTransform;
            irt.anchorMin = new Vector2(0f, 0.06f);
            irt.anchorMax = new Vector2(1f, 0.4f);
            irt.offsetMin = new Vector2(28f, 0f);
            irt.offsetMax = new Vector2(-28f, 0f);
            fighterCardInfo.horizontalOverflow = HorizontalWrapMode.Overflow;
            fighterCardInfo.raycastTarget = false;
            fighterCard.SetActive(false);
        }

        private void BuildCameraButton()
        {
            // Small "CAM" toggle under the pause button: corner view <-> ringside broadcast view.
            cameraButton = UIThemeHelper.CreateButton("CameraBtn", pauseButton != null ? pauseButton.transform.parent : transform, "CAM", UIThemeHelper.MutedSlate, 22);
            var rt = (RectTransform)cameraButton.transform;
            if (pauseButton != null)
            {
                var prt = (RectTransform)pauseButton.transform;
                rt.anchorMin = prt.anchorMin;
                rt.anchorMax = prt.anchorMax;
                rt.pivot = prt.pivot;
                rt.sizeDelta = new Vector2(Mathf.Max(96f, prt.sizeDelta.x), Mathf.Max(56f, prt.sizeDelta.y * 0.8f));
                rt.anchoredPosition = prt.anchoredPosition + new Vector2(0f, -prt.sizeDelta.y - 14f);
            }
            else
            {
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
                rt.sizeDelta = new Vector2(110f, 56f);
                rt.anchoredPosition = new Vector2(0f, -220f);
            }
            cameraButton.onClick.AddListener(() => combatManager?.CycleCameraView());
        }

        public void ShowResultPanel(bool won, bool byKO, int stars, int scrap, int shards, bool unlockedNext = false)
        {
            if (resultPanel == null) return;
            resultPanel.SetActive(true);
            if (pausePanel != null) pausePanel.SetActive(false);
            if (resultSubtitleText != null)
            {
                resultSubtitleText.text = won
                    ? (unlockedNext ? "NEW OPPONENT UNLOCKED IN THE LEAGUE!" : "Upgrade your bot in the workshop and keep climbing.")
                    : "Tip: keep your guard up, slip the heavy shots and counter while they recover.";
            }
            if (resultTitleText != null)
            {
                resultTitleText.text = won ? (byKO ? "KNOCKOUT VICTORY!" : "VICTORY BY DECISION!") : "DEFEATED!";
                resultTitleText.color = won ? UIThemeHelper.AccentGold : UIThemeHelper.AccentRed;
            }
            if (resultRewardsText != null)
            {
                resultRewardsText.text = $"+{scrap} SCRAP CREDITS    |    +{shards} GEAR SHARDS";
            }
            if (resultStars != null)
            {
                for (int i = 0; i < resultStars.Length; i++)
                {
                    if (resultStars[i] == null) continue;
                    if (starFilled != null && starEmpty != null) resultStars[i].sprite = (i < stars) ? starFilled : starEmpty;
                    resultStars[i].color = i < stars ? UIThemeHelper.AccentGold : new Color(1f, 1f, 1f, 0.18f);
                }
            }
        }

        /// <summary>Puts the rival's parting line on top of the result subtitle.</summary>
        public void SetResultQuote(string speaker, string text)
        {
            if (resultSubtitleText == null || string.IsNullOrEmpty(text)) return;
            string who = string.IsNullOrEmpty(speaker) ? "" : "<b>" + speaker + ":</b> ";
            resultSubtitleText.text = who + "\"" + text + "\"\n" + resultSubtitleText.text;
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
            bool advance =
                (tutStep == 0 && action == "MOVE") ||
                (tutStep == 1 && (action == "JAB" || action == "CROSS")) ||
                (tutStep == 2 && (action == "HOOK" || action == "UPPER")) ||
                (tutStep == 3 && (action == "SLIP" || action == "GUARD"));
            if (!advance) return;
            tutStep++;
            if (tutStep >= 4) CompleteTutorial();
            else UpdateTutorialPrompt();
        }

        private void UpdateTutorialPrompt()
        {
            if (tutorialHintText == null) return;
            switch (tutStep)
            {
                case 0:
                    tutorialHintText.text = "1/4  Drag the JOYSTICK (bottom-left) or use WASD to move around the ring.";
                    break;
                case 1:
                    tutorialHintText.text = "2/4  Get close and tap JAB / CROSS (J / K) for quick straight punches.";
                    break;
                case 2:
                    tutorialHintText.text = "3/4  HOOK and UPPER (U, O / I) hit harder but cost more stamina.";
                    break;
                default:
                    tutorialHintText.text = "4/4  HOLD GUARD (Space) to block, or DODGE (Q / E) and counter while they recover.";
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
