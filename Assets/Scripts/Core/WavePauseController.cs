using System;
using UnityEngine;
using ResortEmpire.UI;

namespace ResortEmpire.Core
{
    [DefaultExecutionOrder(-40)]
    public class WavePauseController : MonoBehaviour
    {
        public const string SaveKey = "ResortEmpire.ActiveWaveSnapshot";

        [SerializeField] private ArrivalPhase arrivalPhase;
        [SerializeField] private NeedAggregator needAggregator;
        [SerializeField] private ServiceQueueProcessor queueProcessor;
        [SerializeField] private WorkerAllocation workerAllocation;
        [SerializeField] private WaveSatisfaction waveSatisfaction;
        [SerializeField] private WaveRewardService waveRewardService;
        [SerializeField] private SpeedUpService speedUpService;
        [SerializeField] private VipOfferService vipOfferService;
        [SerializeField] private VipVisitService vipVisitService;
        [SerializeField] private GuestSpawner guestSpawner;
        [SerializeField] private SuddenRushController suddenRush;
        [SerializeField] private KeyCode editorPauseToggleKey = KeyCode.P;

        private bool suppressSave;
        private bool subscribed;

        [Serializable]
        private class WaveSnapshot
        {
            public bool hasActiveWave;
            public int waveNumber;
            public GuestNeedType[] unlockedNeeds;
            public int coins;
            public int energy;
            public int resortValue;
            public int activeState;
            public int[] guestActiveCounts;
            public int[] guestPending;
            public int[] guestCredits;
            public SuddenRushController.RushSnapshot suddenRushSnapshot;
            public float arrivalElapsed;
            public bool arrivalRunning;
            public bool arrivalFinished;
            public int[] arrivalAdded;

            public bool demandClosed;
            public int[] arrived;
            public int[] inService;
            public int[] served;

            public float[] seatsRooms;
            public float[] seatsFood;
            public float[] seatsDrinks;
            public float[] seatsRelax;
            public float[] seatsOceanView;

            public bool[] staffedNeeds;
            public int[] workerCounts;

            public float totalWaitUnitSeconds;
            public float weightedSum;
            public float weightTotal;
            public bool satisfactionTracking;
            public bool playerActedInWave;

            public bool[] speedUpUsed;
            public float[] speedUpRemaining;

            public VipOfferSnapshot vipOfferSnapshot;
            public VipVisitSnapshot vipVisitSnapshot;
        }

        private void Start()
        {
            Initialize();
            TryRestoreSavedWave();
        }

        public void Initialize(
            ArrivalPhase arrival = null,
            NeedAggregator aggregator = null,
            ServiceQueueProcessor queue = null,
            WorkerAllocation workers = null,
            WaveSatisfaction satisfaction = null,
            WaveRewardService rewards = null,
            SpeedUpService speed = null,
            VipOfferService offer = null,
            VipVisitService visit = null,
            GuestSpawner spawner = null)
        {
            arrivalPhase = arrival != null ? arrival : (arrivalPhase != null ? arrivalPhase : FindAnyObjectByType<ArrivalPhase>());
            needAggregator = aggregator != null ? aggregator : (needAggregator != null ? needAggregator : FindAnyObjectByType<NeedAggregator>());
            queueProcessor = queue != null ? queue : (queueProcessor != null ? queueProcessor : FindAnyObjectByType<ServiceQueueProcessor>());
            workerAllocation = workers != null ? workers : (workerAllocation != null ? workerAllocation : FindAnyObjectByType<WorkerAllocation>());
            waveSatisfaction = satisfaction != null ? satisfaction : (waveSatisfaction != null ? waveSatisfaction : FindAnyObjectByType<WaveSatisfaction>());
            waveRewardService = rewards != null ? rewards : (waveRewardService != null ? waveRewardService : FindAnyObjectByType<WaveRewardService>());
            speedUpService = speed != null ? speed : (speedUpService != null ? speedUpService : FindAnyObjectByType<SpeedUpService>());
            vipOfferService = offer != null ? offer : (vipOfferService != null ? vipOfferService : FindAnyObjectByType<VipOfferService>());
            vipVisitService = visit != null ? visit : (vipVisitService != null ? vipVisitService : FindAnyObjectByType<VipVisitService>());
            guestSpawner = spawner != null ? spawner : (guestSpawner != null ? guestSpawner : FindAnyObjectByType<GuestSpawner>());

            if (suddenRush == null)
                suddenRush = FindAnyObjectByType<SuddenRushController>();

            if (!subscribed && GameState.Instance != null)
            {
                GameState.Instance.OnStateChanged += HandleStateChanged;
                subscribed = true;
            }
        }

        private void OnDestroy()
        {
            if (subscribed && GameState.Instance != null)
            {
                GameState.Instance.OnStateChanged -= HandleStateChanged;
                subscribed = false;
            }
        }

