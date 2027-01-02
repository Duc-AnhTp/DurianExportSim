using System.Collections.Generic;

namespace Game.PortTrip.Core
{
    /// <summary>分别记录每个触点的按下和释放状态，防止多指操作后按键卡住。</summary>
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
