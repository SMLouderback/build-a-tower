using NUnit.Framework;

namespace BuildATower.Tests
{
    public class CutawayPresentationTests
    {
        [Test]
        public void EaseInOutQuad_is_slow_at_ends()
        {
            Assert.AreEqual(0f, CutawayPresentation.EaseInOutQuad(0f), 0.0001f);
            Assert.AreEqual(1f, CutawayPresentation.EaseInOutQuad(1f), 0.0001f);
            Assert.Less(CutawayPresentation.EaseInOutQuad(0.25f), 0.25f);
            Assert.Greater(CutawayPresentation.EaseInOutQuad(0.75f), 0.75f);
        }

        [Test]
        public void Moving_car_eases_between_floors()
        {
            var car = new ElevatorCar
            {
                Floor = 4,
                Direction = ElevatorDirection.Up,
                State = ElevatorCarState.Moving,
                StateMinutes = ElevatorCar.MinutesPerFloor * 0.25f
            };
            var yQuarter = CutawayPresentation.CarVisualFloor(car, ElevatorCar.MinutesPerFloor, usesEase: true);
            Assert.AreEqual(4f + CutawayPresentation.EaseInOutQuad(0.25f), yQuarter, 0.0001f);

            car.StateMinutes = ElevatorCar.MinutesPerFloor * 0.5f;
            var y = CutawayPresentation.CarVisualFloor(car, ElevatorCar.MinutesPerFloor, usesEase: true);
            Assert.AreEqual(4f + CutawayPresentation.EaseInOutQuad(0.5f), y, 0.0001f);
        }

        [Test]
        public void Moving_car_later_pass_is_linear()
        {
            var car = new ElevatorCar
            {
                Floor = 2,
                Direction = ElevatorDirection.Up,
                State = ElevatorCarState.Moving,
                StateMinutes = ElevatorCar.MinutesPerPassingFloor * 0.25f
            };
            var yQuarter = CutawayPresentation.CarVisualFloor(car, ElevatorCar.MinutesPerPassingFloor, usesEase: false);
            Assert.AreEqual(2.25f, yQuarter, 0.0001f);

            car.StateMinutes = ElevatorCar.MinutesPerPassingFloor * 0.5f;
            var y = CutawayPresentation.CarVisualFloor(car, ElevatorCar.MinutesPerPassingFloor, usesEase: false);
            Assert.AreEqual(2.5f, y, 0.0001f);
        }

        [Test]
        public void Icons_fade_when_zoomed_out()
        {
            Assert.AreEqual(1f, CutawayPresentation.IconAlpha(8f), 0.001f);
            Assert.AreEqual(0f, CutawayPresentation.IconAlpha(40f), 0.001f);
            var mid = CutawayPresentation.IconAlpha(21f);
            Assert.Greater(mid, 0f);
            Assert.Less(mid, 1f);
        }

        [Test]
        public void Maintenance_score_ranks_broken_above_dirty()
        {
            Assert.Greater(
                CutawayPresentation.MaintenanceScore(true, false, false),
                CutawayPresentation.MaintenanceScore(false, true, false));
            Assert.AreEqual(0f, CutawayPresentation.MaintenanceScore(false, false, false));
        }

        [Test]
        public void Traffic_color_goes_green_yellow_red()
        {
            var low = CutawayPresentation.TrafficColor(0.05f);
            var mid = CutawayPresentation.TrafficColor(0.5f);
            var high = CutawayPresentation.TrafficColor(0.95f);
            Assert.Greater(low.g, low.r);
            Assert.Greater(mid.r, low.r);
            Assert.Greater(high.r, high.g);
        }
    }
}
