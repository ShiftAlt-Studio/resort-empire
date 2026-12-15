using System;
using System.Collections.Generic;
using UnityEngine;

namespace ResortEmpire.Core
{
    public enum AreaType
    {
        Pool,
        Bungalows,
        Spa
    }

    public enum AreaState
    {
        Locked,
        Available,
        NotAffordable,
        Unlocked
    }

    public enum PurchaseResult
    {
        Success,
        WaveInProgress,
        NotEligible,
        NotEnoughCoins,
        AlreadyUnlocked,
        NotConfigured
    }

    public class AreaActivationService : MonoBehaviour
    {
        [Serializable]
        private class Area
        {
            public AreaType type;
            public GuestNeedType need;
            public GameObject siteObject;
            public Building building;
            [Tooltip("SS-184: Reputation needed before the area becomes AVAILABLE. 0 = no Reputation gate.")]
            public int requiredReputation;
        }

        [SerializeField] private BuildingRegistry buildingRegistry;
        [SerializeField] private WorkerAllocation workerAllocation;
        [SerializeField] private Area[] areas;

        private bool spaUnlocked;
        private bool initialized;

        public event Action<AreaType> AreaActivated;

        private void Start()
        {
            Initialize();
        }

        public void Initialize(BuildingRegistry registry = null, WorkerAllocation allocation = null)
        {
            if (registry != null) buildingRegistry = registry;
            else if (buildingRegistry == null) buildingRegistry = FindAnyObjectByType<BuildingRegistry>();

            if (allocation != null) workerAllocation = allocation;
            else if (workerAllocation == null) workerAllocation = FindAnyObjectByType<WorkerAllocation>();

            initialized = true;
        }

        public void ConfigureArea(
            AreaType type,
            GuestNeedType need,
            Building building,
            GameObject siteObject = null,
            int requiredReputation = 0)
        {
            var list = areas != null ? new List<Area>(areas) : new List<Area>();
            Area existing = list.Find(a => a != null && a.type == type);
            if (existing == null)
            {
                existing = new Area { type = type };
                list.Add(existing);
            }

            existing.need = need;
            existing.building = building;
            existing.siteObject = siteObject;
            existing.requiredReputation = requiredReputation;
            areas = list.ToArray();
        }

        public bool IsActivated(AreaType type)
        {
            Area a = Find(type);
            return a != null && GameState.Instance != null &&
                (type == AreaType.Spa ? spaUnlocked : GameState.Instance.IsNeedUnlocked(a.need));
        }

        public List<AreaType> GetUnlockedAreasSnapshot()
        {
            var list = new List<AreaType>();
            if (areas == null || GameState.Instance == null) return list;

            foreach (Area a in areas)
            {
                if (a != null && IsActivated(a.type))
                    list.Add(a.type);
            }
            return list;
        }

        public void RestoreUnlockedAreas(IEnumerable<AreaType> unlockedAreas)
        {
            if (GameState.Instance == null) return;
            if (!initialized) Initialize();

            var unlockedSet = unlockedAreas != null
                ? new HashSet<AreaType>(unlockedAreas)
                : new HashSet<AreaType>();

            spaUnlocked = unlockedSet.Contains(AreaType.Spa);

            if (areas == null) return;

            foreach (Area a in areas)
            {
                if (a == null) continue;
                bool isUnlocked = unlockedSet.Contains(a.type);

                if (isUnlocked)
                {
                    if (a.type != AreaType.Spa)
                        GameState.Instance.UnlockNeed(a.need);
                    if (a.siteObject != null) a.siteObject.SetActive(false);
                    if (a.building != null)
                    {
                        a.building.gameObject.SetActive(true);
                        if (buildingRegistry != null)
                            buildingRegistry.Register(a.building);
                    }
                }
            }
        }

        public static int RequiredWave(AreaType type)
        {
            switch (type)
            {
                case AreaType.Pool: return 3;
                case AreaType.Bungalows: return 6;
                case AreaType.Spa: return 0;
                default: return int.MaxValue;
            }
        }

