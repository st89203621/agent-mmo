using System;

namespace Lunhui.Rules
{
    /// <summary>
    /// 战斗与成长数值。公开方法只接受 int/double/bool/string 并只返回 int/double/bool，
    /// 与 logic/adventure-logic 的 CombatMath 逐字镜像，由 tools/Verify-Rules.ps1 逐位比对。
    /// </summary>
    public static class CombatMath
    {
        private static int Clamp(int value, int min, int max) => value < min ? min : (value > max ? max : value);
        private static double Clamp01(double value) => value < 0 ? 0 : (value > 1 ? 1 : value);
        private static int Round(double value) => (int)Math.Floor(value + 0.5);

        public static int MaxHealth(int level, int career, int equipHealth)
        {
            GameplayConfig.EnsureLoaded();
            var combat = GameplayConfig.combat;
            int c = Clamp(career, 0, combat.careerHealthBonus.Length - 1);
            return combat.healthBase + Clamp(level, 0, GameplayConfig.level.maxLevel) * combat.healthPerLevel
                + combat.careerHealthBonus[c] + Math.Max(0, equipHealth);
        }

        public static int Attack(int level, int career, int equipAttack, double attackPercent)
        {
            GameplayConfig.EnsureLoaded();
            var combat = GameplayConfig.combat;
            int c = Clamp(career, 0, combat.careerAttackScale.Length - 1);
            int baseValue = combat.attackBase + Clamp(level, 0, GameplayConfig.level.maxLevel) * combat.attackPerLevel
                + Math.Max(0, equipAttack);
            return Round(baseValue * combat.careerAttackScale[c] * (1 + attackPercent));
        }

        public static int Defense(int level, int equipDefense, double defensePercent)
        {
            GameplayConfig.EnsureLoaded();
            var combat = GameplayConfig.combat;
            int baseValue = combat.defenseBase + Clamp(level, 0, GameplayConfig.level.maxLevel) * combat.defensePerLevel
                + Math.Max(0, equipDefense);
            return Round(baseValue * (1 + defensePercent));
        }

        public static double CritChance(int career, double bonusCrit)
        {
            GameplayConfig.EnsureLoaded();
            var combat = GameplayConfig.combat;
            int c = Clamp(career, 0, combat.careerCritChance.Length - 1);
            return Clamp01(combat.careerCritChance[c] + bonusCrit);
        }

        public static int ExperienceRequired(int level)
        {
            GameplayConfig.EnsureLoaded();
            var config = GameplayConfig.level;
            return config.expBase + Clamp(level, 1, config.maxLevel) * config.expPerLevel;
        }

        public static int TalentPointsTotal(int level, int chaptersCleared, int ngLevel)
        {
            GameplayConfig.EnsureLoaded();
            var config = GameplayConfig.level;
            int points = Clamp(level, 0, config.maxLevel) / config.talentPointsEveryLevels
                + Math.Max(0, chaptersCleared) * config.talentPointsPerChapterClear + Math.Max(0, ngLevel);
            return Math.Min(points, config.talentMaxPoints);
        }

        public static double Mitigate(double raw, int defense)
        {
            GameplayConfig.EnsureLoaded();
            var combat = GameplayConfig.combat;
            return raw * combat.defenseConstant / (combat.defenseConstant + Math.Max(0, defense));
        }

        public static int PlayerHitDamage(int attack, double skillMultiplier, int comboStacks, bool finisher, bool counter, double variance)
        {
            GameplayConfig.EnsureLoaded();
            var combat = GameplayConfig.combat;
            double combo = 1 + combat.comboPerHit * Clamp(comboStacks, 0, combat.comboMaxStacks);
            double value = attack * skillMultiplier * combo;
            if (finisher) value *= combat.finisherMultiplier;
            if (counter) value *= combat.counterMultiplier;
            value *= variance;
            return Round(value);
        }

        public static int NextCombo(int current, bool windowExpired)
        {
            GameplayConfig.EnsureLoaded();
            var combat = GameplayConfig.combat;
            int stacks = Math.Max(0, current);
            return windowExpired ? 1 : Math.Min(stacks + 1, combat.comboMaxStacks);
        }

        public static bool IsFinisher(int comboCount)
        {
            GameplayConfig.EnsureLoaded();
            int every = GameplayConfig.combat.finisherEvery;
            return comboCount > 0 && every > 0 && comboCount % every == 0;
        }

        public static int EnemyHitDamage(double raw, int defense, double guardScale, bool weak)
        {
            GameplayConfig.EnsureLoaded();
            var combat = GameplayConfig.combat;
            double value = Mitigate(raw, defense);
            if (guardScale > 0) value *= guardScale;
            if (weak) value *= combat.deathWeakDamageScale;
            return Round(value);
        }

