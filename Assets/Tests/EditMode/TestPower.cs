namespace BuildATower.Tests
{
    /// <summary>
    /// Test-only helper. Production power is assigned by <c>TowerSimulation.Power()</c>, which
    /// fixtures never run. This mirrors the outcome of a healthy tower: every intact room is
    /// energized. Broken rooms stay unpowered, matching <c>TowerSimulation.Power()</c>.
    /// </summary>
    public static class TestPower
    {
        public static void Energize(TowerGrid grid)
        {
            if (grid?.Rooms == null) return;
            foreach (var room in grid.Rooms)
            {
                if (room == null) continue;
                room.Powered = !room.IsBroken;
            }
        }
    }
}
