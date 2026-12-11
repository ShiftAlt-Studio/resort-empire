using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using ResortEmpire.Core;

namespace ResortEmpire.Tests.EditMode
{
    public sealed class TestHarness
    {
        private readonly List<GameObject> spawned = new List<GameObject>();

        public GameState GameState { get; private set; }
        public BuildingRegistry BuildingRegistry { get; private set; }
        public WorkerAllocation WorkerAllocation { get; private set; }
        public StaffHiringService StaffHiring { get; private set; }
        public BuildingUpgradeService BuildingUpgrade { get; private set; }
        public AreaActivationService AreaActivation { get; private set; }
        public NeedAggregator NeedAggregator { get; private set; }
        public WaveSatisfaction WaveSatisfaction { get; private set; }
        public WaveRewardService WaveReward { get; private set; }
        public SpeedUpService SpeedUp { get; private set; }
        public SpecialistService Specialist { get; private set; }
        public VipOfferService VipOffer { get; private set; }
        public VipVisitService VipVisit { get; private set; }
        public VipRewardService VipReward { get; private set; }
        public WavePauseController WavePause { get; private set; }
        public PersistentProgressService PersistentProgress { get; private set; }

        public Building Reception { get; private set; }
        public Building Restaurant { get; private set; }
        public Building BeachBar { get; private set; }
        public Building Pool { get; private set; }
        public Building Bungalows { get; private set; }
        public Building Spa { get; private set; }

        public TestHarness(bool registerStarterBuildings = true, bool clearSaveKeys = true)
        {
            if (clearSaveKeys)
                ClearSaveKeys();
            GameState.ResetInstanceForTests();

            var root = CreateObject("TestRoot");
            GameState = root.AddComponent<GameState>();
            GameState.Initialize();
            Assert.AreSame(GameState, GameState.Instance);

            BuildingRegistry = root.AddComponent<BuildingRegistry>();

            Reception = CreateBuilding(BuildingType.Reception, GuestNeedType.Rooms, 1, registerStarterBuildings);
            BeachBar = CreateBuilding(BuildingType.BeachBar, GuestNeedType.Drinks, 1, registerStarterBuildings);
            Restaurant = CreateBuilding(BuildingType.Restaurant, GuestNeedType.Food, 1, registerStarterBuildings);

            Pool = CreateBuilding(BuildingType.Pool, GuestNeedType.Relax, 1, false);
            Pool.gameObject.SetActive(false);

            Bungalows = CreateBuilding(BuildingType.Bungalows, GuestNeedType.OceanView, 1, false);
            Bungalows.gameObject.SetActive(false);

            Spa = CreateBuilding(BuildingType.Spa, GuestNeedType.Relax, 1, false);
            Spa.gameObject.SetActive(false);

            WorkerAllocation = root.AddComponent<WorkerAllocation>();
            WorkerAllocation.Initialize(BuildingRegistry);

            StaffHiring = root.AddComponent<StaffHiringService>();
            StaffHiring.Initialize(WorkerAllocation, BuildingRegistry);

            BuildingUpgrade = root.AddComponent<BuildingUpgradeService>();

            AreaActivation = root.AddComponent<AreaActivationService>();
            AreaActivation.Initialize(BuildingRegistry, WorkerAllocation);
            AreaActivation.ConfigureArea(AreaType.Pool, GuestNeedType.Relax, Pool, null, 0);
            AreaActivation.ConfigureArea(AreaType.Bungalows, GuestNeedType.OceanView, Bungalows, null, 0);
            AreaActivation.ConfigureArea(AreaType.Spa, GuestNeedType.Relax, Spa, null, 1);

            NeedAggregator = root.AddComponent<NeedAggregator>();
            WaveSatisfaction = root.AddComponent<WaveSatisfaction>();
            WaveSatisfaction.Initialize(NeedAggregator, BuildingRegistry);

            SpeedUp = root.AddComponent<SpeedUpService>();
            SpeedUp.Initialize(BuildingRegistry);

            WaveReward = root.AddComponent<WaveRewardService>();
            WaveReward.Initialize(WaveSatisfaction, NeedAggregator, WorkerAllocation, SpeedUp);

            Specialist = root.AddComponent<SpecialistService>();

            VipOffer = root.AddComponent<VipOfferService>();
            VipOffer.Initialize();

            VipVisit = root.AddComponent<VipVisitService>();
            VipVisit.Initialize(VipOffer, null);

            VipReward = root.AddComponent<VipRewardService>();
            VipReward.Initialize(VipVisit);

            WavePause = root.AddComponent<WavePauseController>();
            WavePause.Initialize(
                null,
                NeedAggregator,
                null,
                WorkerAllocation,
                WaveSatisfaction,
                WaveReward,
                SpeedUp,
                VipOffer,
                VipVisit,
                null);

            PersistentProgress = root.AddComponent<PersistentProgressService>();
            PersistentProgress.Initialize(
                AreaActivation,
                WorkerAllocation,
                BuildingRegistry,
                StaffHiring,
                Specialist,
                SpeedUp,
                VipOffer,
                VipVisit,
                VipReward,
                WaveReward);
        }

        public Building CreateBuilding(BuildingType type, GuestNeedType need, int level, bool registerInRegistry)
        {
            var go = CreateObject($"Building_{type}");
            var b = go.AddComponent<Building>();
            b.Configure(type, need, level);
            if (registerInRegistry && BuildingRegistry != null)
                BuildingRegistry.Register(b);
            return b;
        }

        public GameObject CreateObject(string name)
        {
            var go = new GameObject(name);
            spawned.Add(go);
            return go;
        }

        public void DisposeSceneObjectsOnly()
        {
            for (int i = spawned.Count - 1; i >= 0; i--)
            {
                if (spawned[i] != null)
                    Object.DestroyImmediate(spawned[i]);
            }
            spawned.Clear();
            GameState.ResetInstanceForTests();
        }

        public void Dispose()
        {
            DisposeSceneObjectsOnly();
            ClearSaveKeys();
        }

        public static void ClearSaveKeys()
        {
            PlayerPrefs.DeleteKey(PersistentProgressService.SaveKey);
            PlayerPrefs.DeleteKey(WavePauseController.SaveKey);
            PlayerPrefs.DeleteKey("ResortEmpire.Specialists.v1");
            PlayerPrefs.Save();
        }
    }
}