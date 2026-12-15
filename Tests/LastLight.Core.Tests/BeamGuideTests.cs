using LastLight.Core;
using NUnit.Framework;

namespace LastLight.Core.Tests
{
    public class BeamGuideTests
    {
        static void Run(BeamGuide g, float seconds, bool light, bool inBeam, float step = 0.1f)
        {
            for (float t = 0; t < seconds - 0.0001f; t += step) g.Tick(step, light, inBeam);
        }

        [Test]
        public void TenSecondsInBeamArrivesAndCostsTwentyFuel()
        {
            var r = new ResourceState();
            var g = new BeamGuide(r);
            Run(g, 9.9f, true, true);
            Assert.AreEqual(GuideResult.None, g.Result);
            Run(g, 0.1f, true, true);
            Assert.AreEqual(GuideResult.Arrived, g.Result);
            Assert.AreEqual(80f, r.Fuel, 0.05f);
        }

        [Test]
        public void ProgressStopsOutsideBeamAndFiveSecondsDarkLoses()
        {
            var g = new BeamGuide(new ResourceState());
            Run(g, 3, true, true);
            Run(g, 4.9f, true, false);
            Assert.AreEqual(3f, g.LightTime, 0.01f);
            Assert.AreEqual(GuideResult.None, g.Result);
            Run(g, 0.1f, false, true);
            Assert.AreEqual(GuideResult.LostInDarkness, g.Result);
        }

        [Test]
        public void DarknessCounterResetsWhenLit()
        {
            var g = new BeamGuide(new ResourceState());
            Run(g, 4.5f, false, true);
            Run(g, 0.5f, true, true);
            Assert.AreEqual(0f, g.DarkTime, 0.001f);
            Run(g, 4.5f, false, false);
            Assert.AreEqual(GuideResult.None, g.Result);
        }

        [Test]
        public void ThirtySecondsWithoutEnoughLightTimesOut()
        {
            var g = new BeamGuide(new ResourceState());
            for (int i = 0; i < 7; i++)          // 7 × (1 с света + 3 с темноты) = 28 с, свет 7 с
            {
                Run(g, 1, true, true);
                Run(g, 3, true, false);
            }
            Assert.AreEqual(GuideResult.None, g.Result);
            Run(g, 2, true, false);
            Assert.AreEqual(GuideResult.TimedOut, g.Result);
        }

        [Test]
        public void LightCostsFuelEvenWhenMissingTheShip()
        {
            var r = new ResourceState();
            var g = new BeamGuide(r);
            Run(g, 2, true, false);
            Assert.AreEqual(96f, r.Fuel, 0.05f);
            Run(g, 2, false, false);
            Assert.AreEqual(96f, r.Fuel, 0.05f);
        }

        [Test]
        public void EmptyFuelTurnsBeamOffAndDarknessCounts()
        {
            var r = new ResourceState { Fuel = 4 };
            var g = new BeamGuide(r);
            Run(g, 2, true, true);
            Assert.AreEqual(0f, r.Fuel, 0.001f);
            Assert.AreEqual(2f, g.LightTime, 0.05f);
            Run(g, 1, true, true);
            Assert.IsFalse(g.BeamOn);
            Assert.AreEqual(2f, g.LightTime, 0.05f);
            Run(g, 4, true, true);
            Assert.AreEqual(GuideResult.LostInDarkness, g.Result);
            Assert.AreEqual(0f, r.Fuel);
        }

        [Test]
        public void ResultIsFixedOnceAndTicksAfterwardAreIgnored()
        {
            var r = new ResourceState();
            var g = new BeamGuide(r);
            int finished = 0;
            g.Finished += _ => finished++;
            Run(g, 10, true, true);
            Run(g, 10, true, false);
            Assert.AreEqual(GuideResult.Arrived, g.Result);
            Assert.AreEqual(1, finished);
            Assert.AreEqual(80f, r.Fuel, 0.05f);
        }

        [Test]
        public void ZeroOrNegativeDeltaDoesNothing()
        {
            var r = new ResourceState();
            var g = new BeamGuide(r);
            g.Tick(0, true, true);
            g.Tick(-5, true, true);
            Assert.AreEqual(0f, g.Elapsed);
            Assert.AreEqual(100f, r.Fuel);
        }
    }

    public class BeamGeometryTests
    {
        [Test]
        public void HitsInsideConeAndRange()
        {
            // луч из (0,0) вверх (90°), полуширина 15°, дальность 10
            Assert.IsTrue(BeamGeometry.IsLit(0, 0, 90, 15, 10, 0, 5));
            Assert.IsTrue(BeamGeometry.IsLit(0, 0, 90, 15, 10, 1, 5));      // ~11°
            Assert.IsFalse(BeamGeometry.IsLit(0, 0, 90, 15, 10, 3, 5));     // ~31°
            Assert.IsFalse(BeamGeometry.IsLit(0, 0, 90, 15, 10, 0, 11));    // дальше луча
            Assert.IsFalse(BeamGeometry.IsLit(0, 0, 90, 15, 10, 0, -5));    // позади
        }

        [Test]
        public void AngleDifferenceWrapsAround()
        {
            Assert.AreEqual(20f, BeamGeometry.AngleDelta(350, 10), 0.001f);
            Assert.AreEqual(20f, BeamGeometry.AngleDelta(10, 350), 0.001f);
            Assert.IsTrue(BeamGeometry.IsLit(0, 0, 355, 15, 10, 5, 0.5f));
        }
    }
}
