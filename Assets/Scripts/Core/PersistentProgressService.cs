using System;
using System.Collections.Generic;
using UnityEngine;

namespace ResortEmpire.Core
{
    public enum SaveLoadResult
    {
        Loaded,
        NoSaveData,
        CorruptedData
    }

    [Serializable]
    public struct SavedBuildingLevel
    {
        public BuildingType buildingType;
        public int level;
        public bool hasManager;
    }

    [Serializable]
    public class PersistentSaveData
    {
        public int version = 2;
        public int waveNumber = 1;
        public int coins = 1000;
        public int energy = 45;
        public int resortValue = 700;
        public int materials = 0;
        public int gems = 0;
        public int reputation = 0;
        public bool firstPerfectStayRewarded = false;
        public int availableWorkers = 2;
        public int workersHiredCount = 0;

        public int tutorialStep = 0;
        public bool tutorialCompleted = false;
        public bool tutorialProgressSaved = false;

        public List<AreaType> unlockedAreas = new List<AreaType>();
        public List<GuestNeedType> unlockedNeeds = new List<GuestNeedType>();
        public List<SavedBuildingLevel> buildingLevels = new List<SavedBuildingLevel>();
        public bool[] staffedNeeds = Array.Empty<bool>();
        public int[] workerCounts;
        public List<SpecialistType> hiredSpecialists = new List<SpecialistType>();

        public bool[] speedUpUsed;
        public float[] speedUpRemaining;

        public VipOfferSnapshot vipOffer;
        public VipVisitSnapshot vipVisit;
        public VipRewardSnapshot vipRewards;

        public bool waveCompletePendingClaim;
        public WaveRewardSummary lastWaveRewardSummary;
        public int lastGrantedWaveNumber = -1;
        public bool playerActedInCurrentWave;
    }

    [DefaultExecutionOrder(-50)]
    public class PersistentProgressService : MonoBehaviour
    {
        public const string SaveKey = "ResortEmpire.PersistentProgress.v1";

        [SerializeField] private AreaActivationService areaActivationService;
        [SerializeField] private WorkerAllocation workerAllocation;
        [SerializeField] private BuildingRegistry buildingRegistry;
        [SerializeField] private StaffHiringService staffHiringService;
        [SerializeField] private SpecialistService specialistService;
        [SerializeField] private SpeedUpService speedUpService;
        [SerializeField] private VipOfferService vipOfferService;
        [SerializeField] private VipVisitService vipVisitService;
        [SerializeField] private VipRewardService vipRewardService;
        [SerializeField] private WaveRewardService waveRewardService;

        private bool isApplyingSave;
        private bool subscribed;
        private int tutorialStep;
        private bool tutorialCompleted;
        private bool tutorialProgressSaved;

        public int SavedTutorialStep => tutorialStep;
        public bool SavedTutorialCompleted => tutorialCompleted;
        public bool HasTutorialProgress => tutorialProgressSaved;
        public SaveLoadResult LastLoadResult { get; private set; } = SaveLoadResult.NoSaveData;

        private void Start()
        {
            Initialize();
            LoadProgress();
        }

        public void Initialize(
            AreaActivationService areas = null,
            WorkerAllocation workers = null,
            BuildingRegistry registry = null,
            StaffHiringService staffHiring = null,
            SpecialistService specialists = null,
            SpeedUpService speed = null,
            VipOfferService vipOffer = null,
            VipVisitService vipVisit = null,
            VipRewardService vipReward = null,
            WaveRewardService waveReward = null)
        {
            UnsubscribeEvents();

            areaActivationService = areas != null ? areas : (areaActivationService != null ? areaActivationService : FindAnyObjectByType<AreaActivationService>());
            workerAllocation = workers != null ? workers : (workerAllocation != null ? workerAllocation : FindAnyObjectByType<WorkerAllocation>());
            buildingRegistry = registry != null ? registry : (buildingRegistry != null ? buildingRegistry : FindAnyObjectByType<BuildingRegistry>());
            staffHiringService = staffHiring != null ? staffHiring : (staffHiringService != null ? staffHiringService : FindAnyObjectByType<StaffHiringService>());
            specialistService = specialists != null ? specialists : (specialistService != null ? specialistService : FindAnyObjectByType<SpecialistService>());
            speedUpService = speed != null ? speed : (speedUpService != null ? speedUpService : FindAnyObjectByType<SpeedUpService>());
            vipOfferService = vipOffer != null ? vipOffer : (vipOfferService != null ? vipOfferService : FindAnyObjectByType<VipOfferService>());
            vipVisitService = vipVisit != null ? vipVisit : (vipVisitService != null ? vipVisitService : FindAnyObjectByType<VipVisitService>());
            vipRewardService = vipReward != null ? vipReward : (vipRewardService != null ? vipRewardService : FindAnyObjectByType<VipRewardService>());
            waveRewardService = waveReward != null ? waveReward : (waveRewardService != null ? waveRewardService : FindAnyObjectByType<WaveRewardService>());

            SubscribeEvents();
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) SaveProgress();
        }

