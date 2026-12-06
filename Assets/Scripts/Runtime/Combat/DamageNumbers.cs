using System.Collections.Generic;
using IronKnuckle.Core;
using UnityEngine;
using UnityEngine.UI;

namespace IronKnuckle.Combat
{
    /// <summary>Floating combat text: damage numbers and short tags (CRIT, BLOK, SAVUSTURMA...) that rise above the hit and fade out.</summary>
    public class DamageNumbers : MonoBehaviour
    {
        private class Item
        {
            public Transform t;
            public Text text;
            public float age;
            public float life;
            public Vector3 vel;
            public float baseScale;
        }

        private static DamageNumbers instance;
        private static Font font;
        private readonly List<Item> live = new List<Item>();
        private readonly Stack<Item> pool = new Stack<Item>();

        public static void Spawn(Vector3 pos, string label, Color color, float size = 1f)
        {
            if (instance == null)
            {
                var go = new GameObject("[DamageNumbers]");
                instance = go.AddComponent<DamageNumbers>();
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            instance.Add(pos, label, color, size);
        }

        private Item Take()
        {
            if (pool.Count > 0)
            {
                var it = pool.Pop();
                it.t.gameObject.SetActive(true);
                return it;
            }
            var go = new GameObject("Num");
            go.transform.SetParent(transform, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 50;
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(400f, 120f);
            var tgo = new GameObject("T");
            tgo.transform.SetParent(go.transform, false);
            var txt = tgo.AddComponent<Text>();
            txt.font = font;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
            var o = tgo.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.9f);
            o.effectDistance = new Vector2(3f, -3f);
            var trt = txt.rectTransform;
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
            return new Item { t = go.transform, text = txt };
        }

        private void Add(Vector3 pos, string label, Color color, float size)
        {
            if (live.Count > 40) return;
            var it = Take();
            it.t.position = pos + new Vector3(Random.Range(-0.25f, 0.25f), 0f, 0f);
            it.text.text = label;
            it.text.color = color;
            it.text.fontSize = Mathf.RoundToInt(64f * size);
            it.age = 0f;
            it.life = 0.9f;
            it.baseScale = 0.0075f * size;
            it.vel = new Vector3(Random.Range(-0.4f, 0.4f), 1.7f, 0f);
            it.t.localScale = Vector3.one * it.baseScale * 0.4f;
            live.Add(it);
        }

        private void LateUpdate()
        {
            var cam = Camera.main;
            float dt = Time.unscaledDeltaTime;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var it = live[i];
                it.age += dt;
                float k = it.age / it.life;
                if (k >= 1f)
                {
                    it.t.gameObject.SetActive(false);
                    pool.Push(it);
                    live.RemoveAt(i);
                    continue;
                }
                it.vel.y -= 2.2f * dt;
                it.t.position += it.vel * dt;
                float pop = k < 0.15f ? Mathf.Lerp(0.4f, 1.25f, k / 0.15f) : Mathf.Lerp(1.25f, 1f, Mathf.Clamp01((k - 0.15f) / 0.2f));
                it.t.localScale = Vector3.one * it.baseScale * pop;
                var c = it.text.color;
                c.a = k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f;
                it.text.color = c;
                if (cam != null) it.t.rotation = cam.transform.rotation;
            }
        }
    }
}
