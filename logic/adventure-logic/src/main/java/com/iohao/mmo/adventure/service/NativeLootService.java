package com.iohao.mmo.adventure.service;

import com.iohao.mmo.adventure.entity.NativeRewardEquipSpec;
import com.iohao.mmo.adventure.entity.NativeRewardGrant;
import com.iohao.mmo.adventure.rules.GameplayConfig;
import com.iohao.mmo.adventure.rules.LootTable;

import java.util.ArrayList;
import java.util.List;
import java.util.concurrent.ThreadLocalRandom;

/**
 * 服务端掉落：唯一真源是 config/gameplay/loot.json、chapter.json 与 equipment.json（经 GameplayConfig 加载）。
 * 这里只掷骰子，不写死任何数值；随机源是 ThreadLocalRandom。
 */
public final class NativeLootService {

    private NativeLootService() { }

    /** 敌人死亡掉落。source ∈ normal / elite / boss / summon。 */
    public static NativeRewardGrant forEnemy(long userId, long sequence, String source, int level, double lootBonus) {
        return roll(userId, sequence, source, level, lootBonus);
    }

    /** 地标交互掉落。kind ∈ memory / chest / chestDaily。 */
    public static NativeRewardGrant forLandmark(long userId, long sequence, String kind, int level) {
        return roll(userId, sequence, kind, level, 0);
    }

    /** 章节首通：金币/灵魄/经验/装备品质全部取自 chapter.json，与 LootTable.chapterFirstClear(chapter, 0..3) 逐字一致。 */
    public static NativeRewardGrant forChapterFirstClear(long userId, long sequence, int chapter, int level) {
        GameplayConfig.ensureLoaded();
        NativeRewardGrant grant = new NativeRewardGrant();
        grant.sequence = sequence;
        grant.gold = LootTable.chapterFirstClear(chapter, 0);
        grant.essence = LootTable.chapterFirstClear(chapter, 1);
        grant.experience = LootTable.chapterFirstClear(chapter, 2);
        int tier = LootTable.chapterFirstClear(chapter, 3);
        if (tier > 0) grant.equips.add(equip(userId, sequence, 0, randomSlot(), tier, level));
        syncLegacyFields(grant);
        return grant;
    }

    private static NativeRewardGrant roll(long userId, long sequence, String source, int level, double lootBonus) {
        GameplayConfig.ensureLoaded();
        NativeRewardGrant grant = new NativeRewardGrant();
        grant.sequence = sequence;
        grant.gold = LootTable.dropAmount(source, 0, 1);
        grant.ore = LootTable.dropAmount(source, 1, 1);
        grant.essence = LootTable.dropAmount(source, 2, 1);
        grant.experience = LootTable.dropAmount(source, 3, 1);
        grant.goldenBeans = goldenBeans(source);
        if (LootTable.dropsEquip(source, ThreadLocalRandom.current().nextDouble())) {
            int tier = LootTable.rollQualityTier(LootTable.dropQualityMin(source), LootTable.dropQualityMax(source),
                    lootBonus, ThreadLocalRandom.current().nextDouble());
            grant.equips.add(equip(userId, sequence, 0, randomSlot(), tier, level));
        }
        syncLegacyFields(grant);
        return grant;
    }

    /** loot.json 未定义金豆子字段：保留既有掉落（boss / chest 各 1 颗），规则表补字段后即可移除。 */
    private static int goldenBeans(String source) { return "boss".equals(source) || "chest".equals(source) ? 1 : 0; }

    private static int randomSlot() { return ThreadLocalRandom.current().nextInt(GameplayConfig.equipment.slots.size()); }

    private static NativeRewardEquipSpec equip(long userId, long sequence, int index, int slot, int tier, int level) {
        NativeRewardEquipSpec spec = new NativeRewardEquipSpec();
        spec.slot = slot; spec.quality = tier; spec.level = Math.max(1, level); spec.enhance = 0;
        spec.equipId = "native_drop_" + userId + "_" + sequence + (index > 0 ? "_" + index : "");
        spec.affixes = affixes(tier);
        return spec;
    }

    /** 词条数取自 equipment.json 的品质表，词条从 affixes 里不重复抽取。 */
    private static List<String> affixes(int tier) {
        List<String> pool = new ArrayList<>();
        for (var affix : GameplayConfig.equipment.affixes) pool.add(affix.id);
        List<String> picked = new ArrayList<>();
        int count = Math.min(Math.max(0, LootTable.affixCount(tier)), pool.size());
        for (int i = 0; i < count; i++) picked.add(pool.remove(ThreadLocalRandom.current().nextInt(pool.size())));
        return picked;
    }

    /** 旧字段（equipment/equipmentSlot/equipmentQuality/equipmentLevel）同步第一件装备，保持既有调用点兼容。 */
    private static void syncLegacyFields(NativeRewardGrant grant) {
        if (grant.equips.isEmpty()) return;
        NativeRewardEquipSpec first = grant.equips.getFirst();
        grant.equipment = true;
        grant.equipmentSlot = first.slot;
        grant.equipmentQuality = first.quality;
        grant.equipmentLevel = first.level;
    }
}