        private void OnApplicationQuit()
        {
            SaveProgress();
        }

        private void SubscribeEvents()
        {
            if (subscribed) return;

            if (GameState.Instance != null)
            {
                GameState.Instance.CoinsChanged += OnAnyIntChanged;
                GameState.Instance.EnergyChanged += OnAnyIntChanged;
                GameState.Instance.ResortValueChanged += OnAnyIntChanged;
                GameState.Instance.MaterialsChanged += OnAnyIntChanged;
                GameState.Instance.GemsChanged += OnAnyIntChanged;
                GameState.Instance.ReputationChanged += OnAnyIntChanged;
                GameState.Instance.NeedUnlocked += OnNeedUnlocked;
                GameState.Instance.OnStateChanged += OnStateChanged;
            }

            if (areaActivationService != null)
                areaActivationService.AreaActivated += OnAreaActivated;

            if (workerAllocation != null)
                workerAllocation.WorkerMoved += OnWorkerMoved;

            if (specialistService != null)
                specialistService.SpecialistHired += OnSpecialistHired;

            if (speedUpService != null)
                speedUpService.SpeedUpChanged += OnSpeedUpChanged;

            if (vipOfferService != null)
                vipOfferService.OfferChanged += OnVipOfferChanged;

            if (vipVisitService != null)
            {
                vipVisitService.VisitStarted += OnAnyVoidChanged;
                vipVisitService.VisitChanged += OnAnyVoidChanged;
                vipVisitService.VisitEnded += OnVipVisitEnded;
            }

            if (vipRewardService != null)
            {
                vipRewardService.RewardsGranted += OnVipRewardsChanged;
                vipRewardService.RewardsClaimed += OnVipRewardsChanged;
            }

            if (waveRewardService != null)
            {
                waveRewardService.RewardsGranted += OnWaveRewardsChanged;
                waveRewardService.RewardsClaimed += OnWaveRewardsChanged;
            }

            foreach (Building b in CollectAllBuildings())
            {
                if (b != null)
                {
                    b.LevelChanged += OnBuildingLevelChanged;
                    b.ManagerChanged += OnBuildingManagerChanged;
                }
            }

            subscribed = true;
        }

