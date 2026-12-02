using System;
using System.Collections.Generic;
using IronKnuckle.Core;
using IronKnuckle.Data;
using UnityEngine;
using UnityEngine.UI;

namespace IronKnuckle.UI
{
    /// <summary>Shared look for full-screen menu modals built at runtime.</summary>
    internal static class ModalKit
    {
        public static RectTransform Panel(Transform parent, string name, string title, Action onClose, out RectTransform body)
        {
            var root = UIThemeHelper.CreatePanel(name, parent, new Color(0.03f, 0.04f, 0.07f, 0.97f));
            UIThemeHelper.StretchFull(root.rectTransform, 28f);

            var header = UIThemeHelper.CreateText("Title", root.transform, title, 40, TextAnchor.MiddleLeft, UIThemeHelper.AccentGold);
            var hrt = header.rectTransform;
            hrt.anchorMin = new Vector2(0f, 1f);
            hrt.anchorMax = new Vector2(1f, 1f);
            hrt.pivot = new Vector2(0f, 1f);
            hrt.offsetMin = new Vector2(36f, -96f);
            hrt.offsetMax = new Vector2(-220f, -20f);

            var close = UIThemeHelper.CreateButton("Back", root.transform, "BACK", UIThemeHelper.MutedSlate, 24);
            var crt = (RectTransform)close.transform;
            crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(1f, 1f);
            crt.sizeDelta = new Vector2(170f, 64f);
            crt.anchoredPosition = new Vector2(-28f, -24f);
            close.onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlaySFX("sfx_ui_click");
                onClose?.Invoke();
            });

