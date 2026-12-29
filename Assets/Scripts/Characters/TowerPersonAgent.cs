using System.Collections.Generic;
using UnityEngine;

namespace BuildATower
{
    /// <summary>
    /// Walks a variant's movement pattern, flips to face the travel direction,
    /// and talks when standing idle in a room with someone else.
    /// Art faces right. isWalking wins over isTalking.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class TowerPersonAgent : MonoBehaviour
    {
        public const string IsWalkingParam = "isWalking";
        public const string IsTalkingParam = "isTalking";

        static readonly List<TowerPersonAgent> Active = new();

        [SerializeField] CharacterClass characterClass = CharacterClass.HotelGuest;
        [SerializeField] int variantIndex;
        [SerializeField] string roomId = "";
        [SerializeField] Transform[] waypoints = System.Array.Empty<Transform>();
        [SerializeField] SpriteRenderer spriteRenderer;
        [SerializeField] Animator animator;

        MovementPattern _pattern;
        Vector3 _origin;
        Vector3[] _points = System.Array.Empty<Vector3>();
        int _index;
        int _direction = 1;
        float _pause;
        bool _walking;
        bool _facingLeft;
        bool _driveAnimator;

        public CharacterClass CharacterClass => characterClass;
        public int VariantIndex => variantIndex;
        public string VariantId => CharacterRoster.VariantId(characterClass, variantIndex);
        public string PatternId => _pattern.Id;
        public bool IsWalking => _walking;

        public string RoomKey =>
            !string.IsNullOrEmpty(roomId) ? roomId :
            transform.parent != null ? "parent:" + transform.parent.GetInstanceID() :
            "solo:" + GetInstanceID();

        void Awake()
        {
            if (spriteRenderer == null)
                spriteRenderer = GetComponent<SpriteRenderer>();
            if (animator == null)
                animator = GetComponent<Animator>();
            ApplyVariant(characterClass, variantIndex);
        }

        void OnEnable()
        {
            if (!Active.Contains(this))
                Active.Add(this);
        }

        void OnDisable()
        {
            Active.Remove(this);
        }

        void Update()
        {
            if (_points.Length == 0)
            {
                SetMoving(false);
                return;
            }

            if (_pause > 0f)
            {
                _pause -= Time.deltaTime;
                SetMoving(false);
                return;
            }

            var target = _points[_index];
            var position = transform.position;
            var delta = target - position;
            delta.z = 0f;
            var step = _pattern.Speed * Time.deltaTime;
            if (delta.magnitude <= step || delta.magnitude < 0.02f)
            {
                position.x = target.x;
                position.y = target.y;
                transform.position = position;
                Advance();
                SetMoving(false);
                return;
            }

            var move = delta.normalized * step;
            transform.position = position + move;
            if (Mathf.Abs(move.x) > 0.0001f)
                _facingLeft = move.x < 0f;
            if (spriteRenderer != null)
                spriteRenderer.flipX = _facingLeft;
            SetMoving(true);
        }

        public void ApplyVariant(CharacterClass kind, int index)
        {
            characterClass = kind;
            variantIndex = CharacterRoster.ClampVariant(kind, index);
            _pattern = CharacterRoster.PatternFor(characterClass, variantIndex);
            _origin = transform.position;
            _index = 0;
            _direction = 1;
            _pause = 0f;
            BuildPath();
            CacheAnimator();
        }

        void BuildPath()
        {
            var assigned = new List<Vector3>();
            if (waypoints != null)
            {
                for (var i = 0; i < waypoints.Length; i++)
                {
                    if (waypoints[i] != null)
                        assigned.Add(waypoints[i].position);
                }
            }

            if (assigned.Count > 0)
            {
                _points = assigned.ToArray();
                return;
            }

            var span = Mathf.Max(0.4f, _pattern.Span);
            var lane = variantIndex * 0.18f;
            var origin = _origin + new Vector3(0f, lane, 0f);
            switch (_pattern.Style)
            {
                case WaypointStyle.Loop:
                    _points = new[]
                    {
                        origin,
                        origin + new Vector3(span, 0f, 0f),
                        origin + new Vector3(span, span * 0.45f, 0f),
                        origin + new Vector3(0f, span * 0.45f, 0f)
                    };
                    break;
                case WaypointStyle.Wander:
                    _points = new[]
                    {
                        origin,
                        origin + new Vector3(span * 0.75f, 0.12f, 0f),
                        origin + new Vector3(span * 0.4f, span * 0.35f, 0f),
                        origin + new Vector3(-span * 0.15f, span * 0.18f, 0f)
                    };
                    break;
                default:
                    _points = new[]
                    {
                        origin,
                        origin + new Vector3(span, 0f, 0f)
                    };
                    break;
            }
        }

        void Advance()
        {
            if (_points.Length <= 1)
            {
                _pause = _pattern.PauseSeconds;
                return;
            }

            _pause = _pattern.PauseSeconds;
            if (_pattern.Style == WaypointStyle.PingPong)
            {
                if (_index + _direction >= _points.Length || _index + _direction < 0)
                    _direction = -_direction;
                _index += _direction;
                return;
            }

            _index = (_index + 1) % _points.Length;
        }

        void SetMoving(bool moving)
        {
            _walking = moving;
            var talking = !moving && HasRoommate();
            if (spriteRenderer != null && !moving)
                spriteRenderer.flipX = _facingLeft;
            if (!_driveAnimator || animator == null)
                return;
            animator.SetBool(IsWalkingParam, moving);
            animator.SetBool(IsTalkingParam, talking);
        }

        bool HasRoommate()
        {
            var key = RoomKey;
            for (var i = 0; i < Active.Count; i++)
            {
                var other = Active[i];
                if (other == null || other == this || !other.isActiveAndEnabled)
                    continue;
                if (other.RoomKey == key)
                    return true;
            }

            return false;
        }

        void CacheAnimator()
        {
            _driveAnimator = false;
            if (animator == null || animator.runtimeAnimatorController == null)
                return;
            var walking = false;
            var talking = false;
            var parameters = animator.parameters;
            for (var i = 0; i < parameters.Length; i++)
            {
                if (parameters[i].name == IsWalkingParam)
                    walking = true;
                else if (parameters[i].name == IsTalkingParam)
                    talking = true;
            }

            _driveAnimator = walking && talking;
        }

        void OnValidate()
        {
            variantIndex = CharacterRoster.ClampVariant(characterClass, variantIndex);
        }
    }
}
