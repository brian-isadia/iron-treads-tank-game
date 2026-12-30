using UnityEngine;
using UnityEngine.EventSystems;

namespace IronTreads.Runtime.Input
{
    /// <summary>
    /// Responsive mobile on-screen virtual joystick for dual-stick tank control
    /// (Left stick: hull movement, Right stick: turret aim + optional edge auto-fire).
    /// </summary>
    public sealed class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [Header("UI References")]
        public RectTransform background;
        public RectTransform handle;

        [Header("Tuning")]
        [Range(0.02f, 0.35f)] public float deadzone = 0.12f;
        [Range(0.5f, 1.0f)] public float handleRange = 0.85f;
        [Range(0.6f, 0.98f)] public float autoFireMagnitudeThreshold = 0.84f;
        public bool enableEdgeAutoFire;

        private Vector2 _rawInput;
        private bool _isPressed;

        public Vector2 Value => _rawInput;
        public bool IsPressed => _isPressed;
        public bool IsAutoFireActive => enableEdgeAutoFire && _isPressed && _rawInput.magnitude >= autoFireMagnitudeThreshold;

        private void Awake()
        {
            if (background == null)
            {
                background = GetComponent<RectTransform>();
            }
        }

        private void OnDisable()
        {
            ResetStick();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _isPressed = true;
            OnDrag(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (background == null)
            {
                return;
            }

            Vector2 localPoint;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                background,
                eventData.position,
                eventData.pressEventCamera,
                out localPoint))
            {
                return;
            }

            Vector2 radius = background.sizeDelta * 0.5f;
            float maxRadius = Mathf.Max(1f, Mathf.Min(radius.x, radius.y));
            Vector2 normalized = localPoint / maxRadius;

            float mag = normalized.magnitude;
            if (mag > 1f)
            {
                normalized /= mag;
                mag = 1f;
            }

            if (mag < deadzone)
            {
                _rawInput = Vector2.zero;
            }
            else
            {
                float remapped = (mag - deadzone) / (1f - deadzone);
                _rawInput = normalized.normalized * Mathf.Clamp01(remapped);
            }

            if (handle != null)
            {
                handle.anchoredPosition = _rawInput * (maxRadius * handleRange);
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            ResetStick();
        }

        public void ResetStick()
        {
            _isPressed = false;
            _rawInput = Vector2.zero;
            if (handle != null)
            {
                handle.anchoredPosition = Vector2.zero;
            }
        }
    }
}