        private void Update()
        {
            if (Input.GetKeyDown(editorPauseToggleKey) && GameState.Instance != null)
            {
                if (GameState.Instance.CurrentState == ResortState.WAVE_PAUSED)
                    ResumeFromPause();
                else if (IsWaveActiveState(GameState.Instance.CurrentState))
                    PauseAndSaveWave();
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
                PauseAndSaveWave();
            else
                ResumeFromPause();
        }

        private void OnApplicationQuit()
        {
            PauseAndSaveWave();
        }

        public static bool HasSavedWave() => PlayerPrefs.HasKey(SaveKey);

        public void ClearSavedWave()
        {
            suppressSave = true;

            if (PlayerPrefs.HasKey(SaveKey))
            {
                PlayerPrefs.DeleteKey(SaveKey);
                PlayerPrefs.Save();
            }

            Debug.Log("[WavePauseController] Saved wave snapshot cleared.");
        }

        public void PauseAndSaveWave()
        {
            if (suppressSave || GameState.Instance == null) return;

            ResortState current = GameState.Instance.CurrentState;
            if (!IsWaveActiveState(current) && current != ResortState.WAVE_PAUSED)
                return;

            ResortState activeState = current == ResortState.WAVE_PAUSED
                ? GameState.Instance.PreviousState
                : current;

            if (current != ResortState.WAVE_PAUSED)
                GameState.Instance.PauseWave();

            SaveSnapshot(activeState);
            Debug.Log("[WavePauseController] Active wave paused and state saved.");
        }

        public void ResumeFromPause()
        {
            if (GameState.Instance == null) return;
            if (GameState.Instance.CurrentState == ResortState.WAVE_PAUSED)
            {
                GameState.Instance.ResumeWave();
                Debug.Log("[WavePauseController] Active wave resumed in the exact same state.");
            }
        }

        private void HandleStateChanged(ResortState state)
        {
            if (state == ResortState.WAVE_COMPLETE ||
                (state == ResortState.AWAITING_WAVE &&
                 GameState.Instance != null &&
                 GameState.Instance.PreviousState != ResortState.AWAITING_WAVE))
            {
                if (PlayerPrefs.HasKey(SaveKey))
                {
                    PlayerPrefs.DeleteKey(SaveKey);
                    PlayerPrefs.Save();
                }
            }
        }

        private void SaveSnapshot(ResortState activeWaveState)
        {
            var snap = new WaveSnapshot
            {
                hasActiveWave = true,
                waveNumber = GameState.Instance.CurrentWaveNumber,
                unlockedNeeds = GameState.Instance.GetUnlockedNeedsSnapshot().ToArray(),
                coins = GameState.Instance.Coins,
                energy = GameState.Instance.Energy,
                resortValue = GameState.Instance.ResortValue,
                activeState = (int)activeWaveState
            };

            if (arrivalPhase != null)
            {
                snap.arrivalElapsed = arrivalPhase.Elapsed;
                snap.arrivalRunning = arrivalPhase.IsRunning;
                snap.arrivalFinished = arrivalPhase.IsFinished;
                snap.arrivalAdded = arrivalPhase.GetAddedSnapshot();
            }

            if (needAggregator != null)
            {
                snap.demandClosed = needAggregator.IsDemandClosed;
                needAggregator.GetSnapshots(out snap.arrived, out snap.inService, out snap.served);
            }

            if (queueProcessor != null)
            {
                snap.seatsRooms = queueProcessor.GetSeatProgressForNeed(GuestNeedType.Rooms);
                snap.seatsFood = queueProcessor.GetSeatProgressForNeed(GuestNeedType.Food);
                snap.seatsDrinks = queueProcessor.GetSeatProgressForNeed(GuestNeedType.Drinks);
                snap.seatsRelax = queueProcessor.GetSeatProgressForNeed(GuestNeedType.Relax);
                snap.seatsOceanView = queueProcessor.GetSeatProgressForNeed(GuestNeedType.OceanView);
            }

            if (workerAllocation != null)
            {
                snap.staffedNeeds = workerAllocation.GetStaffedSnapshot();
                snap.workerCounts = workerAllocation.GetWorkerCountsSnapshot();
            }

            if (waveSatisfaction != null)
            {
                snap.totalWaitUnitSeconds = waveSatisfaction.TotalWaitUnitSeconds;
                snap.weightedSum = waveSatisfaction.WeightedSum;
                snap.weightTotal = waveSatisfaction.WeightTotal;
                snap.satisfactionTracking = waveSatisfaction.IsTracking;
            }

            if (waveRewardService != null)
                snap.playerActedInWave = waveRewardService.PlayerActedInCurrentWave;

            if (speedUpService != null)
                speedUpService.GetSnapshot(out snap.speedUpUsed, out snap.speedUpRemaining);

            if (vipOfferService != null)
                snap.vipOfferSnapshot = vipOfferService.GetSnapshot();

            if (vipVisitService != null)
                snap.vipVisitSnapshot = vipVisitService.GetSnapshot();

            if (guestSpawner != null)
            {
                var guestSnapshot = guestSpawner.GetSpawnSnapshot();
                snap.guestPending = guestSnapshot.pending;
                snap.guestCredits = guestSnapshot.credits;
                snap.guestActiveCounts = guestSnapshot.activeCounts;
            }

            if (suddenRush != null)
            {
                snap.suddenRushSnapshot = suddenRush.GetRushSnapshot();
            }

            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(snap));
            PlayerPrefs.Save();
        }

