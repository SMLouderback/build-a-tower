using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BuildATower
{
    /// <summary>
    /// UI Toolkit build dock: Lower / Mid / Upper tabs and a noise–traffic–profit badge.
    /// </summary>
    public sealed class ClassTierBuildDock : MonoBehaviour
    {
        public const string LayoutResource = "UI/BuildDock/BuildDock";

        /// <summary>Matches BuildDock.uss fixed width and stacked content height.</summary>
        public static readonly Vector2 PreferredPanelSize = new(280f, 316f);

        readonly List<RoomTypeSO> _rooms = new();
        UIDocument _document;
        ClassTier _tier = ClassTier.Lower;
        RoomTypeSO _selected;

        /// <summary>Fired when the player clicks a room in the tier dock to place it.</summary>
        public event System.Action<RoomTypeSO> RoomSelected;

        public void SyncSelection(RoomTypeSO activeRoom)
        {
            var nextTier = activeRoom != null
                ? RoomStateVisuals.TierFor(activeRoom.luxuryBand)
                : _tier;
            if (ReferenceEquals(_selected, activeRoom) && _tier == nextTier)
                return;

            _selected = activeRoom;
            if (activeRoom != null)
                _tier = nextTier;
            if (Visible) Rebuild();
        }

        public bool Visible
        {
            get => _document != null && _document.rootVisualElement.style.display == DisplayStyle.Flex;
            set
            {
                EnsureDocument();
                if (_document?.rootVisualElement == null) return;
                _document.rootVisualElement.style.display = value ? DisplayStyle.Flex : DisplayStyle.None;
                if (value) Rebuild();
            }
        }

        public void SetRooms(IEnumerable<RoomTypeSO> rooms)
        {
            _rooms.Clear();
            if (rooms != null)
            {
                foreach (var room in rooms)
                {
                    if (room == null) continue;
                    var family = room.ResolvedBuildFamily();
                    if (family is BuildFamily.Office or BuildFamily.Hotel or BuildFamily.Condo)
                        _rooms.Add(room);
                }
            }

            if (Visible) Rebuild();
        }

        void EnsureDocument()
        {
            if (_document != null) return;
            var layout = Resources.Load<VisualTreeAsset>(LayoutResource);
            if (layout == null) return;

            _document = gameObject.GetComponent<UIDocument>();
            if (_document == null)
                _document = gameObject.AddComponent<UIDocument>();
            if (_document.panelSettings == null)
            {
                var settings = ScriptableObject.CreateInstance<PanelSettings>();
                settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                settings.referenceResolution = new Vector2Int(1920, 1080);
                _document.panelSettings = settings;
            }

            _document.visualTreeAsset = layout;
            var root = _document.rootVisualElement;
            var sheet = Resources.Load<StyleSheet>(LayoutResource);
            if (sheet != null)
                root.styleSheets.Add(sheet);
            root.style.position = Position.Absolute;
            BindTab("tab-lower", ClassTier.Lower);
            BindTab("tab-mid", ClassTier.Mid);
            BindTab("tab-upper", ClassTier.Upper);
            Rebuild();
        }

        /// <summary>Position the UITK panel in screen space (IMGUI top-left origin).</summary>
        public void SetPanelScreenRect(Rect screenRect)
        {
            EnsureDocument();
            if (_document?.rootVisualElement == null) return;
            var root = _document.rootVisualElement;
            root.style.position = Position.Absolute;
            root.style.left = screenRect.x;
            root.style.top = screenRect.y;
            root.style.width = screenRect.width;
            root.style.height = screenRect.height;
            root.style.right = StyleKeyword.Initial;
            root.style.bottom = StyleKeyword.Initial;
        }

        void BindTab(string name, ClassTier tier)
        {
            var button = _document.rootVisualElement.Q<Button>(name);
            if (button == null) return;
            button.clicked += () =>
            {
                _tier = tier;
                _selected = null;
                Rebuild();
            };
        }

        void Rebuild()
        {
            if (_document?.rootVisualElement == null) return;
            var root = _document.rootVisualElement;
            MarkTab(root.Q<Button>("tab-lower"), _tier == ClassTier.Lower);
            MarkTab(root.Q<Button>("tab-mid"), _tier == ClassTier.Mid);
            MarkTab(root.Q<Button>("tab-upper"), _tier == ClassTier.Upper);

            var list = root.Q<ScrollView>("room-list");
            if (list == null) return;
            list.Clear();
            RoomTypeSO first = null;
            for (var i = 0; i < _rooms.Count; i++)
            {
                var room = _rooms[i];
                if (RoomStateVisuals.TierFor(room.luxuryBand) != _tier) continue;
                first ??= room;
                var captured = room;
                var button = new Button(() =>
                {
                    _selected = captured;
                    ShowBadge(root, ClassTierCompareBadge.From(captured));
                    RoomSelected?.Invoke(captured);
                    Rebuild();
                })
                {
                    text = room.displayName
                };
                button.AddToClassList("room-button");
                if (captured == _selected)
                    button.AddToClassList("room-button-on");
                list.Add(button);
            }

            ShowBadge(root, ClassTierCompareBadge.From(_selected != null ? _selected : first));
        }

        static void MarkTab(Button button, bool on)
        {
            if (button == null) return;
            if (on) button.AddToClassList("tab-on");
            else button.RemoveFromClassList("tab-on");
        }

        static void ShowBadge(VisualElement root, ClassTierCompareBadge badge)
        {
            var title = root.Q<Label>("compare-title");
            if (title != null)
                title.text = string.IsNullOrEmpty(badge.Label) ? "Compare" : badge.Label;
            Set(root, "badge-noise", badge.NoiseText);
            Set(root, "badge-traffic", badge.TrafficText);
            Set(root, "badge-profit", badge.ProfitText);
        }

        static void Set(VisualElement root, string name, string text)
        {
            var label = root.Q<Label>(name);
            if (label != null) label.text = text;
        }
    }
}
