package com.iohao.mmo.adventure.service;

import com.iohao.mmo.adventure.rules.GameplayConfig;
import com.iohao.mmo.adventure.rules.GameplayConfig.MapDef;
import com.iohao.mmo.adventure.rules.GameplayConfig.PointDef;
import com.iohao.mmo.adventure.rules.GameplayConfig.RegionDef;

import java.util.List;

/** 地图清单与几何的唯一真源是 config/gameplay/maps.json（经 GameplayConfig 加载）。 */
final class NativeAdventureCatalog {
    static final String[] MONSTERS = {"林间小妖", "枫叶精灵", "迷途山灵", "苔衣守卫"};

    private NativeAdventureCatalog() { }

    static int realmCount() { GameplayConfig.ensureLoaded(); return GameplayConfig.maps.regions.size(); }
    static boolean validRealm(int realm) { return realm >= 0 && realm < realmCount(); }

    static RegionDef region(int realm) {
        GameplayConfig.ensureLoaded();
        return GameplayConfig.maps.regions.get(Math.max(0, Math.min(realmCount() - 1, realm)));
    }

    static MapDef map(int realm, int submap) {
        GameplayConfig.ensureLoaded();
        for (MapDef candidate : GameplayConfig.maps.maps) if (candidate.realm == realm && candidate.submap == submap) return candidate;
        return null;
    }

    static int submapCount(int realm) {
        GameplayConfig.ensureLoaded();
        int count = 0;
        for (MapDef candidate : GameplayConfig.maps.maps) if (candidate.realm == realm) count++;
        return count;
    }

    static boolean validSubmap(int realm, int submap) { return validRealm(realm) && submap >= 0 && submap < submapCount(realm); }
    static String realmName(int realm) { return region(realm).title; }
    static String mapName(int realm, int submap) { MapDef map = map(realm, submap); return map == null ? "" : map.name; }
    static String journey(int realm, int submap) { MapDef map = map(realm, submap); return map == null ? "" : map.journey; }
    static String bossName(int realm, int submap) { MapDef map = map(realm, submap); return map == null ? "" : map.bossName; }
    static boolean hasEnemies(int realm, int submap) { MapDef map = map(realm, submap); return map != null && map.hasEnemies != 0; }

    static String memoryName(int realm, int submap, int index) {
        MapDef map = map(realm, submap);
        if (map == null || map.memoryNames == null || index >= map.memoryNames.size()) return "旅途回忆";
        return map.memoryNames.get(index);
    }

    static String story(int realm, int submap) {
        if (submap == 0) return NativeChapterCatalog.story(NativeChapterCatalog.chapterOf(realm));
        return "循着回忆来到" + mapName(realm, submap) + "，寻找三份信物，净化迷途山灵，与守护者完成「" + journey(realm, submap) + "」的约定。";
    }

    static int requiredLevel(int realm, int submap) { return NativeChapterCatalog.requiredLevel(NativeChapterCatalog.chapterOf(realm)); }

    static float width(int realm) { return region(realm).width; }
    static float maxZ(int realm) { return region(realm).maxZ; }
    static int enemyCount(int realm) { return region(realm).enemyPoints.size(); }
    static float enemyX(int realm, int submap, int slot) { return point(region(realm).enemyPoints, slot).x; }
    static float enemyZ(int realm, int submap, int slot) { return point(region(realm).enemyPoints, slot).z; }
    static float enemyX(int slot) { return point(region(0).enemyPoints, slot).x; }
    static float enemyZ(int realm, int slot) { return point(region(realm).enemyPoints, slot).z; }
    static float memoryX(int realm, int submap, int index) { return point(region(realm).memoryPoints, index).x; }
    static float memoryZ(int realm, int submap, int index) { return point(region(realm).memoryPoints, index).z; }
    static float memoryX(int realm, int index) { return point(region(realm).memoryPoints, index).x; }
    static float memoryZ(int realm, int index) { return point(region(realm).memoryPoints, index).z; }
    static float chestX(int realm, int submap) { return region(realm).chestPoint.x; }
    static float chestZ(int realm, int submap) { return region(realm).chestPoint.z; }
    static float chestZ(int realm) { return region(realm).chestPoint.z; }
    static float spawnX(int realm, int submap) { return -.65f; }
    static float spawnZ(int realm, int submap) { return 0; }

    static boolean positionValid(int realm, float x, float z) { return positionValid(realm, 0, x, z); }

    static boolean positionValid(int realm, int submap, float x, float z) {
        if (!validSubmap(realm, submap) || !Float.isFinite(x) || !Float.isFinite(z)) return false;
        if (Math.abs(x) > width(realm) || z < -16 || z > maxZ(realm)) return false;
        if (realm == 2 && x > 24.85 + Math.sin(z * .055) * 3.3 + Math.sin(z * .13) * 1.1) return false;
        return realm >= 2 || z <= 77.4f || z >= 80.6f || x >= -10.3f && x <= 6.3f;
    }

    static double distance(float ax, float az, float bx, float bz) { return Math.hypot(ax - bx, az - bz); }

    private static PointDef point(List<PointDef> points, int index) {
        return points.get(Math.max(0, Math.min(points.size() - 1, index)));
    }
}
