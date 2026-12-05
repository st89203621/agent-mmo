package com.iohao.mmo.adventure.rules;

/**
 * 掉落、装备与生活数值。公开方法只接受 int/double/boolean/String 并只返回 int/double/boolean，
 * 与 unity-client 的 LootTable 逐字镜像，由 tools/Verify-Rules.ps1 逐位比对。
 */
public final class LootTable {

    private LootTable() {
    }

    private static int clamp(int value, int min, int max) {
        return value < min ? min : (value > max ? max : value);
    }

    private static double clamp01(double value) {
        return value < 0 ? 0 : (value > 1 ? 1 : value);
    }

    private static int round(double value) {
        return (int) Math.floor(value + 0.5);
    }

    public static int dropAmount(String source, int field, double scale) {
        GameplayConfig.ensureLoaded();
        var drop = findDrop(source);
        if (drop == null) return 0;
        int value = field == 0 ? drop.coins : (field == 1 ? drop.ore : (field == 2 ? drop.essence : (field == 3 ? drop.exp : 0)));
        return round(value * scale);
    }

    public static double dropEquipChance(String source) {
        GameplayConfig.ensureLoaded();
        var drop = findDrop(source);
        return drop == null ? 0 : drop.equipChance;
    }

    public static int dropQualityMin(String source) {
        GameplayConfig.ensureLoaded();
        var drop = findDrop(source);
        return drop == null ? 1 : drop.qualityMin;
    }

    public static int dropQualityMax(String source) {
        GameplayConfig.ensureLoaded();
        var drop = findDrop(source);
        return drop == null ? 1 : drop.qualityMax;
    }

    public static boolean dropsEquip(String source, double r01) {
        GameplayConfig.ensureLoaded();
        var drop = findDrop(source);
        if (drop == null) return false;
        return clamp01(r01) < drop.equipChance;
    }

    public static int rollQualityTier(int qualityMin, int qualityMax, double lootBonus, double r01) {
        GameplayConfig.ensureLoaded();
        int tierCount = GameplayConfig.equipment.qualities.size();
        int lo = clamp(Math.min(qualityMin, qualityMax), 1, tierCount);
        int hi = clamp(Math.max(qualityMin, qualityMax), 1, tierCount);
        var weights = GameplayConfig.loot.qualityWeights;
        double total = 0;
        for (int tier = lo; tier <= hi; tier++) total += weights.get(tier - 1) * (1 + lootBonus * (tier - 1));
        if (total <= 0) return lo;
        double target = clamp01(r01) * total;
        double acc = 0;
        for (int tier = lo; tier <= hi; tier++) {
            acc += weights.get(tier - 1) * (1 + lootBonus * (tier - 1));
            if (target < acc) return tier;
        }
        return hi;
    }

    public static int rollFishRarity(boolean raining, double r01) {
        GameplayConfig.ensureLoaded();
        var weights = GameplayConfig.life.fishRarityWeights;
        double w0 = weights.get(0);
        double w1 = weights.get(1);
        double w2 = weights.get(2);
        if (raining) w2 *= (1 + GameplayConfig.life.rainFishRareBonus);
        double target = clamp01(r01) * (w0 + w1 + w2);
        if (target < w0) return 0;
        if (target < w0 + w1) return 1;
        return 2;
    }

    public static int enhanceCoinCost(int level) {
        GameplayConfig.ensureLoaded();
        var config = GameplayConfig.equipment;
        return config.enhanceCoinBase + clamp(level, 0, config.enhanceMaxLevel) * config.enhanceCoinPerLevel;
    }

    public static int enhanceOreCost(int level) {
        GameplayConfig.ensureLoaded();
        var config = GameplayConfig.equipment;
        return config.enhanceOreBase + clamp(level, 0, config.enhanceMaxLevel) * config.enhanceOrePerLevel;
    }

    public static int rerollEssenceCost(int affixCount) {
        GameplayConfig.ensureLoaded();
        var config = GameplayConfig.equipment;
        return config.rerollEssenceBase + Math.max(0, affixCount) * config.rerollEssencePerAffix;
    }

    public static int sellCoins(int qualityTier) {
        GameplayConfig.ensureLoaded();
        var config = GameplayConfig.equipment;
        return config.sellCoinPerTier * clamp(qualityTier, 1, config.qualities.size());
    }

    public static int herbSellCoins() {
        GameplayConfig.ensureLoaded();
        return GameplayConfig.life.herbSellCoins;
    }