        public bool IsEligible(AreaType type)
        {
            return IsWaveEligible(type) && IsReputationEligible(type);
        }

        public bool IsWaveEligible(AreaType type)
        {
            return GameState.Instance != null
                && GameState.Instance.CompletedWaves >= RequiredWave(type);
        }

        public bool IsReputationEligible(AreaType type)
        {
            return GameState.Instance != null
                && GameState.Instance.HasReputation(GetRequiredReputation(type));
        }

        public int GetRequiredReputation(AreaType type)
        {
            Area a = Find(type);
            return a != null ? Mathf.Max(type == AreaType.Spa ? 1 : 0, a.requiredReputation) : 0;
        }

        public static int GetCost(AreaType type)
        {
            switch (type)
            {
                case AreaType.Pool: return 1200;
                case AreaType.Bungalows: return 2500;
                case AreaType.Spa: return 4000;
                default: return int.MaxValue;
            }
        }

        public bool IsPurchaseWindowOpen
        {
            get
            {
                if (GameState.Instance == null) return false;
                ResortState s = GameState.Instance.CurrentState;
                return s == ResortState.AWAITING_WAVE
                    || s == ResortState.WAVE_COMPLETE
                    || s == ResortState.UPGRADE;
            }
        }

        public AreaState GetState(AreaType type)
        {
            if (IsActivated(type)) return AreaState.Unlocked;
            if (!IsEligible(type)) return AreaState.Locked;
            if (GameState.Instance.Coins < GetCost(type)) return AreaState.NotAffordable;
            return AreaState.Available;
        }

        public PurchaseResult TryPurchase(AreaType type)
        {
            Area a = Find(type);
            if (a == null || a.building == null) return PurchaseResult.NotConfigured;
            if (!IsPurchaseWindowOpen) return PurchaseResult.WaveInProgress;

            switch (GetState(type))
            {
                case AreaState.Unlocked: return PurchaseResult.AlreadyUnlocked;
                case AreaState.Locked: return PurchaseResult.NotEligible;
                case AreaState.NotAffordable: return PurchaseResult.NotEnoughCoins;
            }

            int cost = GetCost(type);
            if (!GameState.Instance.TrySpendCoins(cost))
                return PurchaseResult.NotEnoughCoins;

            if (!Activate(type))
            {
                GameState.Instance.AddCoins(cost);
                return PurchaseResult.NotConfigured;
            }

            Debug.Log($"[AreaActivationService] {type} purchased for {cost} Coins");
            return PurchaseResult.Success;
        }

        public bool Activate(AreaType type)
        {
            if (!initialized) Initialize();

            Area a = Find(type);
            if (a == null || a.building == null)
            {
                Debug.LogError($"[AreaActivationService] Area {type} is not configured.");
                return false;
            }

            if (GameState.Instance == null || IsActivated(type))
                return false;

            if (buildingRegistry == null) return false;
            if (type == AreaType.Spa && a.building.Type != BuildingType.Spa) return false;
            if (type != AreaType.Spa && workerAllocation == null) return false;

            if (a.siteObject != null) a.siteObject.SetActive(false);
            a.building.gameObject.SetActive(true);

            buildingRegistry.Register(a.building);
            if (type == AreaType.Spa)
            {
                spaUnlocked = true;
                AreaActivated?.Invoke(type);
                return true;
            }
            GameState.Instance.UnlockNeed(a.need);
            workerAllocation.GrantWorkerForUnlockedNeed(a.need);

            Debug.Log($"[AreaActivationService] {type} activated: building, need {a.need}, +1 Worker");
            AreaActivated?.Invoke(type);
            return true;
        }

        private Area Find(AreaType type)
        {
            if (areas == null) return null;
            foreach (Area a in areas)
                if (a != null && a.type == type) return a;
            return null;
        }
    }
}