        private void UnsubscribeEvents()
        {
            if (!subscribed) return;

            if (GameState.Instance != null)
            {
                GameState.Instance.CoinsChanged -= OnAnyIntChanged;
                GameState.Instance.EnergyChanged -= OnAnyIntChanged;
                GameState.Instance.ResortValueChanged -= OnAnyIntChanged;
                GameState.Instance.MaterialsChanged -= OnAnyIntChanged;
                GameState.Instance.GemsChanged -= OnAnyIntChanged;
                GameState.Instance.ReputationChanged -= OnAnyIntChanged;
                GameState.Instance.NeedUnlocked -= OnNeedUnlocked;
                GameState.Instance.OnStateChanged -= OnStateChanged;
            }

            if (areaActivationService != null)
                areaActivationService.AreaActivated -= OnAreaActivated;

            if (workerAllocation != null)
                workerAllocation.WorkerMoved -= OnWorkerMoved;

            if (specialistService != null)
                specialistService.SpecialistHired -= OnSpecialistHired;

            if (speedUpService != null)
                speedUpService.SpeedUpChanged -= OnSpeedUpChanged;

            if (vipOfferService != null)
                vipOfferService.OfferChanged -= OnVipOfferChanged;

            if (vipVisitService != null)
            {
                vipVisitService.VisitStarted -= OnAnyVoidChanged;
                vipVisitService.VisitChanged -= OnAnyVoidChanged;
                vipVisitService.VisitEnded -= OnVipVisitEnded;
            }

            if (vipRewardService != null)
            {
                vipRewardService.RewardsGranted -= OnVipRewardsChanged;
                vipRewardService.RewardsClaimed -= OnVipRewardsChanged;
            }

            if (waveRewardService != null)
            {
                waveRewardService.RewardsGranted -= OnWaveRewardsChanged;
                waveRewardService.RewardsClaimed -= OnWaveRewardsChanged;
            }

            foreach (Building b in CollectAllBuildings())
            {
                if (b != null)
                {
                    b.LevelChanged -= OnBuildingLevelChanged;
                    b.ManagerChanged -= OnBuildingManagerChanged;
                }
            }

            subscribed = false;
        }

        private void OnAnyVoidChanged() => SaveProgress();
        private void OnAnyIntChanged(int _) => SaveProgress();
        private void OnNeedUnlocked(GuestNeedType _) => SaveProgress();
        private void OnAreaActivated(AreaType _) => SaveProgress();
        private void OnWorkerMoved(GuestNeedType _, GuestNeedType __) => SaveProgress();
        private void OnSpecialistHired(SpecialistType _) => SaveProgress();
        private void OnSpeedUpChanged(GuestNeedType _) => SaveProgress();
        private void OnVipOfferChanged(VipOffer _) => SaveProgress();
        private void OnVipVisitEnded(VipVisitResult _) => SaveProgress();
        private void OnVipRewardsChanged(VipRewardSummary _) => SaveProgress();
        private void OnWaveRewardsChanged(WaveRewardSummary _) => SaveProgress();
        private void OnBuildingLevelChanged(Building _, int __) => SaveProgress();
        private void OnBuildingManagerChanged(Building _, bool __) => SaveProgress();

        private void OnStateChanged(ResortState state)
        {
            if (state == ResortState.AWAITING_WAVE ||
                state == ResortState.WAVE_COMPLETE ||
                state == ResortState.WAVE_PAUSED)
            {
                SaveProgress();
            }
        }

