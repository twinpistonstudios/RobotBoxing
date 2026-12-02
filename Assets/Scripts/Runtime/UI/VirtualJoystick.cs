using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace IronKnuckle.UI
{
    /// <summary>
    /// Floating on-screen thumbstick. Put it on a (transparent) touch zone Image; the base appears
    /// where the finger lands and the knob follows the finger. Works alongside other on-screen buttons
    /// because every touch is routed separately by the EventSystem.
    /// </summary>
    public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform baseRect;
        public RectTransform knobRect;
        [Tooltip("Knob travel in canvas units.")]
        public float radius = 110f;
        [Range(0f, 0.5f)] public float deadZone = 0.12f;
        [Tooltip("If true the stick re-centres where the finger first touches the zone.")]
        public bool floating = true;

        public Vector2 Value { get; private set; }
        public bool IsHeld => activePointerId != int.MinValue;

        private RectTransform zoneRect;
        private Canvas canvas;
        private Vector2 restAnchoredPos;
        private int activePointerId = int.MinValue;
        private CanvasGroup baseGroup;

        private void Awake()
        {
            zoneRect = transform as RectTransform;
            canvas = GetComponentInParent<Canvas>();
            if (baseRect != null)
            {
                restAnchoredPos = baseRect.anchoredPosition;
                baseGroup = baseRect.GetComponent<CanvasGroup>();
                if (baseGroup == null) baseGroup = baseRect.gameObject.AddComponent<CanvasGroup>();
                baseGroup.blocksRaycasts = false;
                baseGroup.alpha = 0.55f;
            }
        }

        private void OnDisable()
        {
            Release();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (activePointerId != int.MinValue) return;
            activePointerId = eventData.pointerId;

            if (floating && baseRect != null && zoneRect != null &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(zoneRect, eventData.position, eventData.pressEventCamera, out var local))
            {
                // The base is a direct child of the zone, so its localPosition lives in the
                // same space as the zone-local touch point.
                baseRect.localPosition = new Vector3(local.x, local.y, 0f);
            }
            if (baseGroup != null) baseGroup.alpha = 1f;
            UpdateKnob(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != activePointerId) return;
            UpdateKnob(eventData);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != activePointerId) return;
            Release();
        }

        private void UpdateKnob(PointerEventData eventData)
        {
            if (baseRect == null) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(baseRect, eventData.position, eventData.pressEventCamera, out var local))
                return;

            float scaledRadius = Mathf.Max(1f, radius);
            Vector2 clamped = Vector2.ClampMagnitude(local, scaledRadius);
            if (knobRect != null) knobRect.anchoredPosition = clamped;

            Vector2 v = clamped / scaledRadius;
            float m = v.magnitude;
            Value = m < deadZone ? Vector2.zero : v.normalized * Mathf.InverseLerp(deadZone, 1f, m);
        }

        private void Release()
        {
            activePointerId = int.MinValue;
            Value = Vector2.zero;
            if (knobRect != null) knobRect.anchoredPosition = Vector2.zero;
            if (baseRect != null)
            {
                if (floating) baseRect.anchoredPosition = restAnchoredPos;
                if (baseGroup != null) baseGroup.alpha = 0.55f;
            }
        }
    }
}
