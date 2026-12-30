using System.Collections.Generic;
using UnityEngine;

namespace BuildATower
{
    /// <summary>
    /// Pooled thought-bubble icons above stuck agents (elevator / stairs routing failures).
    /// </summary>
    public sealed class AgentProblemBubbleLayer
    {
        const float IconSize = 0.48f;
        const float IconGap = 0.03f;
        const float HeadOffsetY = 0.55f;

        static readonly int SortingOrder = AgentView.ElevatorFrontSortingOrder + 2;

        readonly Dictionary<int, BubbleRow> _rows = new();
        readonly List<int> _stale = new();
        readonly Transform _root;
        readonly SpriteRendererPool _pool = new();
        readonly HashSet<int> _seen = new();

        public int ActiveBubbleCount => _rows.Count;

        public int ActiveIconCount
        {
            get
            {
                var count = 0;
                foreach (var row in _rows.Values)
                    count += row.Icons.Count;
                return count;
            }
        }

        public AgentProblemBubbleLayer(Transform parent)
        {
            var go = new GameObject("AgentProblemBubbles");
            go.transform.SetParent(parent, false);
            _root = go.transform;
        }

        public void Sync(IReadOnlyList<Agent> agents, ViewportCull viewport)
        {
            _seen.Clear();
            if (agents != null)
            {
                for (var i = 0; i < agents.Count; i++)
                {
                    var agent = agents[i];
                    if (agent == null || !agent.Visible || !AgentSystem.IsMovementStuck(agent))
                        continue;
                    if (!agent.StallElevatorSign && !agent.StallStairsSign)
                        continue;

                    var pos = agent.WorldPosition;
                    var bounds = new Rect(pos.x - 0.5f, pos.y - 0.5f, 1f, 1f);
                    if (!viewport.Intersects(bounds))
                        continue;

                    _seen.Add(agent.Id);
                    Apply(agent);
                }
            }

            _stale.Clear();
            foreach (var id in _rows.Keys)
            {
                if (!_seen.Contains(id))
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
                var scale = IconSize * pop;
                for (var i = 0; i < row.Icons.Count; i++)
                {
                    var icon = row.Icons[i];
                    if (icon == null) continue;
                    icon.transform.localScale = new Vector3(scale, scale, 1f);
                    var p = icon.transform.position;
                    icon.transform.position = new Vector3(p.x, p.y, CutawayPresentation.IconZ);
                    var color = icon.color;
                    color.a = alpha;
                    icon.color = color;
                }
            }
        }

        void Apply(Agent agent)
        {
            var mask = (agent.StallElevatorSign ? 1 : 0) | (agent.StallStairsSign ? 2 : 0);
            if (!_rows.TryGetValue(agent.Id, out var row) || row.Mask != mask)
            {
                Clear(agent.Id);
                row = new BubbleRow { Mask = mask };
                if (agent.StallElevatorSign)
                    AddIcon(row, AgentProblemBubbleArt.Elevator, agent.Id, "elev");
                if (agent.StallStairsSign)
                    AddIcon(row, AgentProblemBubbleArt.Stairs, agent.Id, "stairs");
                if (row.Icons.Count == 0)
                    return;
                _rows[agent.Id] = row;
            }

            Place(agent, row);
        }

        static void Place(Agent agent, BubbleRow row)
        {
            var count = row.Icons.Count;
            if (count == 0) return;
            var span = count * IconSize + (count - 1) * IconGap;
            var centerX = agent.WorldPosition.x;
            var y = agent.WorldPosition.y + HeadOffsetY;
            var left = centerX - span * 0.5f;
            for (var i = 0; i < count; i++)
            {
                var icon = row.Icons[i];
                if (icon == null) continue;
                icon.transform.position = new Vector3(
                    left + IconSize * 0.5f + i * (IconSize + IconGap),
                    y,
                    0f);
            }
        }

        void Clear(int agentId)
        {
            if (!_rows.TryGetValue(agentId, out var row)) return;
            for (var i = 0; i < row.Icons.Count; i++)
            {
                if (row.Icons[i] != null)
                    _pool.Release(row.Icons[i]);
            }

            _rows.Remove(agentId);
        }

        void AddIcon(BubbleRow row, Sprite sprite, int agentId, string suffix)
        {
            if (sprite == null) return;
            var sr = _pool.Get(_root, $"AgentBubble_{agentId}_{suffix}", SortingOrder);
            sr.sprite = sprite;
            row.Icons.Add(sr);
        }

        sealed class BubbleRow
        {
            public int Mask;
            public readonly List<SpriteRenderer> Icons = new();
        }
    }

    public static class AgentProblemBubbleArt
    {
        public const float PixelsPerUnit = 128f;

        static Sprite _elevator;
        static Sprite _stairs;

        public static Sprite Elevator => GetSprite(ref _elevator, "elevator_normal");
        public static Sprite Stairs => GetSprite(ref _stairs, "stairs");

        static Sprite GetSprite(ref Sprite cached, string id)
        {
            if (cached == null || cached.texture == null)
                cached = Load(id);
            return cached;
        }

        static Sprite Load(string id)
        {
            if (!MenuIconArt.TryGetTexture(id, out var tex) || tex == null)
                return null;
            return Sprite.Create(
                tex,
                new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
        }
    }
}