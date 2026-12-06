using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace IronKnuckle.Core
{
    /// <summary>
    /// Keeps every UI Text in the player's language. It remembers the English text of each label, so a language
    /// switch re-translates everything instantly, and text that code rewrites every frame is translated on the fly.
    /// </summary>
    public class LocalizedUI : MonoBehaviour
    {
        private class Entry { public string source; public string shown; public bool live; }

        private static LocalizedUI instance;
        private readonly Dictionary<Text, Entry> entries = new Dictionary<Text, Entry>();
        private readonly List<Text> dead = new List<Text>();
        private readonly List<Text> liveTexts = new List<Text>();
        private float nextScan;

        /// <summary>English strings that had no translation (filled when -ikDumpText is used).</summary>
        public static readonly HashSet<string> Seen = new HashSet<string>();
        public static bool Record;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            if (instance != null) return;
            var go = new GameObject("[LocalizedUI]");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<LocalizedUI>();
            Loc.Changed += () => { if (instance != null) instance.Refresh(true); };
            SceneManager.sceneLoaded += (s, m) =>
            {
                if (instance == null) return;
                instance.nextScan = 0f;
                if (s.name == "MainMenu" || s.name == "WastelandHub") instance.BuildLanguageButton();
            };
        }

        private void LateUpdate()
        {
            for (int i = liveTexts.Count - 1; i >= 0; i--)
            {
                if (liveTexts[i] == null) { liveTexts.RemoveAt(i); continue; }
                Apply(liveTexts[i], false);
            }
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + 0.35f;
                Refresh(false);
            }
        }

        public static void RefreshNow()
        {
            if (instance != null) instance.Refresh(true);
        }

        private void Refresh(bool force)
        {
            var texts = FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < texts.Length; i++) Apply(texts[i], force);

            dead.Clear();
            foreach (var kv in entries) if (kv.Key == null) dead.Add(kv.Key);
            for (int i = 0; i < dead.Count; i++) entries.Remove(dead[i]);
        }

        private void Apply(Text t, bool force)
        {
            if (t == null) return;
            string now = t.text;
            if (string.IsNullOrEmpty(now)) return;
            if (!entries.TryGetValue(t, out var e))
            {
                e = new Entry { source = now, shown = now };
                entries[t] = e;
                force = true;
            }
            else if (now != e.shown)
            {
                e.source = now; // code rewrote the label with fresh English text
                force = true;
                if (!e.live) { e.live = true; liveTexts.Add(t); } // rewritten by code: keep it translated every frame
            }
            if (!force) return;
            string tr = Loc.T(e.source);
            if (Record && Loc.HasLetters(e.source) && tr == e.source) Seen.Add(e.source);
            e.shown = tr;
            if (t.text != tr) t.text = tr;
        }
    
        // Small "TR | EN" switch in the bottom-right corner of the menu and the open world.
        private void BuildLanguageButton()
        {
            var canvasGo = new GameObject("LanguageSwitch");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 300;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var btnGo = new GameObject("Button");
            btnGo.transform.SetParent(canvasGo.transform, false);
            var img = btnGo.AddComponent<Image>();
            img.color = new Color(0.07f, 0.08f, 0.1f, 0.88f);
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 18f);
            rt.sizeDelta = new Vector2(300f, 64f);
            var btn = btnGo.AddComponent<Button>();

            var txtGo = new GameObject("Label");
            txtGo.transform.SetParent(btnGo.transform, false);
            var txt = txtGo.AddComponent<Text>();
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.fontSize = 30;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.supportRichText = true;
            txt.raycastTarget = false;
            var trt = txt.rectTransform;
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;

            void Paint()
            {
                bool tr = Loc.IsTurkish;
                txt.text = (tr ? "<color=#FFB43C><b>TÜRKÇE</b></color>" : "<color=#9AA3AD>TÜRKÇE</color>") + "  |  " +
                           (tr ? "<color=#9AA3AD>EN</color>" : "<color=#FFB43C><b>EN</b></color>");
            }
            Paint();
            btn.onClick.AddListener(() => { Loc.Toggle(); Paint(); });
        }
    }
}
