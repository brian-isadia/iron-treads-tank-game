using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace IronTreads.Runtime.UI
{
    /// <summary>
    /// Simple touch hold-button forwarding pressed/released state to the mobile Fire action.
    /// </summary>
    public sealed class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public event Action<bool> HoldStateChanged;

        private bool _isHeld;

        public void OnPointerDown(PointerEventData eventData)
        {
            SetHeld(true);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            SetHeld(false);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            SetHeld(false);
        }

        private void OnDisable()
        {
            SetHeld(false);
        }

        private void SetHeld(bool held)
        {
            if (_isHeld == held)
            {
                return;
            }

            _isHeld = held;
            HoldStateChanged?.Invoke(_isHeld);
        }
    }
}
