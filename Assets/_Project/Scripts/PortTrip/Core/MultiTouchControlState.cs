using System.Collections.Generic;

namespace Game.PortTrip.Core
{
    /// <summary>
    /// Quản lý trạng thái nút cảm ứng đa điểm an toàn: nhấn giữ, nhả, trượt ra ngoài, mất focus không bao giờ kẹt.
    /// </summary>
    public sealed class MultiTouchControlState
    {
        readonly HashSet<int> _leftPointers = new HashSet<int>();
        readonly HashSet<int> _rightPointers = new HashSet<int>();
        readonly HashSet<int> _gasPointers = new HashSet<int>();
        readonly HashSet<int> _revPointers = new HashSet<int>();

        public float Steer => (_rightPointers.Count > 0 ? 1f : 0f) - (_leftPointers.Count > 0 ? 1f : 0f);
        public float Throttle => (_gasPointers.Count > 0 ? 1f : 0f) - (_revPointers.Count > 0 ? 1f : 0f);
        public bool AnyPressed => _leftPointers.Count > 0 || _rightPointers.Count > 0 || _gasPointers.Count > 0 || _revPointers.Count > 0;

        public void Press(TouchAction action, int pointerId)
        {
            SetFor(action).Add(pointerId);
        }

        public void Release(TouchAction action, int pointerId)
        {
            SetFor(action).Remove(pointerId);
        }

        public void ReleasePointerEverywhere(int pointerId)
        {
            _leftPointers.Remove(pointerId);
            _rightPointers.Remove(pointerId);
            _gasPointers.Remove(pointerId);
            _revPointers.Remove(pointerId);
        }

        public void ClearAll()
        {
            _leftPointers.Clear();
            _rightPointers.Clear();
            _gasPointers.Clear();
            _revPointers.Clear();
        }

        HashSet<int> SetFor(TouchAction action)
        {
            switch (action)
            {
                case TouchAction.Left: return _leftPointers;
                case TouchAction.Right: return _rightPointers;
                case TouchAction.Gas: return _gasPointers;
                case TouchAction.Reverse: return _revPointers;
                default: return _gasPointers;
            }
        }
    }

    public enum TouchAction
    {
        Left = 0,
        Right = 1,
        Gas = 2,
        Reverse = 3
    }
}