            var b = UIThemeHelper.CreateUIObject("Body", root.transform);
            body = (RectTransform)b.transform;
            body.anchorMin = Vector2.zero;
            body.anchorMax = Vector2.one;
            body.offsetMin = new Vector2(36f, 28f);
            body.offsetMax = new Vector2(-36f, -112f);
            return root.rectTransform;
        }

        public static InputField Input(Transform parent, string name, string placeholder, int fontSize = 28)
        {
            var bg = UIThemeHelper.CreatePanel(name, parent, new Color(0.1f, 0.13f, 0.2f, 1f));
            var field = bg.gameObject.AddComponent<InputField>();
            var text = UIThemeHelper.CreateText("Text", bg.transform, "", fontSize, TextAnchor.MiddleLeft, Color.white, FontStyle.Normal);
            UIThemeHelper.StretchFull(text.rectTransform, 14f);
            text.supportRichText = false;
            var ph = UIThemeHelper.CreateText("Placeholder", bg.transform, placeholder, fontSize, TextAnchor.MiddleLeft, new Color(1f, 1f, 1f, 0.35f), FontStyle.Italic);
            UIThemeHelper.StretchFull(ph.rectTransform, 14f);
            field.textComponent = text;
            field.placeholder = ph;
            field.targetGraphic = bg;
            return field;
        }

        public static void Size(Component c, float preferredHeight, float flexibleWidth = 1f)
        {
            var le = c.gameObject.GetComponent<LayoutElement>() ?? c.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = preferredHeight;
            le.minHeight = preferredHeight;
            le.flexibleWidth = flexibleWidth;
        }

        public static VerticalLayoutGroup Column(GameObject go, float spacing, int padding = 0)
        {
            var v = go.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = new RectOffset(padding, padding, padding, padding);
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return v;
        }

        public static HorizontalLayoutGroup Row(GameObject go, float spacing)
        {
            var h = go.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = true;
            h.childForceExpandHeight = true;
            return h;
        }
    }

    /// <summary>Quick fight venue picker: one card per arena with its mood colour and description.</summary>
    public class ArenaSelectUI : MonoBehaviour
    {
        private static readonly Color[] Mood =
        {
            new Color(0.95f, 0.68f, 0.2f),   // Steel Dome: gold broadcast lights
            new Color(0.85f, 0.35f, 0.18f),  // Rust Barn: warm bulbs and neon red
            new Color(0.35f, 0.9f, 0.4f),    // Scrap Pit: green neon
        };

        public static ArenaSelectUI Create(Transform parent)
        {
            var go = new GameObject("ArenaSelectModal", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            UIThemeHelper.StretchFull((RectTransform)go.transform);
            var ui = go.AddComponent<ArenaSelectUI>();
            ui.Build();
            go.SetActive(false);
            return ui;
        }

        private void Build()
        {
            ModalKit.Panel(transform, "Panel", "QUICK FIGHT  -  CHOOSE THE VENUE", () => gameObject.SetActive(false), out var body);
            ModalKit.Row(body.gameObject, 26f);
            for (int i = 0; i < ArenaCatalog.Count; i++)
            {
                var arena = (ArenaType)i;
                var card = UIThemeHelper.CreatePanel("Card_" + arena, body, UIThemeHelper.PanelCard);
                ModalKit.Column(card.gameObject, 18f, 26);

                var stripe = UIThemeHelper.CreatePanel("Mood", card.transform, Mood[i]);
                ModalKit.Size(stripe, 12f);

                var name = UIThemeHelper.CreateText("Name", card.transform, ArenaCatalog.DisplayName(arena), 44, TextAnchor.MiddleLeft, Mood[i]);
                ModalKit.Size(name, 70f);

                var desc = UIThemeHelper.CreateText("Desc", card.transform, ArenaCatalog.Description(arena), 24, TextAnchor.UpperLeft, new Color(0.85f, 0.9f, 0.97f), FontStyle.Normal);
                desc.horizontalOverflow = HorizontalWrapMode.Wrap;
                desc.verticalOverflow = VerticalWrapMode.Overflow;
                var dle = desc.gameObject.AddComponent<LayoutElement>();
                dle.flexibleHeight = 1f;
                dle.minHeight = 120f;

                string league = arena == ArenaType.ScrapPit ? "CAREER: ROOKIE LEAGUE" : arena == ArenaType.RustBarn ? "CAREER: CIRCUIT LEAGUE" : "CAREER: CHAMPIONSHIP";
                var tag = UIThemeHelper.CreateText("League", card.transform, league, 20, TextAnchor.MiddleLeft, new Color(1f, 1f, 1f, 0.55f));
                ModalKit.Size(tag, 34f);

                var fight = UIThemeHelper.CreateButton("Fight", card.transform, "FIGHT HERE", UIThemeHelper.AccentOrange, 30);
                ModalKit.Size(fight, 86f);
                fight.onClick.AddListener(() =>
                {
                    AudioManager.Instance?.PlaySFX("sfx_ui_click");
                    GameManager.Instance?.StartQuickSparring(arena);
                });
            }
        }

        public void Open()
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
        }
    }

    /// <summary>
    /// Online versus lobby: pick a fighter name, then host a match (shows this device's address) or find one on
    /// the local network / join by IP. The arena of the host is used for the fight.
    /// </summary>
    public class OnlineLobbyUI : MonoBehaviour
    {
        private InputField nameField;
        private InputField ipField;
        private Text statusText;
        private Text arenaLabel;
        private RectTransform hostList;
        private readonly List<GameObject> hostButtons = new List<GameObject>();
        private ArenaType hostArena = ArenaType.SteelDome;
        private float refreshTimer;
        private NetSession session;

        public static OnlineLobbyUI Create(Transform parent)
        {
            var go = new GameObject("OnlineLobbyModal", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            UIThemeHelper.StretchFull((RectTransform)go.transform);
            var ui = go.AddComponent<OnlineLobbyUI>();
            ui.Build();
            go.SetActive(false);
            return ui;
        }

        private void Build()
        {
            ModalKit.Panel(transform, "Panel", "ONLINE VERSUS", Close, out var body);
            ModalKit.Row(body.gameObject, 30f);

            // left column: identity + host
            var left = UIThemeHelper.CreatePanel("HostCol", body, UIThemeHelper.PanelCard);
            ModalKit.Column(left.gameObject, 16f, 26);
            var l1 = UIThemeHelper.CreateText("NameLbl", left.transform, "YOUR FIGHTER NAME", 22, TextAnchor.MiddleLeft, UIThemeHelper.PrimaryCyan);
            ModalKit.Size(l1, 34f);
            nameField = ModalKit.Input(left.transform, "NameField", "e.g. IRON HAMZA");
            nameField.characterLimit = 16;
            ModalKit.Size(nameField, 70f);
            nameField.onEndEdit.AddListener(SaveName);

            var l2 = UIThemeHelper.CreateText("HostLbl", left.transform, "HOST A FIGHT", 30, TextAnchor.MiddleLeft, UIThemeHelper.AccentGold);
            ModalKit.Size(l2, 52f);
            var arenaBtn = UIThemeHelper.CreateButton("ArenaBtn", left.transform, "", UIThemeHelper.MutedSlate, 24);
            arenaLabel = arenaBtn.GetComponentInChildren<Text>();
            ModalKit.Size(arenaBtn, 66f);
            arenaBtn.onClick.AddListener(() =>
            {
                hostArena = (ArenaType)(((int)hostArena + 1) % ArenaCatalog.Count);
                RefreshArenaLabel();
            });
            var host = UIThemeHelper.CreateButton("HostBtn", left.transform, "HOST MATCH", UIThemeHelper.AccentOrange, 30);
            ModalKit.Size(host, 84f);
            host.onClick.AddListener(Host);
            var hint = UIThemeHelper.CreateText("Hint", left.transform,
                "Same Wi-Fi: your friend taps FIND MATCHES.\nOver the internet: forward UDP port " + NetSession.Port + " on your router and share your public IP.",
                19, TextAnchor.UpperLeft, new Color(1f, 1f, 1f, 0.55f), FontStyle.Normal);
            hint.horizontalOverflow = HorizontalWrapMode.Wrap;
            var hle = hint.gameObject.AddComponent<LayoutElement>();
            hle.flexibleHeight = 1f;

            // right column: join
            var right = UIThemeHelper.CreatePanel("JoinCol", body, UIThemeHelper.PanelCard);
            ModalKit.Column(right.gameObject, 16f, 26);
            var r1 = UIThemeHelper.CreateText("JoinLbl", right.transform, "JOIN A FIGHT", 30, TextAnchor.MiddleLeft, UIThemeHelper.AccentGold);
            ModalKit.Size(r1, 52f);
            var find = UIThemeHelper.CreateButton("FindBtn", right.transform, "FIND MATCHES ON THIS NETWORK", UIThemeHelper.PrimaryCyan, 24);
            ModalKit.Size(find, 72f);
            find.onClick.AddListener(Find);

            var listGo = UIThemeHelper.CreateUIObject("HostList", right.transform);
            hostList = (RectTransform)listGo.transform;
            ModalKit.Column(listGo, 10f);
            var lle = listGo.AddComponent<LayoutElement>();
            lle.flexibleHeight = 1f;
            lle.minHeight = 140f;

            var ipRow = UIThemeHelper.CreateUIObject("IpRow", right.transform);
            ModalKit.Row(ipRow, 14f);
            ModalKit.Size(ipRow.GetComponent<RectTransform>(), 72f);
            ipField = ModalKit.Input(ipRow.transform, "IpField", "host IP, e.g. 192.168.1.20");
            var join = UIThemeHelper.CreateButton("JoinBtn", ipRow.transform, "JOIN", UIThemeHelper.AccentGreen, 28);
            var jle = join.gameObject.AddComponent<LayoutElement>();
            jle.preferredWidth = 180f;
            jle.flexibleWidth = 0f;
            join.onClick.AddListener(() => Join(ipField.text));

            statusText = UIThemeHelper.CreateText("Status", right.transform, "", 22, TextAnchor.MiddleLeft, Color.white, FontStyle.Normal);
            statusText.horizontalOverflow = HorizontalWrapMode.Wrap;
            ModalKit.Size(statusText, 70f);
        }

        public void Open()
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            var gm = GameManager.Instance;
            if (gm != null)
            {
                nameField.text = gm.SaveData.playerName;
                hostArena = gm.SaveData.preferredArena >= 0 ? (ArenaType)gm.SaveData.preferredArena : ArenaType.SteelDome;
            }
            RefreshArenaLabel();
            session = NetSession.Ensure();
            session.OnMatchReady -= OnMatchReady;
            session.OnMatchReady += OnMatchReady;
        }

        private void Close()
        {
            if (session != null)
            {
                session.OnMatchReady -= OnMatchReady;
                if (!session.IsConnected) session.Shutdown();
            }
            gameObject.SetActive(false);
        }

        private void RefreshArenaLabel()
        {
            if (arenaLabel != null) arenaLabel.text = "ARENA: " + ArenaCatalog.DisplayName(hostArena) + "   (tap to change)";
        }

        private void SaveName(string value)
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            gm.SaveData.playerName = (value ?? "").Trim().ToUpperInvariant();
            gm.PersistSave();
        }

        private NetLoadout Me()
        {
            SaveName(nameField.text);
            return NetLoadout.FromSave(GameManager.Instance);
        }

        private void Host()
        {
            AudioManager.Instance?.PlaySFX("sfx_ui_click");
            if (GameManager.Instance == null) return;
            session.StartHost(Me(), hostArena);
        }

        private void Find()
        {
            AudioManager.Instance?.PlaySFX("sfx_ui_click");
            if (GameManager.Instance == null) return;
            session.StartDiscovery(Me());
        }

        private void Join(string address)
        {
            AudioManager.Instance?.PlaySFX("sfx_ui_click");
            if (GameManager.Instance == null || string.IsNullOrWhiteSpace(address)) return;
            session.StartJoin(address, Me());
        }

        private void OnMatchReady()
        {
            if (session == null) return;
            session.OnMatchReady -= OnMatchReady;
            AudioManager.Instance?.PlaySFX("sfx_bell_single");
            GameManager.Instance?.StartOnlineMatch(session.Arena);
        }

        private void Update()
        {
            if (session == null) return;
            statusText.text = session.Status;

            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer > 0f) return;
            refreshTimer = 0.5f;

            foreach (var b in hostButtons) Destroy(b);
            hostButtons.Clear();
            foreach (var h in session.Discovered)
            {
                var host = h;
                var btn = UIThemeHelper.CreateButton("Host_" + h.address, hostList, $"FIGHT {h.name}  -  {ArenaCatalog.DisplayName(h.arena)}  ({h.address})", UIThemeHelper.MutedSlate, 22);
                ModalKit.Size(btn, 62f);
                btn.onClick.AddListener(() => Join(host.address));
                hostButtons.Add(btn.gameObject);
            }
        }
    }
}
