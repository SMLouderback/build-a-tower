using System.Collections.Generic;
using UnityEngine;

namespace BuildATower
{
    /// <summary>
    /// Pooled translucent red wash plates for stressed agents, long elevator waits, and sick/broken rooms.
    /// </summary>
    public sealed class ProblemOverlayLayer
    {
        // Above agent sprites (20/24), below thought bubbles (26) and room badges (28).
        static readonly int SortingOrder = AgentView.ElevatorFrontSortingOrder + 1;
        static readonly Vector2 PersonPlateSize = new(0.7f, 1.1f);
        static readonly Color WashRgb = new(0.78f, 0.22f, 0.18f, 1f);

        readonly Transform _personRoot;
        readonly Transform _landingRoot;
        readonly Transform _roomRoot;
        readonly SpriteRendererPool _pool = new();
        readonly Dictionary<int, SpriteRenderer> _personPlates = new();
        readonly Dictionary<long, SpriteRenderer> _landingPlates = new();
        readonly Dictionary<int, SpriteRenderer> _roomPlates = new();
        readonly List<int> _staleInts = new();
        readonly List<long> _staleLongs = new();
        readonly HashSet<int> _seenInts = new();
        readonly HashSet<long> _seenLongs = new();

        float _pulseAlpha = 0.22f;

        public int ActivePersonWashCount => _personPlates.Count;
        public int ActiveLandingWashCount => _landingPlates.Count;
        public int ActiveRoomWashCount => _roomPlates.Count;

        public ProblemOverlayLayer(Transform parent)
        {
            _personRoot = CreateChild(parent, "ProblemPersonWashes");
            _landingRoot = CreateChild(parent, "ProblemLandingWashes");
            _roomRoot = CreateChild(parent, "ProblemRoomWashes");
        }

        public void SyncPeople(IReadOnlyList<Agent> agents, ViewportCull viewport) =>
            SyncPeople(agents, viewport, null, null);

        public void SyncPeople(
            IReadOnlyList<Agent> agents,
            ViewportCull viewport,
            IReadOnlyList<RoomInstance> rooms) =>
            SyncPeople(agents, viewport, rooms, null);

        public void SyncPeople(
            IReadOnlyList<Agent> agents,
            ViewportCull viewport,
            IReadOnlyList<RoomInstance> rooms,
            TowerGrid grid)
        {
            _seenInts.Clear();
            _seenLongs.Clear();

            if (agents != null)
            {
                for (var i = 0; i < agents.Count; i++)
                {
                    var agent = agents[i];
                    if (agent == null) continue;

                    var needsPerson = ProblemOverlayRules.PersonNeedsWash(agent) ||
                                      ProblemOverlayRules.WaiterNeedsWash(agent);
                    if (!needsPerson) continue;
                    if (!AgentView.ShouldRenderSprite(agent)) continue;
                    if (AgentView.IsHiddenBehindElevatorShaft(agent, grid)) continue;
                    if (!IntersectsAgent(agent, viewport)) continue;

                    _seenInts.Add(agent.Id);
                    EnsurePersonPlate(agent);
                }

                for (var i = 0; i < agents.Count; i++)
                {
                    var agent = agents[i];
                    if (agent == null || !ProblemOverlayRules.WaiterNeedsWash(agent)) continue;
                    var floor = agent.Cell.y;
                    var key = LandingKey(agent.ElevatorShaftId, floor);
                    if (_seenLongs.Contains(key)) continue;

                    var shaft = FindElevatorShaft(rooms, agent.ElevatorShaftId);
                    var cullCell = shaft != null ? new Vector2Int(shaft.Origin.x, floor) : agent.Cell;
                    if (!IntersectsCell(cullCell, viewport)) continue;
                    _seenLongs.Add(key);
                    if (shaft != null)
                        EnsureLandingPlate(key, shaft.Origin.x, floor);
                    else
                        EnsureLandingPlate(key, agent.Cell);
                }
            }

            ReleaseStale(_personPlates, _seenInts, _staleInts);
            ReleaseStale(_landingPlates, _seenLongs, _staleLongs);
        }

        public float LandingWashXForTests(int shaftId, int floor)
        {
            var key = LandingKey(shaftId, floor);
            return _landingPlates.TryGetValue(key, out var sr) && sr != null
                ? sr.transform.position.x
                : float.NaN;
        }

        public void SyncRooms(
            IReadOnlyList<RoomInstance> rooms,
            float waterPressure,
            float nowTotalMinutes,
            ViewportCull viewport)
        {
            _seenInts.Clear();
            if (rooms != null)
            {
                for (var i = 0; i < rooms.Count; i++)
                {
                    var room = rooms[i];
                    if (room?.Type == null) continue;
                    if (!ProblemOverlayRules.RoomNeedsWash(room, waterPressure, nowTotalMinutes)) continue;
                    if (!viewport.Intersects(room)) continue;
                    _seenInts.Add(room.InstanceId);
                    EnsureRoomPlate(room);
                }
            }

            ReleaseStale(_roomPlates, _seenInts, _staleInts);
        }

