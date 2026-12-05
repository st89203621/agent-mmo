package com.iohao.mmo.adventure.service;

import com.iohao.mmo.adventure.entity.NativeAdventureProgress;
import com.iohao.mmo.adventure.entity.NativeSubmapProgress;
import com.iohao.mmo.adventure.rules.CombatMath;
import com.iohao.mmo.adventure.rules.GameplayConfig;
import com.iohao.mmo.adventure.rules.GameplayConfig.ChapterDef;
import com.iohao.mmo.adventure.rules.LootTable;

/** 章节规则来自 config/gameplay/chapter.json；章节进度保存在探险存档里，由服务端权威结算。 */
final class NativeChapterCatalog {
    static final int LOCKED = 0, AVAILABLE = 1, IN_PROGRESS = 2, BOSS_DOWN = 3, FIRST_CLEAR = 4, CLEARED = 5;

    private NativeChapterCatalog() { }

    static int count() { GameplayConfig.ensureLoaded(); return GameplayConfig.chapter.chapters.size(); }
    static boolean valid(int chapter) { return chapter >= 1 && chapter <= count(); }

    static ChapterDef chapter(int id) {
        GameplayConfig.ensureLoaded();
        for (ChapterDef def : GameplayConfig.chapter.chapters) if (def.id == id) return def;
        return GameplayConfig.chapter.chapters.getFirst();
    }

    static int chapterOf(int realm) { return CombatMath.chapterOfRealm(realm); }
    static int realmOf(int chapter) { return chapter(chapter).realm; }
    static String name(int chapter) { return chapter(chapter).name; }
    static String story(int chapter) { return chapter(chapter).story; }
    static String badge(int chapter) { return chapter(chapter).badge; }
    static int requiredLevel(int chapter) { return CombatMath.chapterRequiredLevel(chapter); }
    static int clearedCount(int mask) { return Integer.bitCount(mask); }
    static boolean cleared(NativeAdventureProgress progress, int chapter) { return (progress.chapterClearedMask & (1 << (chapter - 1))) != 0; }
    static boolean unlocked(NativeAdventureProgress progress, int chapter, int level) {
        return CombatMath.chapterUnlocked(chapter, level, clearedCount(progress.chapterClearedMask));
    }
    static boolean realmUnlocked(NativeAdventureProgress progress, int realm, int level) { return unlocked(progress, chapterOf(realm), level); }

    static boolean chestCollected(NativeAdventureProgress progress, int realm, int submap) {
        if (submap == 0) return (progress.treasureMask & (1 << realm)) != 0;
        NativeSubmapProgress local = progress.submaps.get(realm + "_" + submap);
        return local != null && local.treasureCollected;
    }

    static boolean bossDefeated(NativeAdventureProgress progress, int realm, int submap) {
        if (submap == 0) return (progress.bossMask & (1 << realm)) != 0;
        NativeSubmapProgress local = progress.submaps.get(realm + "_" + submap);
        return local != null && local.bossDefeated;
    }

    static int memories(NativeAdventureProgress progress, int realm, int submap) {
        if (submap == 0) return Integer.bitCount((progress.memoryMask >>> (realm * 3)) & 7);
        NativeSubmapProgress local = progress.submaps.get(realm + "_" + submap);
        return local == null ? 0 : Integer.bitCount(local.memoryMask & 7);
    }

    static int kills(NativeAdventureProgress progress, int realm, int submap) {
        if (submap == 0) return progress.realmKills.get(realm);
        NativeSubmapProgress local = progress.submaps.get(realm + "_" + submap);
        return local == null ? 0 : local.kills;
    }

    /** 章节首领（本章最后一张图的守护者）倒下并开启该图宝箱即为首通。 */
    static boolean complete(NativeAdventureProgress progress, int chapter) {
        int realm = realmOf(chapter);
        return chestCollected(progress, realm, NativeAdventureCatalog.submapCount(realm) - 1);
    }

    static int state(NativeAdventureProgress progress, int chapter, int level) {
        if (cleared(progress, chapter)) return CLEARED;
        if (!unlocked(progress, chapter, level)) return LOCKED;
        if (complete(progress, chapter)) return FIRST_CLEAR;
        int realm = realmOf(chapter);
        int last = NativeAdventureCatalog.submapCount(realm) - 1;
        if (bossDefeated(progress, realm, last)) return BOSS_DOWN;
        for (int submap = 0; submap <= last; submap++)
            if (chestCollected(progress, realm, submap) || kills(progress, realm, submap) > 0 || memories(progress, realm, submap) > 0)
                return IN_PROGRESS;
        return AVAILABLE;
    }

    static int chapterMemories(NativeAdventureProgress progress, int chapter) {
        int realm = realmOf(chapter), total = 0;
        for (int submap = 0; submap < NativeAdventureCatalog.submapCount(realm); submap++) total += memories(progress, realm, submap);
        return total;
    }

    static int chapterChests(NativeAdventureProgress progress, int chapter) {
        int realm = realmOf(chapter), total = 0;
        for (int submap = 0; submap < NativeAdventureCatalog.submapCount(realm); submap++) if (chestCollected(progress, realm, submap)) total++;
        return total;
    }

    static int firstClear(int chapter, int field) { return LootTable.chapterFirstClear(chapter, field); }
}
