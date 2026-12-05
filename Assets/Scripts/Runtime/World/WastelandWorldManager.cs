using System.Collections.Generic;
using IronKnuckle.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace IronKnuckle.World
{
    public class WastelandWorldManager : MonoBehaviour
    {
        public WastelandPlayerController player;
        public WastelandHUD hud;
        public List<WastelandInteractable> interactables = new List<WastelandInteractable>();
        public Vector3[] landmarkPositions;
        public string[] landmarkNames;

        private WastelandInteractable nearest;

        private void Start()
        {
            AudioManager.Instance?.PlayBGM("bgm_menu");
            var gm = GameManager.Instance;
            if (gm != null && player != null)
            {
                player.InitializeRig(gm.Database, gm.SaveData);
                if (gm.SaveData.hasSavedHubPos)
                    player.TeleportTo(new Vector3(gm.SaveData.lastHubPosX, 0f, gm.SaveData.lastHubPosZ));
            }

            if (interactables.Count == 0)
                interactables.AddRange(FindObjectsByType<WastelandInteractable>(FindObjectsSortMode.None));

            WireHUD();
            hud?.RefreshHeaderAndQuest();
        }

        private void WireHUD()
        {
            if (hud == null) return;
            hud.interactButton?.onClick.AddListener(TriggerInteractNearest);
            hud.dashBoostButton?.onClick.AddListener(() => player?.TriggerNitroBoost());
            hud.mapButton?.onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlaySFX("sfx_ui_click");
                if (hud.fastTravelModal != null) hud.fastTravelModal.SetActive(true);
            });
            hud.storyJournalButton?.onClick.AddListener(() =>
            {
                if (player != null) player.inputEnabled = false;
                hud.storyModal?.OpenStoryOverview(() =>
                {
                    if (player != null) player.inputEnabled = true;
                    hud.RefreshHeaderAndQuest();
                });
            });
            hud.workshopShortcutButton?.onClick.AddListener(() => { SaveHubPosition(); GameManager.Instance?.LoadGarage(); });
            hud.menuButton?.onClick.AddListener(() => { SaveHubPosition(); GameManager.Instance?.LoadMainMenu(); });

            if (hud.travelLandmarkButtons != null && landmarkPositions != null)
            {
                for (int i = 0; i < hud.travelLandmarkButtons.Length && i < landmarkPositions.Length; i++)
                {
                    int idx = i;
                    hud.travelLandmarkButtons[i]?.onClick.AddListener(() =>
                    {
                        AudioManager.Instance?.PlaySFX("sfx_ui_click");
                        player?.TeleportTo(landmarkPositions[idx]);
                        if (hud.fastTravelModal != null) hud.fastTravelModal.SetActive(false);
                        hud.ShowToast($"FAST TRAVELED: {(landmarkNames != null && idx < landmarkNames.Length ? landmarkNames[idx] : "SECTOR")}");
                    });
                }
            }
        }

        private void Update()
        {
            if (player == null) return;

            bool modalOpen = (hud != null) && ((hud.tournamentModal != null && hud.tournamentModal.gameObject.activeSelf)
                || (hud.storyModal != null && hud.storyModal.gameObject.activeSelf)
                || (hud.blackMarketModal != null && hud.blackMarketModal.gameObject.activeSelf)
                || (hud.undergroundModal != null && hud.undergroundModal.gameObject.activeSelf)
                || (hud.fastTravelModal != null && hud.fastTravelModal.activeSelf));
            player.inputEnabled = !modalOpen;

            if (modalOpen)
            {
                hud?.SetInteractPrompt(null);
                return;
            }

            WastelandInteractable best = null;
            float bestDist = 999f;
            Vector3 pPos = player.transform.position;

            for (int i = 0; i < interactables.Count; i++)
            {
                var item = interactables[i];
                if (item == null || !item.gameObject.activeInHierarchy) continue;
                float d = Vector3.Distance(pPos, item.transform.position);
                bool inRange = d <= item.interactRadius;
                item.SetHighlighted(inRange);
                if (inRange && d < bestDist)
                {
                    bestDist = d;
                    best = item;
                }
            }

            nearest = best;
            hud?.SetInteractPrompt(nearest);

            if (hud != null && hud.compassText != null)
            {
                hud.compassText.text = BuildCompassText(pPos);
            }

            var kb = Keyboard.current;
            if (kb != null && kb.fKey.wasPressedThisFrame && nearest != null)
            {
                TriggerInteractNearest();
            }
        }

        private string BuildCompassText(Vector3 pPos)
        {
            if (landmarkPositions == null || landmarkNames == null || landmarkPositions.Length == 0) return "WASTELAND SECTOR";
            int closest = 0;
            float bestD = 999f;
            for (int i = 0; i < landmarkPositions.Length; i++)
            {
                float d = Vector3.Distance(pPos, landmarkPositions[i]);
                if (d < bestD) { bestD = d; closest = i; }
            }
            return $"NEAREST ZONE: {landmarkNames[closest]} ({Mathf.RoundToInt(bestD)}m)";
        }

        public void TriggerInteractNearest()
        {
            if (nearest == null || GameManager.Instance == null) return;
            var gm = GameManager.Instance;
            AudioManager.Instance?.PlaySFX("sfx_ui_click");
            SaveHubPosition();

            switch (nearest.pointType)
            {
                case WastelandPointType.GarageForge:
                    gm.LoadGarage();
                    break;

                case WastelandPointType.SparringRing:
                    gm.StartQuickSparring();
                    break;

                case WastelandPointType.BlackMarketVault:
                    hud?.blackMarketModal?.Open(() =>
                    {
                        if (player != null && gm.Database != null) player.InitializeRig(gm.Database, gm.SaveData);
                        hud?.RefreshHeaderAndQuest();
                    });
                    break;

                case WastelandPointType.UndergroundStadium:
                    hud?.undergroundModal?.Open(() => hud?.RefreshHeaderAndQuest());
                    break;

                case WastelandPointType.TournamentGate:
                    hud?.tournamentModal?.Open(nearest.tournamentId);
                    break;

                case WastelandPointType.StoryNPC:
                    hud?.storyModal?.OpenNpcConversation(
                        nearest.interactableId,
                        nearest.speakerName,
                        nearest.portraitFile,
                        nearest.idleGreeting,
                        () => hud?.RefreshHeaderAndQuest());
                    break;

                case WastelandPointType.SalvageCrate:
                    if (gm.Story != null && gm.Story.TryLootCrate(nearest.interactableId, out string msg))
                    {
                        gm.PersistSave();
                        nearest.gameObject.SetActive(false);
                        AudioManager.Instance?.PlaySFX("sfx_upgrade");
                        hud?.ShowToast(msg, 3.2f);
                        hud?.RefreshHeaderAndQuest();
                    }
                    break;
            }
        }

        private void SaveHubPosition()
        {
            if (player == null || GameManager.Instance == null) return;
            GameManager.Instance.SaveData.hasSavedHubPos = true;
            GameManager.Instance.SaveData.lastHubPosX = player.transform.position.x;
            GameManager.Instance.SaveData.lastHubPosZ = player.transform.position.z;
            GameManager.Instance.PersistSave();
        }
    }
}
