using System.Collections.Generic;
using UnityEngine;

namespace BuildATower
{
    /// <summary>
    /// Small pulsing icons along the top of a room that lacks power, water,
    /// is sick, or is empty because the price is above the market.
    /// </summary>
    public sealed class RoomIssueBadgeLayer
    {
        public const int SortingOrder = 28;
        const float IconSize = 0.38f;
        const float IconGap = 0.03f;
        const float EdgeInset = 0.05f;

        readonly Dictionary<int, BadgeRow> _rows = new();
        readonly Dictionary<int, int> _occupants = new();
        readonly List<int> _stale = new();
        readonly Transform _root;

        public RoomIssueBadgeLayer(Transform parent)
        {
            var go = new GameObject("RoomIssueBadges");
            go.transform.SetParent(parent, false);
            _root = go.transform;
        }

        public void Sync(
            IReadOnlyList<RoomInstance> rooms,
            AgentSystem agents,
            int stars,
            int climateOffset,
            float waterPressure)
        {
            CountOccupants(agents);
            var seen = new HashSet<int>();
            if (rooms != null)
            {
                for (var i = 0; i < rooms.Count; i++)
                {
                    var room = rooms[i];
                    if (room?.Type == null) continue;
                    seen.Add(room.InstanceId);
                    _occupants.TryGetValue(room.InstanceId, out var occupants);
                    var issues = RoomIssueRules.Evaluate(room, occupants, stars, climateOffset, waterPressure);
                    Apply(room, issues);
                }
            }

            _stale.Clear();
            foreach (var id in _rows.Keys)
            {
                if (!seen.Contains(id))
                    _stale.Add(id);
            }

            for (var i = 0; i < _stale.Count; i++)
                Clear(_stale[i]);
        }

        public void Pulse(float time, float orthographicSize = 12f)
        {
            var pop = 1f + 0.08f * Mathf.Sin(time * 4f);
            var alpha = CutawayPresentation.IconAlpha(orthographicSize);
            foreach (var row in _rows.Values)
            {
                var scale = row.Size * pop;
                for (var i = 0; i < row.Icons.Count; i++)
                {
                    var icon = row.Icons[i];
                    if (icon == null) continue;
                    icon.transform.localScale = new Vector3(scale, scale, 1f);
                    icon.transform.position = new Vector3(
                        icon.transform.position.x,
                        icon.transform.position.y,
                        CutawayPresentation.IconZ);
                    var color = icon.color;
                    color.a = alpha;
                    icon.color = color;
                }
            }
        }

        void Apply(RoomInstance room, RoomIssue issues)
        {
            if (issues == RoomIssue.None)
            {
                Clear(room.InstanceId);
                return;
            }

            var kinds = Kinds(issues);
            if (!_rows.TryGetValue(room.InstanceId, out var row) || row.Icons.Count != kinds.Count || row.Mask != issues)
            {
                Clear(room.InstanceId);
                row = new BadgeRow { Mask = issues };
                var size = FitSize(room.Size.x, kinds.Count);
                row.Size = size;
                for (var i = 0; i < kinds.Count; i++)
                {
                    var sprite = RoomIssueArt.GetSprite(kinds[i]);
                    if (sprite == null) continue;
                    var go = new GameObject($"Issue_{room.InstanceId}_{kinds[i]}");
                    go.transform.SetParent(_root, false);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = sprite;
                    sr.sortingOrder = CutawayPresentation.IconSort;
                    row.Icons.Add(sr);
                }

                _rows[room.InstanceId] = row;
            }

            Place(room, row);
        }

        static void Place(RoomInstance room, BadgeRow row)
        {
            var count = row.Icons.Count;
            if (count == 0) return;
            var size = row.Size;
            var span = count * size + (count - 1) * IconGap;
            var left = room.Origin.x + room.Size.x - EdgeInset - span;
            var y = room.Origin.y + room.Size.y - EdgeInset - size * 0.5f;
            if (left < room.Origin.x + EdgeInset)
                left = room.Origin.x + EdgeInset;
            for (var i = 0; i < count; i++)
            {
                var icon = row.Icons[i];
                if (icon == null) continue;
                icon.transform.position = new Vector3(left + size * 0.5f + i * (size + IconGap), y, 0f);
            }
        }

        static float FitSize(int widthCells, int count)
        {
            if (count <= 0) return IconSize;
            var roomWidth = Mathf.Max(1, widthCells);
            var available = roomWidth - EdgeInset * 2f;
            var gaps = (count - 1) * IconGap;
            var fitted = (available - gaps) / count;
            if (fitted <= 0.12f) return 0.12f;
            return Mathf.Min(IconSize, fitted);
        }

        static List<RoomIssue> Kinds(RoomIssue issues)
        {
            var kinds = new List<RoomIssue>(4);
            if ((issues & RoomIssue.Power) != 0) kinds.Add(RoomIssue.Power);
            if ((issues & RoomIssue.Water) != 0) kinds.Add(RoomIssue.Water);
            if ((issues & RoomIssue.Illness) != 0) kinds.Add(RoomIssue.Illness);
            if ((issues & RoomIssue.Price) != 0) kinds.Add(RoomIssue.Price);
            return kinds;
        }

        void CountOccupants(AgentSystem agents)
        {
            _occupants.Clear();
            if (agents?.Agents == null) return;
            for (var i = 0; i < agents.Agents.Count; i++)
            {
                var home = agents.Agents[i]?.HomeRoom;
                if (home == null) continue;
                _occupants.TryGetValue(home.InstanceId, out var count);
                _occupants[home.InstanceId] = count + 1;
            }
        }

        void Clear(int instanceId)
        {
            if (!_rows.TryGetValue(instanceId, out var row)) return;
            for (var i = 0; i < row.Icons.Count; i++)
            {
                if (row.Icons[i] != null)
                    Object.Destroy(row.Icons[i].gameObject);
            }

            _rows.Remove(instanceId);
        }

        sealed class BadgeRow
        {
            public RoomIssue Mask;
            public float Size = IconSize;
            public readonly List<SpriteRenderer> Icons = new();
        }
    }
}