    public static int shopBuyCost(int kind) {
        GameplayConfig.ensureLoaded();
        var config = GameplayConfig.equipment;
        return kind == 0 ? config.shopBuyOreCoins : (kind == 1 ? config.shopBuyEssenceCoins : (kind == 2 ? config.shopBuyHerbCoins : 0));
    }

    public static int shopBuyAmount(int kind) {
        GameplayConfig.ensureLoaded();
        var config = GameplayConfig.equipment;
        return kind == 0 ? config.shopBuyOreAmount : (kind == 1 ? config.shopBuyEssenceAmount : (kind == 2 ? config.shopBuyHerbAmount : 0));
    }

    public static int badgeExchangeCost() {
        GameplayConfig.ensureLoaded();
        return GameplayConfig.equipment.badgeExchangeCost;
    }

    public static int badgeExchangeQuality() {
        GameplayConfig.ensureLoaded();
        return GameplayConfig.equipment.badgeExchangeQuality;
    }

    public static double equipStatScale(int qualityTier, int enhanceLevel) {
        GameplayConfig.ensureLoaded();
        var config = GameplayConfig.equipment;
        var quality = config.qualities.get(clamp(qualityTier, 1, config.qualities.size()) - 1);
        int lv = clamp(enhanceLevel, 0, config.enhanceMaxLevel);
        return quality.statScale * (1 + lv * config.enhanceStatPerLevel);
    }

    public static int equipStatValue(int slot, int stat, int qualityTier, int enhanceLevel) {
        GameplayConfig.ensureLoaded();
        var slots = GameplayConfig.equipment.slots;
        var def = slots.get(clamp(slot, 0, slots.size() - 1));
        int baseValue = stat == 0 ? def.attack : (stat == 1 ? def.health : (stat == 2 ? def.defense : 0));
        return round(baseValue * equipStatScale(qualityTier, enhanceLevel));
    }

    public static double affixValue(String affixId) {
        GameplayConfig.ensureLoaded();
        for (var affix : GameplayConfig.equipment.affixes)
            if (affix.id.equals(affixId)) return affix.value;
        return 0;
    }

    public static int affixCount(int qualityTier) {
        GameplayConfig.ensureLoaded();
        var qualities = GameplayConfig.equipment.qualities;
        return qualities.get(clamp(qualityTier, 1, qualities.size()) - 1).affixCount;
    }

    public static int fishSellCoins(int realm, int rarity) {
        GameplayConfig.ensureLoaded();
        for (var fish : GameplayConfig.life.fish)
            if (fish.realm == realm && fish.rarity == rarity) return fish.sellCoins;
        return 0;
    }

    public static int recipeCost(String recipeId, boolean herb) {
        GameplayConfig.ensureLoaded();
        for (var recipe : GameplayConfig.life.recipes)
            if (recipe.id.equals(recipeId)) return herb ? recipe.herbCost : recipe.fishCost;
        return 0;
    }

    public static int achievementReward(String id, boolean essence) {
        GameplayConfig.ensureLoaded();
        for (var achievement : GameplayConfig.life.achievements)
            if (achievement.id.equals(id)) return essence ? achievement.rewardEssence : achievement.rewardCoins;
        return 0;
    }

    public static int dailyQuestTarget(int kind) {
        GameplayConfig.ensureLoaded();
        for (var quest : GameplayConfig.level.dailyQuestTargets)
            if (quest.kind == kind) return quest.target;
        return 0;
    }

    public static int dailyQuestReward(int kind, int field) {
        GameplayConfig.ensureLoaded();
        for (var quest : GameplayConfig.level.dailyQuestTargets) {
            if (quest.kind != kind) continue;
            return field == 0 ? quest.rewardCoins : (field == 1 ? quest.rewardEssence : (field == 2 ? quest.rewardExp : 0));
        }
        return 0;
    }

    public static int chapterFirstClear(int chapter, int field) {
        GameplayConfig.ensureLoaded();
        for (var def : GameplayConfig.chapter.chapters) {
            if (def.id != chapter) continue;
            return field == 0 ? def.firstClearCoins
                    : (field == 1 ? def.firstClearEssence
                    : (field == 2 ? def.firstClearExp
                    : (field == 3 ? def.firstClearEquipQuality : 0)));
        }
        return 0;
    }

    public static int mapSubmapCount(int realm) {
        GameplayConfig.ensureLoaded();
        int count = 0;
        for (var map : GameplayConfig.maps.maps)
            if (map.realm == realm) count++;
        return count;
    }

    private static GameplayConfig.DropDef findDrop(String source) {
        for (var drop : GameplayConfig.loot.drops)
            if (drop.source.equals(source)) return drop;
        return null;
    }
}
