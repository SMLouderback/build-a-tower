using System.Collections.Generic;

namespace BuildATower
{
    public static class BuildMenuReveal
    {
        public enum State
        {
            Available = 0,
            Teaser = 1,
            Hidden = 2
        }

        public static State Classify(int currentStars, int requiredStars)
        {
            if (requiredStars <= currentStars) return State.Available;
            if (requiredStars == currentStars + 1) return State.Teaser;
            return State.Hidden;
        }

        public static bool IsVisible(int currentStars, int requiredStars) =>
            Classify(currentStars, requiredStars) != State.Hidden;

        public static bool IsTeaser(int currentStars, int requiredStars) =>
            Classify(currentStars, requiredStars) == State.Teaser;

        public static List<BuildCatalogFamily> Filter(List<BuildCatalogFamily> source, int currentStars)
        {
            var result = new List<BuildCatalogFamily>();
            if (source == null)
                return result;

            foreach (var family in source)
            {
                if (family == null)
                    continue;

                var copy = new BuildCatalogFamily
                {
                    Family = family.Family,
                    Label = family.Label
                };

                if (family.Subgroups != null && family.Subgroups.Count > 0)
                {
                    foreach (var subgroup in family.Subgroups)
                    {
                        if (subgroup?.Rooms == null)
                            continue;

                        var rooms = CopyVisibleRooms(subgroup.Rooms, currentStars);
                        if (rooms.Count == 0)
                            continue;

                        copy.Subgroups.Add(new BuildCatalogSubgroup
                        {
                            Subgroup = subgroup.Subgroup,
                            Label = subgroup.Label,
                            Rooms = rooms
                        });
                    }

                    if (copy.Subgroups.Count == 0)
                        continue;
                }
                else
                {
                    copy.Rooms = CopyVisibleRooms(family.Rooms, currentStars);
                    if (copy.Rooms.Count == 0)
                        continue;
                }

                result.Add(copy);
            }

            return result;
        }

        static List<RoomTypeSO> CopyVisibleRooms(List<RoomTypeSO> rooms, int currentStars)
        {
            var visible = new List<RoomTypeSO>();
            if (rooms == null)
                return visible;

            foreach (var room in rooms)
            {
                if (room != null && IsVisible(currentStars, room.requiredStars))
                    visible.Add(room);
            }

            return visible;
        }
    }
}