        public bool TryRestoreSavedWave()
        {
            if (!PlayerPrefs.HasKey(SaveKey) || GameState.Instance == null)
                return false;

            string json = PlayerPrefs.GetString(SaveKey, string.Empty);
            if (string.IsNullOrEmpty(json))
            {
                PlayerPrefs.DeleteKey(SaveKey);
                PlayerPrefs.Save();
                return false;
            }

            WaveSnapshot snap;
            try
            {
                snap = JsonUtility.FromJson<WaveSnapshot>(json);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[WavePauseController] Corrupted active wave snapshot cleared: {e.Message}");
                PlayerPrefs.DeleteKey(SaveKey);
                PlayerPrefs.Save();
                return false;
            }

            if (snap == null || !snap.hasActiveWave || snap.waveNumber < 1 || snap.waveNumber > WaveTable.TotalWaves)
            {
                PlayerPrefs.DeleteKey(SaveKey);
                PlayerPrefs.Save();
                return false;
            }

            ResortState savedState = (ResortState)snap.activeState;
            if (!IsWaveActiveState(savedState))
                return false;

            if (workerAllocation != null)
            {
                if (snap.workerCounts != null && snap.workerCounts.Length > 0)
                    workerAllocation.RestoreWorkerCountsSnapshot(snap.workerCounts);
                else if (snap.staffedNeeds != null)
                    workerAllocation.RestoreStaffedSnapshot(snap.staffedNeeds);
            }

            if (arrivalPhase != null)
            {
                arrivalPhase.RestoreState(
                    snap.arrivalElapsed,
                    snap.arrivalRunning,
                    snap.arrivalFinished,
                    snap.arrivalAdded,
                    snap.waveNumber,
                    snap.unlockedNeeds
                );
            }

            if (needAggregator != null)
                needAggregator.RestoreState(snap.demandClosed, snap.arrived, snap.inService, snap.served);

            if (guestSpawner != null)
            {
                guestSpawner.RestoreGuests(
                    snap.arrived,
                    snap.inService,
                    snap.served,
                    snap.guestPending,
                    snap.guestCredits,
                    snap.guestActiveCounts
                );
            }

            if (queueProcessor != null)
            {
                queueProcessor.RestoreSeatProgressForNeed(GuestNeedType.Rooms, snap.seatsRooms);
                queueProcessor.RestoreSeatProgressForNeed(GuestNeedType.Food, snap.seatsFood);
                queueProcessor.RestoreSeatProgressForNeed(GuestNeedType.Drinks, snap.seatsDrinks);
                queueProcessor.RestoreSeatProgressForNeed(GuestNeedType.Relax, snap.seatsRelax);
                queueProcessor.RestoreSeatProgressForNeed(GuestNeedType.OceanView, snap.seatsOceanView);
            }

            if (waveSatisfaction != null)
                waveSatisfaction.RestoreState(
                    snap.totalWaitUnitSeconds,
                    snap.weightedSum,
                    snap.weightTotal,
                    snap.satisfactionTracking);

            if (waveRewardService != null)
                waveRewardService.RestorePlayerActed(snap.playerActedInWave);

            if (speedUpService != null)
                speedUpService.RestoreState(snap.speedUpUsed, snap.speedUpRemaining);

            if (vipOfferService != null && snap.vipOfferSnapshot != null)
                vipOfferService.RestoreSnapshot(snap.vipOfferSnapshot);

            if (vipVisitService != null && snap.vipVisitSnapshot != null)
                vipVisitService.RestoreSnapshot(snap.vipVisitSnapshot);

            GameState.Instance.RestoreSnapshot(
                snap.waveNumber,
                snap.coins,
                snap.energy,
                snap.resortValue,
                savedState,
                snap.unlockedNeeds
            );

            if (suddenRush != null && snap.suddenRushSnapshot != null)
            {
                suddenRush.RestoreRushSnapshot(snap.suddenRushSnapshot);
            }

            Debug.Log($"[WavePauseController] Restored interrupted wave {snap.waveNumber} in state {savedState} (elapsed {snap.arrivalElapsed:F1}s).");
            return true;
        }

        private static bool IsWaveActiveState(ResortState state)
        {
            return state == ResortState.WAVE_INCOMING || state == ResortState.WAVE_ACTIVE;
        }
    }
}