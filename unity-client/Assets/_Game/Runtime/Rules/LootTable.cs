using System;

namespace Lunhui.Rules
{
    /// <summary>
    /// 掉落、装备与生活数值。公开方法只接受 int/double/bool/string 并只返回 int/double/bool，
    /// 与 logic/adventure-logic 的 LootTable 逐字镜像，由 tools/Verify-Rules.ps1 逐位比对。
    /// </summary>
    public static class LootTable
    {
        private static int Clamp(int value, int min, int max) => value < min ? min : (value > max ? max : value);
        private static double Clamp01(double value) => value < 0 ? 0 : (value > 1 ? 1 : value);
        private static int Round(double value) => (int)Math.Floor(value + 0.5);

        public static int DropAmount(string source, int field, double scale)
        {
            GameplayConfig.EnsureLoaded();
            DropDef drop = FindDrop(source);
            if (drop == null) return 0;
            int value = field == 0 ? drop.coins : (field == 1 ? drop.ore : (field == 2 ? drop.essence : (field == 3 ? drop.exp : 0)));
            return Round(value * scale);
        }

        public static double DropEquipChance(string source)
        {
            GameplayConfig.EnsureLoaded();
            DropDef drop = FindDrop(source);
            return drop == null ? 0 : drop.equipChance;
        }

        public static int DropQualityMin(string source)
        {
            GameplayConfig.EnsureLoaded();
            DropDef drop = FindDrop(source);
            return drop == null ? 1 : drop.qualityMin;
        }

        public static int DropQualityMax(string source)
        {
            GameplayConfig.EnsureLoaded();
            DropDef drop = FindDrop(source);
            return drop == null ? 1 : drop.qualityMax;
        }

        public static bool DropsEquip(string source, double r01)
        {
            GameplayConfig.EnsureLoaded();
            DropDef drop = FindDrop(source);
            if (drop == null) return false;
            return Clamp01(r01) < drop.equipChance;
        }

        public static int RollQualityTier(int qualityMin, int qualityMax, double lootBonus, double r01)
        {
            GameplayConfig.EnsureLoaded();
            int tierCount = GameplayConfig.equipment.qualities.Length;
            int lo = Clamp(Math.Min(qualityMin, qualityMax), 1, tierCount);
            int hi = Clamp(Math.Max(qualityMin, qualityMax), 1, tierCount);
            var weights = GameplayConfig.loot.qualityWeights;
            double total = 0;
            for (int tier = lo; tier <= hi; tier++) total += weights[tier - 1] * (1 + lootBonus * (tier - 1));
            if (total <= 0) return lo;
            double target = Clamp01(r01) * total;
            double acc = 0;
            for (int tier = lo; tier <= hi; tier++)
            {
                acc += weights[tier - 1] * (1 + lootBonus * (tier - 1));
                if (target < acc) return tier;
            }
            return hi;
        }

        public static int RollFishRarity(bool raining, double r01)
        {
            GameplayConfig.EnsureLoaded();
            var weights = GameplayConfig.life.fishRarityWeights;
            double w0 = weights[0];
            double w1 = weights[1];
            double w2 = weights[2];
            if (raining) w2 *= (1 + GameplayConfig.life.rainFishRareBonus);
            double target = Clamp01(r01) * (w0 + w1 + w2);
            if (target < w0) return 0;
            if (target < w0 + w1) return 1;
            return 2;
        }

        public static int EnhanceCoinCost(int level)
        {
            GameplayConfig.EnsureLoaded();
            var config = GameplayConfig.equipment;
            return config.enhanceCoinBase + Clamp(level, 0, config.enhanceMaxLevel) * config.enhanceCoinPerLevel;
        }

        public static int EnhanceOreCost(int level)
        {
            GameplayConfig.EnsureLoaded();
            var config = GameplayConfig.equipment;
            return config.enhanceOreBase + Clamp(level, 0, config.enhanceMaxLevel) * config.enhanceOrePerLevel;
        }

        public static int RerollEssenceCost(int affixCount)
        {
            GameplayConfig.EnsureLoaded();
            var config = GameplayConfig.equipment;
            return config.rerollEssenceBase + Math.Max(0, affixCount) * config.rerollEssencePerAffix;
        }

        public static int SellCoins(int qualityTier)
        {
            GameplayConfig.EnsureLoaded();
            var config = GameplayConfig.equipment;
            return config.sellCoinPerTier * Clamp(qualityTier, 1, config.qualities.Length);
        }

        public static int HerbSellCoins()
        {
            GameplayConfig.EnsureLoaded();
            return GameplayConfig.life.herbSellCoins;
        }

        public static int ShopBuyCost(int kind)
        {
            GameplayConfig.EnsureLoaded();
            var config = GameplayConfig.equipment;
            return kind == 0 ? config.shopBuyOreCoins : (kind == 1 ? config.shopBuyEssenceCoins : (kind == 2 ? config.shopBuyHerbCoins : 0));
        }

