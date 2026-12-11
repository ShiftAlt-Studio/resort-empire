using NUnit.Framework;
using ResortEmpire.Core;

namespace ResortEmpire.Tests.EditMode
{
    public class WorkerAllocationAndStaffTests
    {
        private TestHarness env;

        [SetUp]
        public void SetUp() => env = new TestHarness();

        [TearDown]
        public void TearDown() => env.Dispose();

        [Test]
        public void WorkerAllocation_InitialStateAndValidMove_WorkCorrectly()
        {
            Assert.AreEqual(2, env.WorkerAllocation.AssignedWorkerCount);
            Assert.AreEqual(1, env.WorkerAllocation.EmptyBuildingCount);
            Assert.IsTrue(env.WorkerAllocation.HasDeficit);
            Assert.IsTrue(env.WorkerAllocation.IsStaffed(GuestNeedType.Rooms));
            Assert.IsTrue(env.WorkerAllocation.IsStaffed(GuestNeedType.Drinks));
            Assert.IsFalse(env.WorkerAllocation.IsStaffed(GuestNeedType.Food));

            MoveResult result = env.WorkerAllocation.TryMoveWorker(GuestNeedType.Drinks, GuestNeedType.Food);

            Assert.AreEqual(MoveResult.Success, result);
            Assert.IsFalse(env.WorkerAllocation.IsStaffed(GuestNeedType.Drinks));
            Assert.IsTrue(env.WorkerAllocation.IsStaffed(GuestNeedType.Food));
        }

        [Test]
        public void WorkerAllocation_BlocksInvalidMoves_SameSourceEmptyTargetFullOrLocked()
        {
            Assert.AreEqual(MoveResult.SameBuilding,
                env.WorkerAllocation.TryMoveWorker(GuestNeedType.Rooms, GuestNeedType.Rooms));

            Assert.AreEqual(MoveResult.NoWorkerAtSource,
                env.WorkerAllocation.TryMoveWorker(GuestNeedType.Food, GuestNeedType.Rooms));

            // Lv1 Drinks has 1 worker slot and is already staffed
            Assert.AreEqual(MoveResult.TargetAlreadyStaffed,
                env.WorkerAllocation.TryMoveWorker(GuestNeedType.Rooms, GuestNeedType.Drinks));

            // Relax (Pool) is not unlocked/registered yet
            Assert.AreEqual(MoveResult.NoBuilding,
                env.WorkerAllocation.TryMoveWorker(GuestNeedType.Rooms, GuestNeedType.Relax));
        }

        [Test]
        public void WorkerAllocation_MultiSlotBuilding_AllowsMultipleWorkers()
        {
            env.Restaurant.SetLevel(4); // 2 worker slots
            Assert.AreEqual(2, env.WorkerAllocation.GetFreeSlots(GuestNeedType.Food));

            Assert.AreEqual(MoveResult.Success,
                env.WorkerAllocation.TryMoveWorker(GuestNeedType.Rooms, GuestNeedType.Food));
            Assert.AreEqual(MoveResult.Success,
                env.WorkerAllocation.TryMoveWorker(GuestNeedType.Drinks, GuestNeedType.Food));

            Assert.AreEqual(2, env.WorkerAllocation.GetWorkerCount(GuestNeedType.Food));
            Assert.AreEqual(0, env.WorkerAllocation.GetFreeSlots(GuestNeedType.Food));
        }

        [Test]
        public void StaffHiring_EnforcesWorkerCapCostScalingCoinsAndPhase()
        {
            // 3 starter buildings at Lv1 -> TotalWorkerSlots = 3 -> WorkerCap = floor(0.8 * 3) = 2
            // Already 2 workers assigned -> HasFreeWorkerSlot is false!
            Assert.AreEqual(2, env.StaffHiring.WorkerCap);
            Assert.AreEqual(HireResult.NoFreeSlot, env.StaffHiring.TryHireWorker(GuestNeedType.Food));

            // Upgrade Reception to Lv4 (2 slots) and Restaurant to Lv4 (2 slots) -> TotalWorkerSlots = 5 -> WorkerCap = 4
            env.Reception.SetLevel(4);
            env.Restaurant.SetLevel(4);
            Assert.AreEqual(4, env.StaffHiring.WorkerCap);

            env.GameState.AddCoins(2000);
            int firstCost = env.StaffHiring.WorkerCost; // 400
            Assert.AreEqual(HireResult.Success, env.StaffHiring.TryHireWorker(GuestNeedType.Food));
            Assert.AreEqual(firstCost + 200, env.StaffHiring.WorkerCost);

            // Hire 4th worker -> reaches cap 4
            Assert.AreEqual(HireResult.Success, env.StaffHiring.TryHireWorker(GuestNeedType.Food));
            Assert.AreEqual(4, env.WorkerAllocation.AssignedWorkerCount);

            // 5th worker blocked by cap even if free slot exists in Reception
            Assert.AreEqual(HireResult.NoFreeSlot, env.StaffHiring.TryHireWorker(GuestNeedType.Rooms));

            // Manager hiring
            Assert.AreEqual(HireResult.Success, env.StaffHiring.TryHireManager(env.Reception));
            Assert.IsTrue(env.Reception.HasManager);
            Assert.AreEqual(HireResult.AlreadyHasManager, env.StaffHiring.TryHireManager(env.Reception));

            // Blocked during active wave
            env.GameState.TryStartWave();
            Assert.AreEqual(HireResult.WrongPhase, env.StaffHiring.TryHireManager(env.BeachBar));
        }
    }
}