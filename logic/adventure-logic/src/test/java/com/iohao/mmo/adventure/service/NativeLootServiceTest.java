package com.iohao.mmo.adventure.service;

import com.iohao.mmo.adventure.entity.NativeRewardEquipSpec;
import com.iohao.mmo.adventure.entity.NativeRewardGrant;
import com.iohao.mmo.adventure.rules.GameplayConfig;
import com.iohao.mmo.adventure.rules.LootTable;
import org.junit.jupiter.api.Test;

import java.util.HashSet;

import static org.junit.jupiter.api.Assertions.*;

class NativeLootServiceTest {

    @Test
    void bossAlwaysDropsEquipmentInsideConfiguredQualityRange() {
        int min = LootTable.dropQualityMin("boss"), max = LootTable.dropQualityMax("boss");
        assertTrue(min > 0 && max >= min);
        for (int i = 0; i < 300; i++) {
            NativeRewardGrant grant = NativeLootService.forEnemy(7, i + 1, "boss", 20, 0);
            assertEquals(1, grant.equips.size(), "boss 的 equipChance 为 1，必掉装备");
            NativeRewardEquipSpec spec = grant.equips.getFirst();
            assertTrue(spec.quality >= min && spec.quality <= max, "品质越界：" + spec.quality);
            assertTrue(spec.slot >= 0 && spec.slot < GameplayConfig.equipment.slots.size(), "槽位越界：" + spec.slot);
            assertEquals(20, spec.level);
            assertEquals(LootTable.affixCount(spec.quality), spec.affixes.size());
            assertEquals(spec.affixes.size(), new HashSet<>(spec.affixes).size(), "词条不应重复");
            assertTrue(grant.equipment);
            assertEquals(spec.slot, grant.equipmentSlot);
            assertEquals(spec.quality, grant.equipmentQuality);
            assertEquals(spec.level, grant.equipmentLevel);
            assertEquals(LootTable.dropAmount("boss", 0, 1), grant.gold);
            assertEquals(LootTable.dropAmount("boss", 1, 1), grant.ore);
            assertEquals(LootTable.dropAmount("boss", 2, 1), grant.essence);
            assertEquals(LootTable.dropAmount("boss", 3, 1), grant.experience);
        }
    }

    @Test
    void normalEnemyDropsEquipmentByConfiguredChance() {
        int min = LootTable.dropQualityMin("normal"), max = LootTable.dropQualityMax("normal");
        int drops = 0;
        for (int i = 0; i < 2000; i++) {
            NativeRewardGrant grant = NativeLootService.forEnemy(7, i + 1, "normal", 10, 0);
            assertEquals(LootTable.dropAmount("normal", 0, 1), grant.gold);
            assertEquals(LootTable.dropAmount("normal", 3, 1), grant.experience);
            if (grant.equips.isEmpty()) { assertFalse(grant.equipment); continue; }
            drops++;
            assertEquals(1, grant.equips.size());
            int quality = grant.equips.getFirst().quality;
            assertTrue(quality >= min && quality <= max, "品质越界：" + quality);
        }
        assertTrue(drops > 0 && drops < 2000, "普通怪应按概率掉落，实际掉落 " + drops);
        assertTrue(Math.abs(drops / 2000.0 - LootTable.dropEquipChance("normal")) < .05, "掉落率偏离配置：" + drops);
    }

    @Test
    void summonAndLandmarksFollowLootTable() {
        NativeRewardGrant summon = NativeLootService.forEnemy(7, 1, "summon", 10, 0);
        assertTrue(summon.equips.isEmpty());
        assertFalse(summon.equipment);
        assertEquals(LootTable.dropAmount("summon", 3, 1), summon.experience);

        NativeRewardGrant memory = NativeLootService.forLandmark(7, 2, "memory", 10);
        assertTrue(memory.equips.isEmpty());
        assertEquals(LootTable.dropAmount("memory", 0, 1), memory.gold);
        assertEquals(LootTable.dropAmount("memory", 3, 1), memory.experience);

        NativeRewardGrant chest = NativeLootService.forLandmark(7, 3, "chest", 10);
        assertEquals(1, chest.equips.size());
        assertEquals(LootTable.dropAmount("chest", 0, 1), chest.gold);
        assertEquals(LootTable.dropAmount("chest", 1, 1), chest.ore);
        assertEquals(LootTable.dropAmount("chest", 2, 1), chest.essence);
        assertEquals(LootTable.dropAmount("chest", 3, 1), chest.experience);
        int quality = chest.equips.getFirst().quality;
        assertTrue(quality >= LootTable.dropQualityMin("chest") && quality <= LootTable.dropQualityMax("chest"));
    }

    @Test
    void chapterFirstClearMatchesRulesAndQualityComesFromChapterTable() {
        for (int chapter = 1; chapter <= 7; chapter++) {
            NativeRewardGrant grant = NativeLootService.forChapterFirstClear(7, chapter, chapter, 30);
            assertEquals(LootTable.chapterFirstClear(chapter, 0), grant.gold);
            assertEquals(LootTable.chapterFirstClear(chapter, 1), grant.essence);
            assertEquals(LootTable.chapterFirstClear(chapter, 2), grant.experience);
            assertEquals(1, grant.equips.size());
            assertEquals(LootTable.chapterFirstClear(chapter, 3), grant.equips.getFirst().quality);
            assertEquals(LootTable.chapterFirstClear(chapter, 3), grant.equipmentQuality);
            assertEquals(30, grant.equips.getFirst().level);
        }
    }
}
