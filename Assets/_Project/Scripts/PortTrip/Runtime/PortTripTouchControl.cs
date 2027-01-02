using Game.PortTrip.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.PortTrip.Runtime
{
    /// <summary>
    /// Nút điều khiển cảm ứng đa điểm Windows: nhấn giữ, nhả, trượt ngón ra ngoài, mất focus không kẹt.
    /// </summary>
    public sealed class PortTripTouchControl : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public TouchAction Action;
        public MultiTouchControlState State;
        public Image Visual;
        public Color NormalColor = new Color(1f, 0.98f, 0.90f, 0.88f);
        public Color PressedColor = new Color(0.97f, 0.74f, 0.22f, 0.96f);

        int _activePointers;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (State == null) return;
            State.Press(Action, eventData.pointerId);
            _activePointers++;
            if (Visual != null) Visual.color = PressedColor;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            ReleaseId(eventData.pointerId);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            ReleaseId(eventData.pointerId);
        }

        void ReleaseId(int pointerId)
        {
            if (State == null) return;
            State.Release(Action, pointerId);
            _activePointers = Mathf.Max(0, _activePointers - 1);
            if (_activePointers == 0 && Visual != null) Visual.color = NormalColor;
        }

        void OnDisable()
        {
            _activePointers = 0;
            if (Visual != null) Visual.color = NormalColor;
            State?.ClearAll();
        }

        void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                _activePointers = 0;
                if (Visual != null) Visual.color = NormalColor;
                State?.ClearAll();
            }
        }
    }
}
