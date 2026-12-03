using System;
using System.Collections.Generic;
using UnityEngine;

namespace ResortEmpire.Core
{
    public enum GemPurchaseResult
    {
        Success,
        NotFound,
        AlreadyOwned,
        NotEnoughGems,
        ExceedsWorkerCap,
        TemporarySpeedUpForbidden,
        MissingDependencies
    }

    public class GemShopService : MonoBehaviour
    {
        private const string OwnedKeyPrefix = "ResortEmpire.GemShop.Owned.v1.";

        [SerializeField] private StaffHiringService staffHiringService;
        [SerializeField] private WorkerAllocation workerAllocation;

        private readonly HashSet<GemPackId> ownedPacks = new HashSet<GemPackId>();

        public event Action<GemPackDefinition> PackPurchased;
        public event Action ShopChanged;

        private void Awake()
        {
            LoadOwnedPacks();
        }

        private void Start()
        {
            if (staffHiringService == null)
                staffHiringService = FindAnyObjectByType<StaffHiringService>();
            if (workerAllocation == null)
                workerAllocation = FindAnyObjectByType<WorkerAllocation>();

            if (GameState.Instance != null)
                GameState.Instance.GemsChanged += HandleGemsChanged;
            if (workerAllocation != null)
                workerAllocation.WorkerMoved += HandleWorkersChanged;
        }

        private void OnDestroy()
        {
            if (GameState.Instance != null)
                GameState.Instance.GemsChanged -= HandleGemsChanged;
            if (workerAllocation != null)
                workerAllocation.WorkerMoved -= HandleWorkersChanged;
        }

        private void HandleGemsChanged(int _) => ShopChanged?.Invoke();
        private void HandleWorkersChanged(GuestNeedType _, GuestNeedType __) => ShopChanged?.Invoke();

        public bool IsOwned(GemPackId id) => ownedPacks.Contains(id);

        public int GetCurrentWorkerCount()
        {
            if (workerAllocation != null) return workerAllocation.AssignedWorkerCount;
            return GameState.Instance != null ? GameState.Instance.AvailableWorkers : 0;
        }

        public int GetMaxAllowedWorkers()
        {
            if (staffHiringService != null)
                return staffHiringService.WorkerCap;

            if (workerAllocation != null)
                return Mathf.Max(0, workerAllocation.TotalWorkerSlots - 1);

            return 0;
        }

        public GemPurchaseResult ValidatePurchase(GemPackDefinition pack)
        {
            if (pack.ProvidesTemporarySpeedUp)
                return GemPurchaseResult.TemporarySpeedUpForbidden;

            if (IsOwned(pack.Id))
                return GemPurchaseResult.AlreadyOwned;

            if (GameState.Instance == null)
                return GemPurchaseResult.MissingDependencies;

            if (pack.PermanentWorkersGranted > 0)
            {
                if (workerAllocation == null)
                    return GemPurchaseResult.MissingDependencies;

                int currentWorkers = GetCurrentWorkerCount();
                int maxAllowed = GetMaxAllowedWorkers();
                if (currentWorkers + pack.PermanentWorkersGranted > maxAllowed)
                    return GemPurchaseResult.ExceedsWorkerCap;

                if (!workerAllocation.TryGetEmptyNeed(GuestNeedType.Rooms, out _))
                    return GemPurchaseResult.ExceedsWorkerCap;
            }

            if (GameState.Instance.Gems < pack.GemCost)
                return GemPurchaseResult.NotEnoughGems;

            return GemPurchaseResult.Success;
        }

