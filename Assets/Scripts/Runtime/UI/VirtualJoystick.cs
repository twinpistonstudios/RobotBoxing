using UnityEngine;
using UnityEngine.EventSystems;

namespace IronKnuckle.UI
{
    public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform background;
        public RectTransform handle;
        public float maxRadius = 64f;

        public Vector2 Direction { get; private set; }
        public bool IsDragging { get; private set; }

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

        private void UpdateJoystick(PointerEventData eventData)
        {
            if (background == null) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(background, eventData.position, eventData.pressEventCamera, out Vector2 localPoint))
                return;

            float radius = maxRadius > 1f ? maxRadius : Mathf.Max(40f, background.rect.width * 0.4f);
            Vector2 clamped = Vector2.ClampMagnitude(localPoint, radius);
            Direction = clamped / radius;
            if (handle != null) handle.anchoredPosition = clamped;
        }

        private void ResetJoystick()
        {
            IsDragging = false;
            Direction = Vector2.zero;
            if (handle != null) handle.anchoredPosition = Vector2.zero;
        }
    }
}
