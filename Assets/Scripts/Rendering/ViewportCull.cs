using UnityEngine;

namespace BuildATower
{
    public readonly struct ViewportCull
    {
        public const float Margin = 2f;
        public bool Enabled { get; }
        public Rect Bounds { get; }

        ViewportCull(Rect r)
        {
            Enabled = true;
            Bounds = Rect.MinMaxRect(r.xMin - Margin, r.yMin - Margin, r.xMax + Margin, r.yMax + Margin);
        }

        public static ViewportCull FromRect(Rect cameraRect) => new(cameraRect);

        public static ViewportCull FromCamera(Camera camera)
        {
            if (camera == null || !camera.orthographic) return default;
            var p = camera.transform.position;
            var h = camera.orthographicSize;
            var w = h * camera.aspect;
            return new ViewportCull(Rect.MinMaxRect(p.x - w, p.y - h, p.x + w, p.y + h));
        }

        public bool Intersects(Rect r) =>
            !Enabled ||
            (r.xMax >= Bounds.xMin && r.xMin <= Bounds.xMax &&
             r.yMax >= Bounds.yMin && r.yMin <= Bounds.yMax);

        public bool Intersects(RoomInstance room) =>
            room != null &&
            Intersects(new Rect(room.Origin.x, room.Origin.y, room.Size.x, room.Size.y));

        public bool SameAs(ViewportCull other) =>
            Enabled == other.Enabled && (!Enabled || Bounds.Equals(other.Bounds));
    }
}
