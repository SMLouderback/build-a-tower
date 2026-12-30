using System.Collections.Generic;
using System.Reflection;
using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class CrimeProximityCacheTests
    {
        [Test]
        public void Cached_check_matches_full_scan_after_membership_and_floor_changes()
        {
            var system = new AgentSystem(new TransitRouter(new StairsPathfinder(), new ElevatorSystem()));
            var field = typeof(AgentSystem).GetField("_agents", BindingFlags.Instance | BindingFlags.NonPublic);
            var list = (TrackedList<Agent>)field.GetValue(system);
            var worker = new Agent(1, AgentRole.OfficeWorker, null, new Vector2Int(0, 1)) { Phase = AgentPhase.Working };
            var visitor = new Agent(2, AgentRole.StreetVisitor, null, new Vector2Int(1, 1)) { Phase = AgentPhase.Moving };
            var criminal = new Agent(3, AgentRole.Criminal, null, new Vector2Int(2, 1)) { Phase = AgentPhase.Moving };
            list.Add(worker);
            list.Add(visitor);

            void Check(bool expected)
            {
                worker.Stress = 0f;
                system.UpdateCachedCrimeProximityStress(worker, 10f);
                var actual = worker.Stress;
                worker.Stress = 0f;
                AgentSystem.UpdateCrimeProximityStress(worker, list, 10f);
                Assert.AreEqual(worker.Stress, actual, 0.001f);
                Assert.AreEqual(expected, actual > 0f);
            }

            Check(false);
            list.Remove(visitor);
            list.Add(criminal);
            Check(true);
            criminal.Cell = new Vector2Int(2, 2);
            Check(false);
            criminal.Cell = new Vector2Int(2, 1);
            criminal.Phase = AgentPhase.Outside;
            Check(false);
            criminal.Phase = AgentPhase.Moving;
            Check(true);
            list.Remove(criminal);
            list.Add(visitor);
            Check(false);
        }

        [Test]
        public void Cached_check_ignores_criminal_removed_by_capture()
        {
            var system = new AgentSystem(new TransitRouter(new StairsPathfinder(), new ElevatorSystem()));
            var field = typeof(AgentSystem).GetField("_agents", BindingFlags.Instance | BindingFlags.NonPublic);
            var list = (TrackedList<Agent>)field.GetValue(system);
            var worker = new Agent(1, AgentRole.OfficeWorker, null, new Vector2Int(0, 1)) { Phase = AgentPhase.Working };
            var guard = new Agent(2, AgentRole.Security, null, new Vector2Int(1, 1)) { Phase = AgentPhase.Working };
            var criminal = new Agent(3, AgentRole.Criminal, null, new Vector2Int(2, 1)) { Phase = AgentPhase.Moving };
            list.Add(worker);
            list.Add(guard);
            list.Add(criminal);

            system.UpdateCachedCrimeProximityStress(worker, 10f);
            Assert.Greater(worker.Stress, 0f);

            var crime = new CrimeSystem();
            crime.SetCrime(1, 50f);
            Assert.AreEqual(1, system.CaptureCriminalsNow(crime));

            worker.Stress = 0f;
            system.UpdateCachedCrimeProximityStress(worker, 10f);
            Assert.AreEqual(0f, worker.Stress, 0.001f);
        }
    }
}