        public static double SkillCooldown(int career, string skillId, double cooldownReduction)
        {
            GameplayConfig.EnsureLoaded();
            SkillDef skill = FindSkill(career, skillId);
            if (skill == null) return 0;
            return skill.cooldownSeconds * Math.Max(0.1, 1 - cooldownReduction);
        }

        public static double SkillMultiplier(int career, string skillId, double skillBonus, double ultimateBonus)
        {
            GameplayConfig.EnsureLoaded();
            SkillDef skill = FindSkill(career, skillId);
            if (skill == null) return 0;
            double value = skill.multiplier;
            if (skillId == "skill") value *= (1 + skillBonus);
            else if (skillId == "ultimate") value *= (1 + ultimateBonus);
            return value;
        }

        public static double SkillGuardScale(int career, string skillId)
        {
            GameplayConfig.EnsureLoaded();
            SkillDef skill = FindSkill(career, skillId);
            return skill == null ? 0 : skill.guardScale;
        }

        public static int EnemyMaxHealth(int level, bool boss, bool elite, int kind, bool summon)
        {
            GameplayConfig.EnsureLoaded();
            var combat = GameplayConfig.combat;
            int lv = Clamp(level, 1, GameplayConfig.level.maxLevel);
            int baseValue = boss
                ? combat.bossHealthBase + lv * combat.bossHealthPerLevel
                : combat.normalHealthBase + lv * combat.normalHealthPerLevel;
            double scale = 1.0;
            if (elite) scale *= combat.eliteHealthScale;
            if (!boss) scale *= KindHealthScale(kind);
            if (summon) scale *= combat.summonHealthScale;
            return Round(baseValue * scale);
        }

        public static double EnemyRawDamage(int level, int kind, bool boss, double nightScale, double enrageScale)
        {
            GameplayConfig.EnsureLoaded();
            var combat = GameplayConfig.combat;
            int lv = Clamp(level, 1, GameplayConfig.level.maxLevel);
            double raw;
            if (boss)
            {
                raw = combat.boss.damageBase + lv * combat.boss.damagePerLevel;
            }
            else
            {
                EnemyKindDef def = KindDef(kind);
                raw = def.damageBase + lv * def.damagePerLevel;
            }
            return raw * nightScale * enrageScale;
        }

        public static bool IsEnraged(double healthRatio)
        {
            GameplayConfig.EnsureLoaded();
            return healthRatio <= GameplayConfig.combat.bossEnrageHealthRatio;
        }

        public static int EnemyKind(int realm, int slot)
        {
            GameplayConfig.EnsureLoaded();
            KindOrderDef order = FindKindOrder(realm);
            if (order == null || order.kinds.Length == 0) return 0;
            return order.kinds[Clamp(slot, 0, order.kinds.Length - 1)];
        }

        public static double TalentValue(int career, string talentId, int rank)
        {
            GameplayConfig.EnsureLoaded();
            var careers = GameplayConfig.talent.careers;
            CareerDef careerDef = careers[Clamp(career, 0, careers.Length - 1)];
            foreach (TalentDef talent in careerDef.talents)
            {
                if (talent.id != talentId) continue;
                return talent.valuePerRank * Clamp(rank, 0, talent.maxRank);
            }
            return 0;
        }

        public static int ChapterOfRealm(int realm)
        {
            GameplayConfig.EnsureLoaded();
            foreach (ChapterDef chapter in GameplayConfig.chapter.chapters)
                if (chapter.realm == realm) return chapter.id;
            return 0;
        }

        public static int ChapterRequiredLevel(int chapter)
        {
            GameplayConfig.EnsureLoaded();
            foreach (ChapterDef def in GameplayConfig.chapter.chapters)
                if (def.id == chapter) return def.requiredLevel;
            return 0;
        }

        public static bool ChapterUnlocked(int chapter, int level, int clearedChapters)
        {
            if (chapter <= 1) return true;
            if (clearedChapters < chapter - 1) return false;
            return level >= ChapterRequiredLevel(chapter);
        }

        public static int DailyKillRemaining(int killsToday)
        {
            GameplayConfig.EnsureLoaded();
            return Math.Max(0, GameplayConfig.level.dailyKillCap - Math.Max(0, killsToday));
        }

        private static SkillDef FindSkill(int career, string skillId)
        {
            foreach (SkillDef skill in GameplayConfig.combat.skills)
                if (skill.career == career && skill.id == skillId) return skill;
            return null;
        }

        private static EnemyKindDef KindDef(int kind)
        {
            var kinds = GameplayConfig.combat.enemyKinds;
            return kinds[Clamp(kind, 0, kinds.Length - 1)];
        }

        private static double KindHealthScale(int kind) => KindDef(kind).healthScale;

        private static KindOrderDef FindKindOrder(int realm)
        {
            foreach (KindOrderDef order in GameplayConfig.combat.kindOrders)
                if (order.realm == realm) return order;
            return null;
        }
    }
}