        public GemPurchaseResult TryPurchase(GemPackId id)
        {
            if (!GemShopCatalog.TryGet(id, out GemPackDefinition pack))
                return GemPurchaseResult.NotFound;

            GemPurchaseResult validation = ValidatePurchase(pack);
            if (validation != GemPurchaseResult.Success)
            {
                Debug.Log($"[GemShopService] Purchase blocked for {pack.DisplayName}: {validation}");
                return validation;
            }

            if (!GameState.Instance.TrySpendGems(pack.GemCost))
                return GemPurchaseResult.NotEnoughGems;

            if (pack.PermanentWorkersGranted > 0)
            {
                for (int i = 0; i < pack.PermanentWorkersGranted; i++)
                {
                    if (!workerAllocation.TryGetEmptyNeed(GuestNeedType.Rooms, out GuestNeedType targetNeed) ||
                        GetCurrentWorkerCount() + 1 > GetMaxAllowedWorkers() ||
                        !workerAllocation.GrantWorkerForUnlockedNeed(targetNeed))
                    {
                        GameState.Instance.AddGems(pack.GemCost);
                        Debug.LogWarning($"[GemShopService] Rolled back {pack.DisplayName}: worker cap protection triggered.");
                        return GemPurchaseResult.ExceedsWorkerCap;
                    }
                }
            }

            if (pack.PermanentResortValueBonus > 0)
                GameState.Instance.AddResortValue(pack.PermanentResortValueBonus);
            if (pack.PermanentReputationBonus > 0)
                GameState.Instance.AddReputation(pack.PermanentReputationBonus);
            if (pack.PermanentMaterialsBonus > 0)
                GameState.Instance.AddMaterials(pack.PermanentMaterialsBonus);

            ownedPacks.Add(pack.Id);
            PlayerPrefs.SetInt(OwnedKeyPrefix + pack.Id, 1);
            PlayerPrefs.Save();

            Debug.Log($"[GemShopService] Purchased permanent pack '{pack.DisplayName}' for {pack.GemCost} Gems.");
            PackPurchased?.Invoke(pack);
            ShopChanged?.Invoke();
            return GemPurchaseResult.Success;
        }

        private void LoadOwnedPacks()
        {
            ownedPacks.Clear();
            foreach (GemPackDefinition pack in GemShopCatalog.GetAll())
            {
                if (PlayerPrefs.GetInt(OwnedKeyPrefix + pack.Id, 0) == 1)
                    ownedPacks.Add(pack.Id);
            }
        }

        [ContextMenu("Debug/Reset Purchased Gem Packs")]
        private void DebugResetPurchases()
        {
            foreach (GemPackDefinition pack in GemShopCatalog.GetAll())
                PlayerPrefs.DeleteKey(OwnedKeyPrefix + pack.Id);
            PlayerPrefs.Save();
            ownedPacks.Clear();
            ShopChanged?.Invoke();
            Debug.Log("[GemShopService] Reset all owned Gem packs.");
        }

        [ContextMenu("Debug/Verify Gem Shop Constraints (SS-174)")]
        private void DebugVerifyConstraints()
        {
            GemPackDefinition[] packs = GemShopCatalog.GetAll();
            bool hasThreePacks = packs.Length == 3;
            bool noSpeedUpsInCatalog = true;

            foreach (GemPackDefinition p in packs)
            {
                if (p.ProvidesTemporarySpeedUp)
                    noSpeedUpsInCatalog = false;
            }

            var forbiddenSpeedUpPack = new GemPackDefinition
            {
                Id = GemPackId.DecorationSet,
                DisplayName = "Illegal SpeedUp Pack",
                GemCost = 1,
                ProvidesTemporarySpeedUp = true
            };
            bool blocksSpeedUp = ValidatePurchase(forbiddenSpeedUpPack) == GemPurchaseResult.TemporarySpeedUpForbidden;

            var overCapWorkerPack = new GemPackDefinition
            {
                Id = GemPackId.PremiumStaffPack,
                DisplayName = "Illegal Over-Cap Worker Pack",
                GemCost = 0,
                PermanentWorkersGranted = GetMaxAllowedWorkers() + 5,
                ProvidesTemporarySpeedUp = false
            };
            bool blocksOverCap = IsOwned(GemPackId.PremiumStaffPack)
                ? ValidatePurchase(overCapWorkerPack) == GemPurchaseResult.AlreadyOwned
                : ValidatePurchase(overCapWorkerPack) == GemPurchaseResult.ExceedsWorkerCap;

            if (hasThreePacks && noSpeedUpsInCatalog && blocksSpeedUp && blocksOverCap)
            {
                Debug.Log($"[SS-174 Test] PASSED: Catalog has {packs.Length} permanent packs, zero temporary speed-ups, and WorkerCap ({GetCurrentWorkerCount()}/{GetMaxAllowedWorkers()}) cannot be bypassed.");
            }
            else
            {
                Debug.LogError($"[SS-174 Test] FAILED: hasThreePacks={hasThreePacks}, noSpeedUps={noSpeedUpsInCatalog}, blocksSpeedUp={blocksSpeedUp}, blocksOverCap={blocksOverCap}");
            }
        }
    }
}