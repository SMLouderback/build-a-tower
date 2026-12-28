using System.Collections.Generic;
using UnityEngine;

namespace BuildATower
{
    public sealed class AgentView : MonoBehaviour
    {
        const float WalkFrameSeconds = 0.12f;
        const float MoveEpsilon = 0.002f;
        public const int DefaultSortingOrder = 20;
        /// <summary>Waiting or walking on an elevator shaft cell (in front of shaft occluder).</summary>
        public const int ElevatorFrontSortingOrder = 24;
        public static readonly Color PlayZoomSpriteTint = new(1.07f, 1.07f, 1.05f, 1f);

        sealed class Slot
        {
            public SpriteRenderer Renderer;
            public AgentVisualState State;
            public int Seen;
            public bool Retained;
        }

        readonly Dictionary<Agent, Slot> _active = new();
        readonly Stack<Slot> _free = new();
        readonly List<Agent> _release = new();
        int _syncVersion;
        int _created;
        bool _hasTestViewport;
        ViewportCull _testViewport;
        ViewportCull _lastViewport;
        IReadOnlyList<Agent> _lastAgents;
        TowerGrid _lastGrid;
        Camera _camera;

        public int ActiveSpriteCount => _active.Count;
        public int PooledSpriteCount => _created;

        public void SetViewportForTests(ViewportCull viewport)
        {
            _hasTestViewport = true;
            _testViewport = viewport;
        }

        ViewportCull CurrentViewport()
        {
            if (_hasTestViewport) return _testViewport;
            if (!Application.isPlaying) return default;
            if (_camera == null || !_camera.isActiveAndEnabled || !_camera.CompareTag("MainCamera"))
                _camera = Camera.main;
            return ViewportCull.FromCamera(_camera);
        }

        void LateUpdate()
        {
            if (_lastAgents != null && !CurrentViewport().SameAs(_lastViewport))
                Sync(_lastAgents, _lastGrid, true);
        }

        Sprite _dot;

        struct AgentVisualState
        {
            public float LastX;
            public float LastY;
            public float WalkTimer;
            public int FrameIndex;
            public bool FlipX;
            public string SheetKey;
        }

        public void Sync(IReadOnlyList<Agent> agents) => Sync(agents, null);

        public void Sync(IReadOnlyList<Agent> agents, TowerGrid grid) => Sync(agents, grid, false);

