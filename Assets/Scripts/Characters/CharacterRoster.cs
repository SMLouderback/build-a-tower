namespace BuildATower
{
    public enum CharacterClass
    {
        OfficeWorker = 0,
        HotelGuest = 1,
        CondoResident = 2,
        StreetVisitor = 3,
        EventVisitor = 4
    }

    public enum WaypointStyle
    {
        PingPong = 0,
        Loop = 1,
        Wander = 2
    }

    /// <summary>
        /// One movement pattern per exported sprite.
    /// </summary>
    public readonly struct MovementPattern
    {
        public readonly string Id;
        public readonly float Speed;
        public readonly float PauseSeconds;
        public readonly float Span;
        public readonly WaypointStyle Style;

        public MovementPattern(string id, float speed, float pauseSeconds, float span, WaypointStyle style)
        {
            Id = id;
            Speed = speed;
            PauseSeconds = pauseSeconds;
            Span = span;
            Style = style;
        }
    }

    /// <summary>
    /// Sprite rows, in sheet order, and the movement pattern for each row.
    /// Each class has one pattern per exported sprite row.
    /// </summary>
    public static class CharacterRoster
    {
        public const int VariantCount = 6;

        public static string Folder(CharacterClass kind) => kind switch
        {
            CharacterClass.HotelGuest => "HotelGuests",
            CharacterClass.CondoResident => "CondoResidents",
            CharacterClass.StreetVisitor or CharacterClass.EventVisitor => "Visitors",
            _ => "OfficeWorkers"
        };

        public static string VariantId(CharacterClass kind, int variantIndex)
        {
            var index = ClampVariant(kind, variantIndex);
            return kind switch
            {
                CharacterClass.HotelGuest => HotelVariants[index],
                CharacterClass.CondoResident => CondoVariants[index],
                CharacterClass.StreetVisitor => StreetVariants[index],
                CharacterClass.EventVisitor => EventVariants[index],
                _ => OfficeVariants[index]
            };
        }

        public static MovementPattern PatternFor(CharacterClass kind, int variantIndex)
        {
            var index = ClampVariant(kind, variantIndex);
            return kind switch
            {
                CharacterClass.HotelGuest => HotelPatterns[index],
                CharacterClass.CondoResident => CondoPatterns[index],
                CharacterClass.StreetVisitor => StreetPatterns[index],
                CharacterClass.EventVisitor => EventPatterns[index],
                _ => OfficePatterns[index]
            };
        }

        public static int CountFor(CharacterClass kind) => kind switch
        {
            CharacterClass.StreetVisitor => StreetVariants.Length,
            CharacterClass.EventVisitor => EventVariants.Length,
            _ => VariantCount
        };

        public static int ClampVariant(int variantIndex) =>
            ClampVariant(CharacterClass.OfficeWorker, variantIndex);

        public static int ClampVariant(CharacterClass kind, int variantIndex)
        {
            var count = CountFor(kind);
            if (variantIndex < 0) return 0;
            if (variantIndex >= count) return count - 1;
            return variantIndex;
        }

        static readonly string[] OfficeVariants =
        {
            "office_worker_female_basic",
            "office_worker_male_basic",
            "office_worker_female_mid",
            "office_worker_male_mid",
            "office_worker_female_upper",
            "office_worker_male_upper"
        };

        static readonly string[] HotelVariants =
        {
            "hotel_guest_female_basic",
            "hotel_guest_male_basic",
            "hotel_guest_female_mid",
            "hotel_guest_male_mid",
            "hotel_guest_female_upper",
            "hotel_guest_male_upper"
        };

        // Speeds are in room-cells per second (128px = 1 cell).
        static readonly MovementPattern[] OfficePatterns =
        {
            new("desk_pace", 0.85f, 0.35f, 1.1f, WaypointStyle.PingPong),
            new("corridor_commute", 1.35f, 0.1f, 3.6f, WaypointStyle.PingPong),
            new("meeting_loop", 1.0f, 0.85f, 2.0f, WaypointStyle.Loop),
            new("floor_circuit", 1.15f, 0.25f, 3.0f, WaypointStyle.Loop),
            new("executive_linger", 0.7f, 1.5f, 1.5f, WaypointStyle.Wander),
            new("corner_route", 1.25f, 0.4f, 4.2f, WaypointStyle.PingPong)
        };

        static readonly MovementPattern[] HotelPatterns =
        {
            new("lobby_wander", 0.75f, 0.9f, 2.4f, WaypointStyle.Wander),
            new("hall_stroll", 0.85f, 0.45f, 3.2f, WaypointStyle.PingPong),
            new("room_and_lobby", 0.8f, 1.1f, 2.2f, WaypointStyle.Loop),
            new("amenity_loop", 0.95f, 0.7f, 2.8f, WaypointStyle.Loop),
            new("leisure_drift", 0.6f, 1.8f, 1.8f, WaypointStyle.Wander),
            new("direct_check_in", 1.05f, 0.3f, 3.8f, WaypointStyle.PingPong)
        };

        static readonly string[] CondoVariants =
        {
            "condo_resident_female_basic",
            "condo_resident_male_basic",
            "condo_resident_female_mid",
            "condo_resident_male_mid",
            "condo_resident_female_upper",
            "condo_resident_male_upper"
        };

        static readonly MovementPattern[] CondoPatterns =
        {
            new("unit_pace", 0.7f, 0.6f, 1.2f, WaypointStyle.PingPong),
            new("evening_stroll", 0.9f, 0.4f, 2.6f, WaypointStyle.PingPong),
            new("kitchen_loop", 0.75f, 0.9f, 1.8f, WaypointStyle.Loop),
            new("living_room_loop", 0.85f, 0.55f, 2.2f, WaypointStyle.Loop),
            new("penthouse_linger", 0.55f, 1.7f, 2.0f, WaypointStyle.Wander),
            new("corner_terrace", 0.8f, 0.8f, 3.4f, WaypointStyle.PingPong)
        };

        static readonly string[] StreetVariants =
        {
            "street_visitor_female_basic",
            "street_visitor_male_basic"
        };

        static readonly string[] EventVariants =
        {
            "event_visitor_female_mid",
            "event_visitor_male_mid"
        };

        static readonly MovementPattern[] StreetPatterns =
        {
            new("shop_wander", 0.8f, 0.7f, 2.2f, WaypointStyle.Wander),
            new("sidewalk_pace", 1.05f, 0.2f, 3.4f, WaypointStyle.PingPong)
        };

        static readonly MovementPattern[] EventPatterns =
        {
            new("conference_loop", 0.85f, 0.8f, 2.0f, WaypointStyle.Loop),
            new("session_walk", 1.05f, 0.35f, 3.0f, WaypointStyle.PingPong)
        };
    }
}
