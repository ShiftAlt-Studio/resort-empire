using UnityEngine;

namespace ResortEmpire.Core
{
    public enum UpgradeResult
    {
        Success,
        WaveInProgress,
        MaxLevel,
        NotEnoughCoins,
        NoBuilding,
        NotEnoughMaterials 
    }

    public class BuildingUpgradeService : MonoBehaviour
    {
        [SerializeField] private int resortValuePerUpgrade = 20;

        [Header("Materials (SS-154): Lv4 and Lv5 cost Coins + Materials, Build Doc 5.6, TUNING")]
        [SerializeField] private int materialsForLevel4 = 3;
        [SerializeField] private int materialsForLevel5 = 5;

        public bool IsUpgradeWindowOpen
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

        public bool CanUpgrade(Building b) => Check(b) == UpgradeResult.Success;

        public int GetMaterialsCost(Building b)
        {
            if (b == null || b.IsMaxLevel) return 0;

            int nextLevel = b.Level + 1;
            if (nextLevel >= 5) return materialsForLevel5;
            if (nextLevel == 4) return materialsForLevel4;
            return 0;
        }

        public UpgradeResult TryUpgrade(Building b)
        {
            UpgradeResult check = Check(b);
            if (check != UpgradeResult.Success)
            {
                Debug.Log($"[BuildingUpgradeService] Upgrade refused: {check}");
                return check;
            }

            int cost = b.NextUpgradeCost;
            int materials = GetMaterialsCost(b);

            if (materials > 0 && !GameState.Instance.TrySpendMaterials(materials))
                return UpgradeResult.NotEnoughMaterials;

            if (!GameState.Instance.TrySpendCoins(cost))
            {
                if (materials > 0)
                    GameState.Instance.AddMaterials(materials);
                return UpgradeResult.NotEnoughCoins;
            }

            b.SetLevel(b.Level + 1);
            GameState.Instance.AddResortValue(resortValuePerUpgrade);

            Debug.Log($"[BuildingUpgradeService] {b.Type} -> Lv{b.Level}, seats {b.Capacity}, paid {cost} Coins + {materials} Materials, +{resortValuePerUpgrade} Resort Value");
            return UpgradeResult.Success;
        }

        private UpgradeResult Check(Building b)
        {
            if (b == null) return UpgradeResult.NoBuilding;
            if (!IsUpgradeWindowOpen) return UpgradeResult.WaveInProgress;
            if (b.IsMaxLevel) return UpgradeResult.MaxLevel;
            if (GameState.Instance.Coins < b.NextUpgradeCost) return UpgradeResult.NotEnoughCoins;
            if (GameState.Instance.Materials < GetMaterialsCost(b)) return UpgradeResult.NotEnoughMaterials;
            return UpgradeResult.Success;
        }
    }
}