        void Sync(IReadOnlyList<Agent> agents, TowerGrid grid, bool cameraOnly)
        {
            EnsureDotSprite();
            _lastAgents = agents;
            _lastGrid = grid;
            var viewport = CurrentViewport();
            _lastViewport = viewport;
            _syncVersion++;
            var dt = Time.deltaTime;
            var releasedStale = _active.Count == 0;

            for (var i = 0; agents != null && i < agents.Count; i++)
            {
                var agent = agents[i];
                if (!IsVisibleInViewport(agent, viewport, grid)) continue;
                var p = agent.WorldPosition;

                var isNew = !_active.TryGetValue(agent, out var slot);
                if (isNew)
                {
                    if (_free.Count == 0 && !releasedStale)
                    {
                        ReleaseStale(agents, viewport, grid);
                        releasedStale = true;
                    }
                    if (_free.Count > 0)
                        slot = _free.Pop();
                    else
                    {
                        var go = new GameObject("AgentSprite");
                        go.transform.SetParent(transform, false);
                        slot = new Slot { Renderer = go.AddComponent<SpriteRenderer>() };
                        _created++;
                    }
                    slot.State = new AgentVisualState { LastX = p.x, LastY = p.y };
                    _active.Add(agent, slot);
                }
                if (slot.Seen == _syncVersion) continue;
                slot.Seen = _syncVersion;
                if (cameraOnly && !isNew) continue;

                var sr = slot.Renderer;
                sr.enabled = true;
                sr.sortingOrder = SortingOrderFor(agent, grid);
                var position = agent.Phase == AgentPhase.Riding
                    ? new Vector2(agent.WorldPosition.x, agent.Cell.y + 0.5f)
                    : agent.WorldPosition;
                var floorY = agent.Phase == AgentPhase.Riding
                    ? position.y
                    : agent.Cell.y;

                var state = slot.State;
                var deltaX = position.x - state.LastX;
                var deltaY = position.y - state.LastY;
                var moving = Mathf.Abs(deltaX) + Mathf.Abs(deltaY) > MoveEpsilon;

                UpdateWalk(ref state, moving, dt);
                state.FlipX = ShouldFlipX(deltaX, state.FlipX, moving);
                state.LastX = position.x;
                state.LastY = position.y;

                var wealth = agent.Wealth;
                if (agent.Role == AgentRole.StreetVisitor)
                    wealth = WealthBand.Street;

                var sheetKey = AgentSpriteArt.ResolveSheetKey(agent.Role, agent.Gender, wealth);
                var frame = !string.IsNullOrEmpty(sheetKey)
                    ? AgentSpriteArt.GetWalkFrame(sheetKey, state.FrameIndex)
                    : null;

                if (frame != null)
                {
                    sr.sprite = frame;
                    sr.color = PlayZoomSpriteTint;
                    sr.flipX = state.FlipX;
                    var scale = AgentSpriteArt.ScaleForTargetHeight(frame);
                    sr.transform.localScale = new Vector3(scale, scale, 1f);
                    var footLift = AgentSpriteArt.FootLiftFromPivot(frame) * scale;
                    sr.transform.position = new Vector3(
                        position.x,
                        floorY - footLift - AgentSpriteArt.ExtraFootSinkWorld,
                        CutawayPresentation.AgentZ + CutawayPresentation.AgentLane(agent.Id));
                }
                else
                {
                    sr.sprite = _dot;
                    sr.color = PlayZoomContrast(ColorFor(agent.Role));
                    sr.flipX = false;
                    sr.transform.localScale = Vector3.one * 0.35f;
                    sr.transform.position = new Vector3(
                        position.x,
                        floorY,
                        CutawayPresentation.AgentZ + CutawayPresentation.AgentLane(agent.Id));
                }

                state.SheetKey = sheetKey;
                slot.State = state;
            }

            _release.Clear();
            foreach (var pair in _active)
                if (pair.Value.Seen != _syncVersion)
                    _release.Add(pair.Key);
            ReleaseListed();
        }

        void ReleaseStale(IReadOnlyList<Agent> agents, ViewportCull viewport, TowerGrid grid)
        {
            foreach (var pair in _active)
                pair.Value.Retained = pair.Value.Seen == _syncVersion;

            for (var i = 0; agents != null && i < agents.Count; i++)
            {
                var agent = agents[i];
                if (agent == null) continue;
                if (!_active.TryGetValue(agent, out var slot) || slot.Retained) continue;
                if (IsVisibleInViewport(agent, viewport, grid))
                    slot.Retained = true;
            }

            _release.Clear();
            foreach (var pair in _active)
                if (!pair.Value.Retained)
                    _release.Add(pair.Key);
            ReleaseListed();
        }

        void ReleaseListed()
        {
            for (var i = 0; i < _release.Count; i++)
            {
                var slot = _active[_release[i]];
                _active.Remove(_release[i]);
                if (slot.Renderer != null)
                {
                    slot.Renderer.enabled = false;
                    slot.Renderer.sprite = null;
                    slot.Renderer.flipX = false;
                    slot.Renderer.color = Color.white;
                    slot.Renderer.sortingOrder = DefaultSortingOrder;
                }
                slot.State = default;
                slot.Seen = 0;
                slot.Retained = false;
                _free.Push(slot);
            }
            _release.Clear();
        }

        public static bool IsHiddenBehindElevatorShaft(Agent agent, TowerGrid grid)
        {
            if (agent == null || grid == null) return false;
            if (!grid.IsElevatorCoveringCell(agent.Cell)) return false;
            if (IsVisibleOnElevatorShaft(agent, grid)) return false;
            return agent.Phase is AgentPhase.AtHome
                or AgentPhase.Working
                or AgentPhase.Staying
                or AgentPhase.VisitingShop;
        }

        static bool IsVisibleOnElevatorShaft(Agent agent, TowerGrid grid)
        {
            if (agent.Phase == AgentPhase.WaitingAtElevator) return true;
            return agent.Phase == AgentPhase.Moving && grid.IsElevatorCoveringCell(agent.Cell);
        }

