package com.iohao.mmo.adventure.rules;

/**
 * 战斗与成长数值。公开方法只接受 int/double/boolean/String 并只返回 int/double/boolean，
 * 与 unity-client 的 CombatMath 逐字镜像，由 tools/Verify-Rules.ps1 逐位比对。
 */
public final class CombatMath {

    private CombatMath() {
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

    public static int maxHealth(int level, int career, int equipHealth) {
        GameplayConfig.ensureLoaded();
        var combat = GameplayConfig.combat;
        int c = clamp(career, 0, combat.careerHealthBonus.size() - 1);
        return combat.healthBase + clamp(level, 0, GameplayConfig.level.maxLevel) * combat.healthPerLevel
                + combat.careerHealthBonus.get(c) + Math.max(0, equipHealth);
    }

    public static int attack(int level, int career, int equipAttack, double attackPercent) {
        GameplayConfig.ensureLoaded();
        var combat = GameplayConfig.combat;
        int c = clamp(career, 0, combat.careerAttackScale.size() - 1);
        int baseValue = combat.attackBase + clamp(level, 0, GameplayConfig.level.maxLevel) * combat.attackPerLevel
                + Math.max(0, equipAttack);
        return round(baseValue * combat.careerAttackScale.get(c) * (1 + attackPercent));
    }

    public static int defense(int level, int equipDefense, double defensePercent) {
        GameplayConfig.ensureLoaded();
        var combat = GameplayConfig.combat;
        int baseValue = combat.defenseBase + clamp(level, 0, GameplayConfig.level.maxLevel) * combat.defensePerLevel
                + Math.max(0, equipDefense);
        return round(baseValue * (1 + defensePercent));
    }

    public static double critChance(int career, double bonusCrit) {
        GameplayConfig.ensureLoaded();
        var combat = GameplayConfig.combat;
        int c = clamp(career, 0, combat.careerCritChance.size() - 1);
        return clamp01(combat.careerCritChance.get(c) + bonusCrit);
    }

    public static int experienceRequired(int level) {
        GameplayConfig.ensureLoaded();
        var config = GameplayConfig.level;
        return config.expBase + clamp(level, 1, config.maxLevel) * config.expPerLevel;
    }

    public static int talentPointsTotal(int level, int chaptersCleared, int ngLevel) {
        GameplayConfig.ensureLoaded();
        var config = GameplayConfig.level;
        int points = clamp(level, 0, config.maxLevel) / config.talentPointsEveryLevels
                + Math.max(0, chaptersCleared) * config.talentPointsPerChapterClear + Math.max(0, ngLevel);
        return Math.min(points, config.talentMaxPoints);
    }

    public static double mitigate(double raw, int defense) {
        GameplayConfig.ensureLoaded();
        var combat = GameplayConfig.combat;
        return raw * combat.defenseConstant / (combat.defenseConstant + Math.max(0, defense));
    }

    public static int playerHitDamage(int attack, double skillMultiplier, int comboStacks, boolean finisher, boolean counter, double variance) {
        GameplayConfig.ensureLoaded();
        var combat = GameplayConfig.combat;
        double combo = 1 + combat.comboPerHit * clamp(comboStacks, 0, combat.comboMaxStacks);
        double value = attack * skillMultiplier * combo;
        if (finisher) value *= combat.finisherMultiplier;
        if (counter) value *= combat.counterMultiplier;
        value *= variance;
        return round(value);
    }

    public static int nextCombo(int current, boolean windowExpired) {
        GameplayConfig.ensureLoaded();
        var combat = GameplayConfig.combat;
        int stacks = Math.max(0, current);
        return windowExpired ? 1 : Math.min(stacks + 1, combat.comboMaxStacks);
    }

    public static boolean isFinisher(int comboCount) {
        GameplayConfig.ensureLoaded();
        int every = GameplayConfig.combat.finisherEvery;
        return comboCount > 0 && every > 0 && comboCount % every == 0;
    }

    public static int enemyHitDamage(double raw, int defense, double guardScale, boolean weak) {
        GameplayConfig.ensureLoaded();
        var combat = GameplayConfig.combat;
        double value = mitigate(raw, defense);
        if (guardScale > 0) value *= guardScale;
        if (weak) value *= combat.deathWeakDamageScale;
        return round(value);
    }

    public static double skillCooldown(int career, String skillId, double cooldownReduction) {
        GameplayConfig.ensureLoaded();
        var skill = findSkill(career, skillId);
        if (skill == null) return 0;
        return skill.cooldownSeconds * Math.max(0.1, 1 - cooldownReduction);
    }

    public static double skillMultiplier(int career, String skillId, double skillBonus, double ultimateBonus) {
        GameplayConfig.ensureLoaded();
        var skill = findSkill(career, skillId);
        if (skill == null) return 0;
        double value = skill.multiplier;
        if ("skill".equals(skillId)) value *= (1 + skillBonus);
        else if ("ultimate".equals(skillId)) value *= (1 + ultimateBonus);
        return value;
    }

    public static double skillGuardScale(int career, String skillId) {
        GameplayConfig.ensureLoaded();
        var skill = findSkill(career, skillId);
        return skill == null ? 0 : skill.guardScale;
    }

    public static int enemyMaxHealth(int level, boolean boss, boolean elite, int kind, boolean summon) {
        GameplayConfig.ensureLoaded();
        var combat = GameplayConfig.combat;
        int lv = clamp(level, 1, GameplayConfig.level.maxLevel);
        int baseValue = boss
                ? combat.bossHealthBase + lv * combat.bossHealthPerLevel
                : combat.normalHealthBase + lv * combat.normalHealthPerLevel;
        double scale = 1.0;
        if (elite) scale *= combat.eliteHealthScale;
        if (!boss) scale *= kindHealthScale(kind);
        if (summon) scale *= combat.summonHealthScale;
        return round(baseValue * scale);
    }

    public static double enemyRawDamage(int level, int kind, boolean boss, double nightScale, double enrageScale) {
        GameplayConfig.ensureLoaded();
        var combat = GameplayConfig.combat;
        int lv = clamp(level, 1, GameplayConfig.level.maxLevel);
        double raw;
        if (boss) {
            raw = combat.boss.damageBase + lv * combat.boss.damagePerLevel;
        } else {
            var def = kindDef(kind);
            raw = def.damageBase + lv * def.damagePerLevel;
        }
        return raw * nightScale * enrageScale;
    }

    public static boolean isEnraged(double healthRatio) {
        GameplayConfig.ensureLoaded();
        return healthRatio <= GameplayConfig.combat.bossEnrageHealthRatio;
    }

    public static int enemyKind(int realm, int slot) {
        GameplayConfig.ensureLoaded();
        var order = findKindOrder(realm);
        if (order == null || order.kinds.isEmpty()) return 0;
        return order.kinds.get(clamp(slot, 0, order.kinds.size() - 1));
    }

    public static double talentValue(int career, String talentId, int rank) {
        GameplayConfig.ensureLoaded();
        var careers = GameplayConfig.talent.careers;
        var careerDef = careers.get(clamp(career, 0, careers.size() - 1));
        for (var talent : careerDef.talents) {
            if (!talent.id.equals(talentId)) continue;
            return talent.valuePerRank * clamp(rank, 0, talent.maxRank);
        }
        return 0;
    }

    public static int chapterOfRealm(int realm) {
        GameplayConfig.ensureLoaded();
        for (var chapter : GameplayConfig.chapter.chapters)
            if (chapter.realm == realm) return chapter.id;
        return 0;
    }

    public static int chapterRequiredLevel(int chapter) {
        GameplayConfig.ensureLoaded();
        for (var def : GameplayConfig.chapter.chapters)
            if (def.id == chapter) return def.requiredLevel;
        return 0;
    }

    public static boolean chapterUnlocked(int chapter, int level, int clearedChapters) {
        if (chapter <= 1) return true;
        if (clearedChapters < chapter - 1) return false;
        return level >= chapterRequiredLevel(chapter);
    }

    public static int dailyKillRemaining(int killsToday) {
        GameplayConfig.ensureLoaded();
        return Math.max(0, GameplayConfig.level.dailyKillCap - Math.max(0, killsToday));
    }

    private static GameplayConfig.SkillDef findSkill(int career, String skillId) {
        for (var skill : GameplayConfig.combat.skills)
            if (skill.career == career && skill.id.equals(skillId)) return skill;
        return null;
    }

    private static GameplayConfig.EnemyKindDef kindDef(int kind) {
        var kinds = GameplayConfig.combat.enemyKinds;
        return kinds.get(clamp(kind, 0, kinds.size() - 1));
    }

    private static double kindHealthScale(int kind) {
        return kindDef(kind).healthScale;
    }

    private static GameplayConfig.KindOrderDef findKindOrder(int realm) {
        for (var order : GameplayConfig.combat.kindOrders)
            if (order.realm == realm) return order;
        return null;
    }
}
