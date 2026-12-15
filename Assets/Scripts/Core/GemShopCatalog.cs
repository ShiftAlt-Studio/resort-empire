using System;

namespace ResortEmpire.Core
{
    public enum GemPackId
    {
        PremiumStaffPack,
        VillaUpgradePack,
        DecorationSet
    }

    [Serializable]
    public struct GemPackDefinition
    {
        public GemPackId Id;
        public string DisplayName;
        public string Description;
        public int GemCost;
        public int PermanentWorkersGranted;
        public int PermanentResortValueBonus;
        public int PermanentReputationBonus;
        public int PermanentMaterialsBonus;
        public bool ProvidesTemporarySpeedUp;
    }

    public static class GemShopCatalog
    {
        private static readonly GemPackDefinition[] Packs =
        {
            new GemPackDefinition
            {
                Id = GemPackId.PremiumStaffPack,
                DisplayName = "Premium Staff Pack",
                Description = "Permanent +1 Worker (strictly within max Worker cap), +60 Resort Value, +25 Reputation.",
                GemCost = 15,
                PermanentWorkersGranted = 1,
                PermanentResortValueBonus = 60,
                PermanentReputationBonus = 25,
                PermanentMaterialsBonus = 0,
                ProvidesTemporarySpeedUp = false
            },
            new GemPackDefinition
            {
                Id = GemPackId.VillaUpgradePack,
                DisplayName = "Villa Upgrade Pack",
                Description = "Permanent resort architecture upgrade: +100 Resort Value, +5 Materials, +30 Reputation.",
                GemCost = 20,
                PermanentWorkersGranted = 0,
                PermanentResortValueBonus = 100,
                PermanentReputationBonus = 30,
                PermanentMaterialsBonus = 5,
                ProvidesTemporarySpeedUp = false
            },
            new GemPackDefinition
            {
                Id = GemPackId.DecorationSet,
                DisplayName = "Decoration Set",
                Description = "Permanent Golden Palm & Tropical Lanterns decor: +80 Resort Value, +35 Reputation.",
                GemCost = 10,
                PermanentWorkersGranted = 0,
                PermanentResortValueBonus = 80,
                PermanentReputationBonus = 35,
                PermanentMaterialsBonus = 0,
                ProvidesTemporarySpeedUp = false
            }
        };

        public static int Count => Packs.Length;

        public static GemPackDefinition[] GetAll()
        {
            var copy = new GemPackDefinition[Packs.Length];
            Array.Copy(Packs, copy, Packs.Length);
            return copy;
        }

        public static bool TryGet(GemPackId id, out GemPackDefinition definition)
        {
            foreach (GemPackDefinition pack in Packs)
            {
                if (pack.Id == id)
                {
                    definition = pack;
                    return true;
                }
            }

            definition = default;
            return false;
        }
    }
}