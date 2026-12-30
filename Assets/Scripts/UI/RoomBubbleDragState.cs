using UnityEngine;

namespace BuildATower
{
    /// <summary>Drag placement for the selected-room popup. Holds no saved state.</summary>
    public sealed class RoomBubbleDragState
    {
        public const float DragThreshold = 4f;
        public const float Margin = 8f;

        int? _roomId;
        Vector2 _pressMouse;
        Vector2 _offset;
        Vector2 _position;
        bool _dragging;

        public bool IsPressed { get; private set; }
        public bool IsMoved { get; private set; }

        public void Sync(int? roomId)
        {
            if (roomId == _roomId) return;
            _roomId = roomId;
            IsPressed = false;
            IsMoved = false;
            _dragging = false;
            _position = default;
        }

        public void Press(Vector2 mouse, Vector2 popupOrigin)
        {
            if (!_roomId.HasValue) return;
            IsPressed = true;
            _dragging = false;
            _pressMouse = mouse;
            _offset = mouse - popupOrigin;
        }

        public void Move(Vector2 mouse)
        {
            if (!IsPressed) return;
            if (!_dragging && (mouse - _pressMouse).magnitude < DragThreshold) return;
            _dragging = true;
            IsMoved = true;
            _position = mouse - _offset;
        }

        public void Release()
        {
            IsPressed = false;
            _dragging = false;
        }

        public Rect Place(Rect defaultRect, float screenW, float screenH)
        {
            if (!IsMoved) return defaultRect;
            var maxX = Mathf.Max(Margin, screenW - Margin - defaultRect.width);
            var maxY = Mathf.Max(Margin, screenH - Margin - defaultRect.height);
            return new Rect(
                Mathf.Clamp(_position.x, Margin, maxX),
                Mathf.Clamp(_position.y, Margin, maxY),
                defaultRect.width,
                defaultRect.height);
        }
    }
}