        public void Pulse(float time)
        {
            _pulseAlpha = 0.16f + 0.12f * (0.5f + 0.5f * Mathf.Sin(time * 4f));
            ApplyAlpha(_personPlates);
            ApplyAlpha(_landingPlates);
            ApplyAlpha(_roomPlates);
        }

        static Transform CreateChild(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static long LandingKey(int shaftId, int floor) => ((long)shaftId << 32) | (uint)floor;

        static RoomInstance FindElevatorShaft(IReadOnlyList<RoomInstance> rooms, int shaftId)
        {
            if (rooms == null) return null;
            for (var i = 0; i < rooms.Count; i++)
            {
                var room = rooms[i];
                if (room == null || room.InstanceId != shaftId || room.Type == null) continue;
                if (room.Type.isElevatorShaft) return room;
            }

            return null;
        }

        static bool IntersectsAgent(Agent agent, ViewportCull viewport)
        {
            var pos = agent.WorldPosition;
            var halfW = PersonPlateSize.x * 0.5f;
            var halfH = PersonPlateSize.y * 0.5f;
            return viewport.Intersects(new Rect(pos.x - halfW, pos.y - halfH, PersonPlateSize.x, PersonPlateSize.y));
        }

        static bool IntersectsCell(Vector2Int cell, ViewportCull viewport) =>
            viewport.Intersects(new Rect(cell.x, cell.y, 1f, 1f));

        void EnsurePersonPlate(Agent agent)
        {
            if (!_personPlates.TryGetValue(agent.Id, out var sr))
            {
                sr = _pool.Get(_personRoot, $"PersonWash_{agent.Id}", SortingOrder);
                sr.sprite = ProblemOverlayArt.White;
                _personPlates[agent.Id] = sr;
            }

            var pos = agent.WorldPosition;
            sr.transform.position = new Vector3(pos.x, pos.y, 0f);
            sr.transform.localScale = new Vector3(PersonPlateSize.x, PersonPlateSize.y, 1f);
            Tint(sr);
        }

        void EnsureLandingPlate(long key, Vector2Int cell) =>
            EnsureLandingPlate(key, cell.x, cell.y);

        void EnsureLandingPlate(long key, int cellX, int cellY)
        {
            if (!_landingPlates.TryGetValue(key, out var sr))
            {
                sr = _pool.Get(_landingRoot, $"LandingWash_{key}", SortingOrder);
                sr.sprite = ProblemOverlayArt.White;
                _landingPlates[key] = sr;
            }

            sr.transform.position = new Vector3(cellX + 0.5f, cellY + 0.5f, 0f);
            sr.transform.localScale = Vector3.one;
            Tint(sr);
        }

        void EnsureRoomPlate(RoomInstance room)
        {
            if (!_roomPlates.TryGetValue(room.InstanceId, out var sr))
            {
                sr = _pool.Get(_roomRoot, $"RoomWash_{room.InstanceId}", SortingOrder);
                sr.sprite = ProblemOverlayArt.White;
                _roomPlates[room.InstanceId] = sr;
            }

            var size = room.Size;
            sr.transform.position = new Vector3(
                room.Origin.x + size.x * 0.5f,
                room.Origin.y + size.y * 0.5f,
                0f);
            sr.transform.localScale = new Vector3(size.x, size.y, 1f);
            Tint(sr);
        }

        void Tint(SpriteRenderer sr)
        {
            var c = WashRgb;
            c.a = _pulseAlpha;
            sr.color = c;
        }

        void ApplyAlpha<TKey>(Dictionary<TKey, SpriteRenderer> plates)
        {
            foreach (var sr in plates.Values)
            {
                if (sr == null) continue;
                Tint(sr);
            }
        }

        static void ReleaseStale<TKey>(
            Dictionary<TKey, SpriteRenderer> plates,
            HashSet<TKey> seen,
            List<TKey> stale,
            SpriteRendererPool pool)
        {
            stale.Clear();
            foreach (var key in plates.Keys)
            {
                if (!seen.Contains(key))
                    stale.Add(key);
            }

            for (var i = 0; i < stale.Count; i++)
            {
                var key = stale[i];
                if (plates.TryGetValue(key, out var sr))
                    pool.Release(sr);
                plates.Remove(key);
            }
        }

        void ReleaseStale(Dictionary<int, SpriteRenderer> plates, HashSet<int> seen, List<int> stale) =>
            ReleaseStale(plates, seen, stale, _pool);

        void ReleaseStale(Dictionary<long, SpriteRenderer> plates, HashSet<long> seen, List<long> stale) =>
            ReleaseStale(plates, seen, stale, _pool);
    }

    static class ProblemOverlayArt
    {
        static Sprite _white;

        public static Sprite White
        {
            get
            {
                if (_white != null) return _white;
                var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                tex.SetPixel(0, 0, Color.white);
                tex.Apply();
                _white = Sprite.Create(tex, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
                return _white;
            }
        }
    }
}