using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace IronKnuckle.UI
{
    public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform background;
        public RectTransform handle;
        public Image directionGlow;
        public Image outerRing;
        public float maxRadius = 64f;
        public float deadzone = 0.12f;

        public Vector2 Direction { get; private set; }
        public bool IsDragging { get; private set; }

        private Vector2 targetHandlePos;

        public void OnPointerDown(PointerEventData eventData)
        {
            IsDragging = true;
            UpdateJoystick(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!IsDragging) IsDragging = true;
            UpdateJoystick(eventData);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            ResetJoystick();
        }

        private void OnDisable()
        {
            ResetJoystick();
        }

        private void Update()
        {
            if (!IsDragging && handle != null && handle.anchoredPosition.sqrMagnitude > 0.25f)
            {
                handle.anchoredPosition = Vector2.Lerp(handle.anchoredPosition, Vector2.zero, Time.unscaledDeltaTime * 18f);
            }
        }

        private void UpdateJoystick(PointerEventData eventData)
        {
            if (background == null) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(background, eventData.position, eventData.pressEventCamera, out Vector2 localPoint))
                return;

            float radius = maxRadius > 1f ? maxRadius : Mathf.Max(40f, background.rect.width * 0.4f);
            Vector2 clamped = Vector2.ClampMagnitude(localPoint, radius);
            Vector2 rawDir = clamped / radius;
            float mag = rawDir.magnitude;

            if (mag < deadzone)
            {
                Direction = Vector2.zero;
            }
            else
            {
                float remapped = Mathf.Clamp01((mag - deadzone) / (1f - deadzone));
                Direction = (rawDir / mag) * remapped;
            }

            targetHandlePos = clamped;
            if (handle != null) handle.anchoredPosition = clamped;

            if (directionGlow != null)
            {
                float alpha = mag > deadzone ? Mathf.Lerp(0.25f, 0.92f, mag) : 0f;
                directionGlow.color = new Color(1f, 0.62f, 0.16f, alpha);
                if (mag > 0.05f)
                {
                    float angle = Mathf.Atan2(-rawDir.x, rawDir.y) * Mathf.Rad2Deg;
                    directionGlow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
                }
            }
        }

        private void ResetJoystick()
        {
            IsDragging = false;
            Direction = Vector2.zero;
            targetHandlePos = Vector2.zero;
            if (handle != null) handle.anchoredPosition = Vector2.zero;
            if (directionGlow != null) directionGlow.color = new Color(1f, 0.62f, 0.16f, 0f);
        }
    }
}