        static bool IsVisibleInViewport(Agent agent, ViewportCull viewport, TowerGrid grid)
        {
            if (!ShouldRenderSprite(agent)) return false;
            var p = agent.WorldPosition;
            return viewport.Intersects(new Rect(p.x - 1f, agent.Cell.y - 1f, 2f, 3f)) &&
                   !IsHiddenBehindElevatorShaft(agent, grid);
        }

        public static bool ShouldRenderSprite(Agent agent) =>
            agent != null &&
            agent.Visible &&
            agent.Phase != AgentPhase.Riding;

        /// <summary>
        /// Agents in rooms under a shaft stay behind the opaque foreground layer;
        /// passengers queueing on the shaft column render in front of it.
        /// </summary>
        public static int SortingOrderFor(Agent agent, TowerGrid grid)
        {
            if (agent == null) return DefaultSortingOrder;
            if (grid == null) return DefaultSortingOrder;
            if (agent.Phase != AgentPhase.WaitingAtElevator && agent.Phase != AgentPhase.Moving)
                return DefaultSortingOrder;
            if (!grid.TryGetRoomAt(agent.Cell, out var room) ||
                room?.Type == null ||
                !room.Type.isElevatorShaft)
                return DefaultSortingOrder;
            return ElevatorFrontSortingOrder;
        }

        public static int PickWalkFrame(float walkTimer, bool moving) =>
            moving
                ? Mathf.FloorToInt(walkTimer / WalkFrameSeconds) % AgentSpriteArt.WalkFrameCount
                : AgentSpriteArt.IdleFrameIndex;

        public static bool ShouldFlipX(float deltaX, bool previousFlip, bool moving)
        {
            if (moving && Mathf.Abs(deltaX) > MoveEpsilon)
                return deltaX < 0f;
            return previousFlip;
        }

        public static Color PlayZoomContrast(Color source)
        {
            var lifted = Color.Lerp(source, Color.white, 0.16f);
            return new Color(
                Mathf.Clamp01(lifted.r * 1.06f),
                Mathf.Clamp01(lifted.g * 1.06f),
                Mathf.Clamp01(lifted.b * 1.06f),
                source.a);
        }

        static void UpdateWalk(ref AgentVisualState state, bool moving, float dt)
        {
            if (moving)
            {
                state.WalkTimer += dt;
                state.FrameIndex = PickWalkFrame(state.WalkTimer, true);
                return;
            }

            state.WalkTimer = 0f;
            state.FrameIndex = AgentSpriteArt.IdleFrameIndex;
        }

        static Color ColorFor(AgentRole role) =>
            role switch
            {
                AgentRole.OfficeWorker => new Color(0.2f, 0.45f, 0.95f, 1f),
                AgentRole.HotelGuest => new Color(0.70f, 0.40f, 0.88f, 1f),
                AgentRole.CondoResident => new Color(0.3f, 0.75f, 0.4f, 1f),
                AgentRole.StreetVisitor => new Color(0.95f, 0.55f, 0.15f, 1f),
                AgentRole.EventVisitor => new Color(0.92f, 0.22f, 0.62f, 1f),
                AgentRole.Maid => new Color(0.15f, 0.82f, 0.78f, 1f),
                AgentRole.Handyman => new Color(0.72f, 0.38f, 0.18f, 1f),
                AgentRole.Security => Color.white,
                AgentRole.Criminal => new Color(0.75f, 0.1f, 0.15f, 1f),
                _ => Color.white
            };

        void EnsureDotSprite()
        {
            if (_dot != null) return;
            var tex = new Texture2D(8, 8, TextureFormat.RGBA32, false);
            for (var y = 0; y < 8; y++)
            for (var x = 0; x < 8; x++)
            {
                var dx = x - 3.5f;
                var dy = y - 3.5f;
                tex.SetPixel(x, y, dx * dx + dy * dy <= 12f ? Color.white : Color.clear);
            }

            tex.Apply();
            tex.filterMode = FilterMode.Point;
            _dot = Sprite.Create(tex, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f), 8f);
        }
    }
}