        public static int ShopBuyAmount(int kind)
        {
            GameplayConfig.EnsureLoaded();
            var config = GameplayConfig.equipment;
            return kind == 0 ? config.shopBuyOreAmount : (kind == 1 ? config.shopBuyEssenceAmount : (kind == 2 ? config.shopBuyHerbAmount : 0));
        }

        public static int BadgeExchangeCost()
        {
            GameplayConfig.EnsureLoaded();
            return GameplayConfig.equipment.badgeExchangeCost;
        }

        public static int BadgeExchangeQuality()
        {
            GameplayConfig.EnsureLoaded();
            return GameplayConfig.equipment.badgeExchangeQuality;
        }

        public static double EquipStatScale(int qualityTier, int enhanceLevel)
        {
            GameplayConfig.EnsureLoaded();
            var config = GameplayConfig.equipment;
            QualityDef quality = config.qualities[Clamp(qualityTier, 1, config.qualities.Length) - 1];
            int lv = Clamp(enhanceLevel, 0, config.enhanceMaxLevel);
            return quality.statScale * (1 + lv * config.enhanceStatPerLevel);
        }

        public static int EquipStatValue(int slot, int stat, int qualityTier, int enhanceLevel)
        {
            GameplayConfig.EnsureLoaded();
            var slots = GameplayConfig.equipment.slots;
            SlotDef def = slots[Clamp(slot, 0, slots.Length - 1)];
            int baseValue = stat == 0 ? def.attack : (stat == 1 ? def.health : (stat == 2 ? def.defense : 0));
            return Round(baseValue * EquipStatScale(qualityTier, enhanceLevel));
        }

        public static double AffixValue(string affixId)
        {
            GameplayConfig.EnsureLoaded();
            foreach (AffixDef affix in GameplayConfig.equipment.affixes)
                if (affix.id == affixId) return affix.value;
            return 0;
        }

        public static int AffixCount(int qualityTier)
        {
            GameplayConfig.EnsureLoaded();
            var qualities = GameplayConfig.equipment.qualities;
            return qualities[Clamp(qualityTier, 1, qualities.Length) - 1].affixCount;
        }

        public static int FishSellCoins(int realm, int rarity)
        {
            GameplayConfig.EnsureLoaded();
            foreach (FishDef fish in GameplayConfig.life.fish)
                if (fish.realm == realm && fish.rarity == rarity) return fish.sellCoins;
            return 0;
        }

        public static int RecipeCost(string recipeId, bool herb)
        {
            GameplayConfig.EnsureLoaded();
            foreach (RecipeDef recipe in GameplayConfig.life.recipes)
                if (recipe.id == recipeId) return herb ? recipe.herbCost : recipe.fishCost;
            return 0;
        }

        public static int AchievementReward(string id, bool essence)
        {
            GameplayConfig.EnsureLoaded();
            foreach (AchievementDef achievement in GameplayConfig.life.achievements)
                if (achievement.id == id) return essence ? achievement.rewardEssence : achievement.rewardCoins;
            return 0;
        }

        public static int DailyQuestTarget(int kind)
        {
            GameplayConfig.EnsureLoaded();
            foreach (DailyQuestTargetDef quest in GameplayConfig.level.dailyQuestTargets)
                if (quest.kind == kind) return quest.target;
            return 0;
        }

        public static int DailyQuestReward(int kind, int field)
        {
            GameplayConfig.EnsureLoaded();
            foreach (DailyQuestTargetDef quest in GameplayConfig.level.dailyQuestTargets)
            {
                if (quest.kind != kind) continue;
                return field == 0 ? quest.rewardCoins : (field == 1 ? quest.rewardEssence : (field == 2 ? quest.rewardExp : 0));
            }
            return 0;
        }

        public static int ChapterFirstClear(int chapter, int field)
        {
            GameplayConfig.EnsureLoaded();
            foreach (ChapterDef def in GameplayConfig.chapter.chapters)
            {
                if (def.id != chapter) continue;
                return field == 0 ? def.firstClearCoins
                    : (field == 1 ? def.firstClearEssence
                    : (field == 2 ? def.firstClearExp
                    : (field == 3 ? def.firstClearEquipQuality : 0)));
            }
            return 0;
        }

        public static int MapSubmapCount(int realm)
        {
            GameplayConfig.EnsureLoaded();
            int count = 0;
            foreach (MapDef map in GameplayConfig.maps.maps)
                if (map.realm == realm) count++;
            return count;
        }

        private static DropDef FindDrop(string source)
        {
            foreach (DropDef drop in GameplayConfig.loot.drops)
                if (drop.source == source) return drop;
            return null;
        }
    }
}
