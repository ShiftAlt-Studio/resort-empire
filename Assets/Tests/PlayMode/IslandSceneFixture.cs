using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using ResortEmpire.Core;

namespace ResortEmpire.Tests.PlayMode
{
    public abstract class IslandSceneFixture
    {
        private const string IslandScene = "IslandView";
        private const string ParkingScene = "MainMenu";

        protected const float TestArrivalSeconds = 3f;
        protected const float TestServiceSeconds = 0.4f;
        protected const float WaveTimeoutSeconds = 60f;

        private static readonly string[] ProtectedKeys =
        {
            PersistentProgressService.SaveKey,
            WavePauseController.SaveKey,
            "ResortEmpire.Specialists.v1",
            "ResortEmpire.Comeback.LastActiveUtcTicks.v1",
            "ResortEmpire.Comeback.IntegritySnapshot.v1",
            "ResortEmpire.Analytics.Jsonl.v1",
            "ResortEmpire.Analytics.Wave.v1",
            "ResortEmpire.RewardedVideo.DailyChestUtcDate.v1"
        };

        private readonly Dictionary<string, string> savedValues = new Dictionary<string, string>();

        protected GameState Game;
        protected ArrivalPhase Arrival;
        protected ServiceQueueProcessor Queue;
        protected NeedAggregator Needs;
        protected WorkerAllocation Workers;
        protected WaveRewardService WaveRewardSvc;
        protected AreaActivationService Areas;
        protected VipOfferService VipOffers;
        protected VipVisitService VipVisits;
        protected VipRewardService VipRewards;
        protected WavePauseController WavePause;
        protected PersistentProgressService Progress;
        protected BuildingRegistry Buildings;

        [UnitySetUp]
        public IEnumerator SetUpIsland()
        {
            LogAssert.ignoreFailingMessages = true;
            Time.timeScale = 1f;
            BackupKeys();
            ClearKeys();
            yield return LoadIsland();
        }

        [UnityTearDown]
        public IEnumerator TearDownIsland()
        {
            Time.timeScale = 1f;
            GameState.ResetInstanceForTests();
            AsyncOperation parking = SceneManager.LoadSceneAsync(ParkingScene, LoadSceneMode.Single);
            yield return parking;
            yield return null;
            RestoreKeys();
            LogAssert.ignoreFailingMessages = false;
        }

        protected IEnumerator ReloadIsland()
        {
            GameState.ResetInstanceForTests();
            AsyncOperation parking = SceneManager.LoadSceneAsync(ParkingScene, LoadSceneMode.Single);
            yield return parking;
            yield return null;
            yield return LoadIsland();
        }

        private IEnumerator LoadIsland()
        {
            GameState.ResetInstanceForTests();
            AsyncOperation load = SceneManager.LoadSceneAsync(IslandScene, LoadSceneMode.Single);
            yield return load;
            yield return null;
            yield return null;

            Game = GameState.Instance;
            Arrival = Object.FindAnyObjectByType<ArrivalPhase>();
            Queue = Object.FindAnyObjectByType<ServiceQueueProcessor>();
            Needs = Object.FindAnyObjectByType<NeedAggregator>();
            Workers = Object.FindAnyObjectByType<WorkerAllocation>();
            WaveRewardSvc = Object.FindAnyObjectByType<WaveRewardService>();
            Areas = Object.FindAnyObjectByType<AreaActivationService>();
            VipOffers = Object.FindAnyObjectByType<VipOfferService>();
            VipVisits = Object.FindAnyObjectByType<VipVisitService>();
            VipRewards = Object.FindAnyObjectByType<VipRewardService>();
            WavePause = Object.FindAnyObjectByType<WavePauseController>();
            Progress = Object.FindAnyObjectByType<PersistentProgressService>();
            Buildings = Object.FindAnyObjectByType<BuildingRegistry>();

            Assert.IsNotNull(Game, "GameState missing in IslandView");
            Assert.IsNotNull(Arrival, "ArrivalPhase missing in IslandView");
            Assert.IsNotNull(Queue, "ServiceQueueProcessor missing in IslandView");
            Assert.IsNotNull(Needs, "NeedAggregator missing in IslandView");
            Assert.IsNotNull(Workers, "WorkerAllocation missing in IslandView");
            Assert.IsNotNull(WaveRewardSvc, "WaveRewardService missing in IslandView");
            Assert.IsNotNull(Areas, "AreaActivationService missing in IslandView");
            Assert.IsNotNull(VipOffers, "VipOfferService missing in IslandView");
            Assert.IsNotNull(VipVisits, "VipVisitService missing in IslandView");
            Assert.IsNotNull(VipRewards, "VipRewardService missing in IslandView");
            Assert.IsNotNull(WavePause, "WavePauseController missing in IslandView");
            Assert.IsNotNull(Progress, "PersistentProgressService missing in IslandView");
            Assert.IsNotNull(Buildings, "BuildingRegistry missing in IslandView");

            SetPrivateFloat(Arrival, "duration", TestArrivalSeconds);
            SetPrivateFloat(Queue, "serviceTime", TestServiceSeconds);
        }

        private static void SetPrivateFloat(object target, string field, float value)
        {
            FieldInfo info = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(info, $"Field {field} not found on {target.GetType().Name}");
            info.SetValue(target, value);
        }

        private void BackupKeys()
        {
            savedValues.Clear();
            foreach (string key in ProtectedKeys)
                savedValues[key] = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key, string.Empty) : null;
        }

        private void ClearKeys()
        {
            foreach (string key in ProtectedKeys)
                PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }

        private void RestoreKeys()
        {
            foreach (KeyValuePair<string, string> pair in savedValues)
            {
                if (pair.Value == null) PlayerPrefs.DeleteKey(pair.Key);
                else PlayerPrefs.SetString(pair.Key, pair.Value);
            }
            PlayerPrefs.Save();
        }

        protected IEnumerator WaitForState(ResortState state, float timeoutSeconds = WaveTimeoutSeconds)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (Game.CurrentState != state)
            {
                if (Time.realtimeSinceStartup > deadline)
                    Assert.Fail($"Timeout waiting for {state}, current state is {Game.CurrentState}");
                yield return null;
            }
        }

        protected IEnumerator WaitUntil(System.Func<bool> condition, string description, float timeoutSeconds = WaveTimeoutSeconds)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline)
                    Assert.Fail($"Timeout waiting for: {description}");
                yield return null;
            }
        }

        protected bool TryMoveAnyWorker()
        {
            GuestNeedType[] needs = (GuestNeedType[])System.Enum.GetValues(typeof(GuestNeedType));
            foreach (GuestNeedType source in needs)
            {
                foreach (GuestNeedType target in needs)
                {
                    if (source == target) continue;
                    if (Workers.TryMoveWorker(source, target) == MoveResult.Success)
                        return true;
                }
            }
            return false;
        }

        protected int TotalServed()
        {
            int total = 0;
            foreach (GuestNeedType need in (GuestNeedType[])System.Enum.GetValues(typeof(GuestNeedType)))
                total += Needs.GetServed(need);
            return total;
        }

        protected IEnumerator PlayWaveToCompletion()
        {
            Assert.IsTrue(Game.TryStartWave(), "Wave could not be started");
            yield return WaitUntil(() => Game.CurrentState == ResortState.WAVE_INCOMING || Game.CurrentState == ResortState.WAVE_ACTIVE, "wave to begin");
            TryMoveAnyWorker();
            yield return WaitForState(ResortState.WAVE_COMPLETE);
        }
    }
}