        public void SaveProgress()
        {
            if (isApplyingSave || GameState.Instance == null) return;

            var data = new PersistentSaveData
            {
                version = 2,
                waveNumber = GameState.Instance.CurrentWaveNumber,
                coins = GameState.Instance.Coins,
                energy = GameState.Instance.Energy,
                resortValue = GameState.Instance.ResortValue,
                materials = GameState.Instance.Materials,
                gems = GameState.Instance.Gems,
                reputation = GameState.Instance.Reputation,
                firstPerfectStayRewarded = GameState.Instance.FirstPerfectStayRewarded,
                availableWorkers = GameState.Instance.AvailableWorkers,
                workersHiredCount = staffHiringService != null ? staffHiringService.WorkersHiredCount : 0,

                tutorialStep = this.tutorialStep,
                tutorialCompleted = this.tutorialCompleted,
                tutorialProgressSaved = this.tutorialProgressSaved,
                unlockedNeeds = GameState.Instance.GetUnlockedNeedsSnapshot(),
                unlockedAreas = areaActivationService != null
                    ? areaActivationService.GetUnlockedAreasSnapshot()
                    : new List<AreaType>(),
                staffedNeeds = workerAllocation != null
                    ? workerAllocation.GetStaffedSnapshot()
                    : Array.Empty<bool>(),
                workerCounts = workerAllocation != null
                    ? workerAllocation.GetWorkerCountsSnapshot()
                    : Array.Empty<int>(),
                hiredSpecialists = specialistService != null
                    ? specialistService.GetHiredSnapshot()
                    : new List<SpecialistType>(),
                vipOffer = vipOfferService != null ? vipOfferService.GetSnapshot() : null,
                vipVisit = vipVisitService != null ? vipVisitService.GetSnapshot() : null,
                vipRewards = vipRewardService != null ? vipRewardService.GetSnapshot() : null,
                waveCompletePendingClaim =
                    (waveRewardService != null && waveRewardService.HasUnclaimedRewards) ||
                    GameState.Instance.CurrentState == ResortState.WAVE_COMPLETE,
                lastWaveRewardSummary = waveRewardService != null ? waveRewardService.LastSummary : default,
                lastGrantedWaveNumber = waveRewardService != null ? waveRewardService.LastGrantedWaveNumber : -1,
                playerActedInCurrentWave = waveRewardService != null && waveRewardService.PlayerActedInCurrentWave
            };

            if (speedUpService != null)
                speedUpService.GetSnapshot(out data.speedUpUsed, out data.speedUpRemaining);

            foreach (Building b in CollectAllBuildings())
            {
                if (b == null) continue;
                data.buildingLevels.Add(new SavedBuildingLevel
                {
                    buildingType = b.Type,
                    level = b.Level,
                    hasManager = b.HasManager
                });
            }

            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(data));
            PlayerPrefs.Save();
        }

        public SaveLoadResult LoadProgress()
        {
            if (GameState.Instance == null || !PlayerPrefs.HasKey(SaveKey))
            {
                LastLoadResult = SaveLoadResult.NoSaveData;
                return LastLoadResult;
            }

            string json = PlayerPrefs.GetString(SaveKey, string.Empty);
            if (string.IsNullOrEmpty(json))
            {
                HandleCorruptedSave("Save string is empty.");
                return LastLoadResult;
            }

            PersistentSaveData data;
            try
            {
                data = JsonUtility.FromJson<PersistentSaveData>(json);
            }
            catch (Exception e)
            {
                HandleCorruptedSave($"JSON parse error: {e.Message}");
                return LastLoadResult;
            }

            if (!IsValidSaveData(data))
            {
                HandleCorruptedSave("Save data failed integrity validation.");
                return LastLoadResult;
            }

            tutorialStep = Mathf.Max(0, data.tutorialStep);
            tutorialCompleted = data.tutorialCompleted;
            tutorialProgressSaved = data.tutorialProgressSaved;

            isApplyingSave = true;
            try
            {
                if (areaActivationService != null)
                    areaActivationService.RestoreUnlockedAreas(data.unlockedAreas);

                GameState.Instance.RestoreUnlockedNeeds(data.unlockedNeeds);
                GameState.Instance.RestoreMaterials(data.materials);
                GameState.Instance.RestoreGems(data.gems, data.firstPerfectStayRewarded);
                GameState.Instance.RestoreReputation(data.reputation);

                if (data.buildingLevels != null)
                {
                    List<Building> allBuildings = CollectAllBuildings();
                    foreach (SavedBuildingLevel saved in data.buildingLevels)
                    {
                        if (!Enum.IsDefined(typeof(BuildingType), saved.buildingType))
                            continue;

                        Building b = allBuildings.Find(x => x != null && x.Type == saved.buildingType);
                        if (b != null)
                        {
                            b.SetLevel(Mathf.Clamp(saved.level, 1, Building.MaxLevel));
                            b.SetManager(saved.hasManager && b.Type != BuildingType.Spa);
                        }
                    }
                }

                GameState.Instance.SetWorkers(data.availableWorkers);
                if (workerAllocation != null)
                {
                    if (data.workerCounts != null && data.workerCounts.Length > 0)
                        workerAllocation.RestoreWorkerCountsSnapshot(data.workerCounts);
                    else if (data.staffedNeeds != null)
                        workerAllocation.RestoreStaffedSnapshot(data.staffedNeeds);
                }

                if (staffHiringService != null)
                    staffHiringService.RestoreWorkersHiredCount(data.workersHiredCount);

                if (specialistService != null)
                    specialistService.RestoreHiredSnapshot(data.hiredSpecialists);

                if (speedUpService != null)
                    speedUpService.RestoreState(data.speedUpUsed, data.speedUpRemaining);

                if (vipOfferService != null && data.vipOffer != null)
                    vipOfferService.RestoreSnapshot(data.vipOffer);

                if (vipVisitService != null && data.vipVisit != null)
                    vipVisitService.RestoreSnapshot(data.vipVisit);

                if (vipRewardService != null && data.vipRewards != null)
                    vipRewardService.RestoreSnapshot(data.vipRewards);

                if (waveRewardService != null)
                {
                    waveRewardService.RestoreState(
                        data.lastWaveRewardSummary,
                        data.waveCompletePendingClaim,
                        data.playerActedInCurrentWave,
                        data.lastGrantedWaveNumber);
                }

                ResortState targetState = data.waveCompletePendingClaim
                    ? ResortState.WAVE_COMPLETE
                    : ResortState.AWAITING_WAVE;

                if (GameState.Instance.CurrentState != ResortState.WAVE_INCOMING
                    && GameState.Instance.CurrentState != ResortState.WAVE_ACTIVE)
                {
                    GameState.Instance.RestoreSnapshot(
                        data.waveNumber,
                        data.coins,
                        data.energy,
                        data.resortValue,
                        targetState,
                        data.unlockedNeeds
                    );
                }

                LastLoadResult = SaveLoadResult.Loaded;
                Debug.Log($"[PersistentProgressService] Loaded progress: Wave {data.waveNumber}, State {targetState}, Coins {data.coins}, Energy {data.energy}, ResortValue {data.resortValue}, Materials {data.materials}, Gems {data.gems}, Reputation {data.reputation}, Workers {data.availableWorkers}.");
            }
            finally
            {
                isApplyingSave = false;
            }

            return LastLoadResult;
        }

        private static bool IsValidSaveData(PersistentSaveData data)
        {
            if (data == null) return false;
            if (data.waveNumber < 1 || data.waveNumber > WaveTable.TotalWaves) return false;
            if (data.coins < 0 || data.energy < 0 || data.resortValue < 0 ||
                data.materials < 0 || data.gems < 0 || data.reputation < 0 ||
                data.availableWorkers < 0 || data.workersHiredCount < 0)
            {
                return false;
            }

            if (data.buildingLevels != null)
            {
                foreach (SavedBuildingLevel b in data.buildingLevels)
                {
                    if (b.level < 1 || b.level > Building.MaxLevel)
                        return false;
                }
            }

            return true;
        }

        private void HandleCorruptedSave(string reason)
        {
            LastLoadResult = SaveLoadResult.CorruptedData;
            Debug.LogWarning($"[PersistentProgressService] Corrupted save data detected ({reason}). Clearing corrupted entry and falling back to default state.");
            if (PlayerPrefs.HasKey(SaveKey))
            {
                PlayerPrefs.DeleteKey(SaveKey);
                PlayerPrefs.Save();
            }
        }

        public void DeleteSavedProgress()
        {
            tutorialStep = 0;
            tutorialCompleted = false;
            tutorialProgressSaved = false;

            if (PlayerPrefs.HasKey(SaveKey))
            {
                PlayerPrefs.DeleteKey(SaveKey);
                PlayerPrefs.Save();
            }

            if (specialistService != null)
                specialistService.ClearSaved();
        }

        public void SaveTutorialProgress(int step, bool completed)
        {
            tutorialStep = Mathf.Max(0, step);
            tutorialCompleted = completed;
            tutorialProgressSaved = true;

            SaveProgress();
        }

        private List<Building> CollectAllBuildings()
        {
            var result = new List<Building>();
            if (buildingRegistry != null && buildingRegistry.AllBuildings != null)
            {
                foreach (Building b in buildingRegistry.AllBuildings)
                {
                    if (b != null && !result.Exists(x => x.Type == b.Type))
                        result.Add(b);
                }
            }

            Building[] sceneBuildings = FindObjectsByType<Building>(FindObjectsInactive.Include);
            foreach (Building b in sceneBuildings)
            {
                if (b != null && !result.Exists(x => x.Type == b.Type))
                    result.Add(b);
            }
            return result;
        }
    }
}