package com.iohao.mmo.adventure.service;

import com.iohao.mmo.adventure.entity.NativeAdventureProgress;
import com.iohao.mmo.adventure.entity.NativeTalentProgress;
import com.iohao.mmo.adventure.rules.CombatMath;
import com.iohao.mmo.adventure.rules.GameplayConfig;
import com.iohao.mmo.adventure.rules.GameplayConfig.CareerDef;
import com.iohao.mmo.adventure.rules.GameplayConfig.TalentDef;
import com.iohao.mmo.bag.service.ServerEconomyService;
import com.iohao.mmo.level.entity.Level;
import com.iohao.mmo.level.service.LevelService;
import com.iohao.mmo.person.entity.Person;
import com.iohao.mmo.person.service.PersonService;
import com.iohao.mmo.talent.proto.NativeTalentRank;
import com.iohao.mmo.talent.proto.NativeTalentState;
import org.springframework.data.mongodb.core.MongoTemplate;
import org.springframework.stereotype.Service;

import java.util.HashMap;
import java.util.Map;

/**
 * 职业天赋树：唯一真源是 config/gameplay/talent.json 与 level.json（经 GameplayConfig / CombatMath 读取）。
 * 天赋点 = CombatMath.talentPointsTotal(等级, 已通关章节数, 周目)；加点/重置全部由服务端权威结算。
 */
@Service
public class NativeTalentService {

    /** 灵魄（重置天赋的消耗材料）。 */
    public static final String ESSENCE_ITEM = "material_003";

    private final MongoTemplate mongo;
    private final LevelService levels;
    private final ServerEconomyService economy;
    private final PersonService people;
    /** 战斗用的加成快照缓存：避免 NativeAdventureService 每次出手都回源 Mongo。 */
    private final Map<Long, TalentBonus> bonusCache = new HashMap<>();

    public NativeTalentService(MongoTemplate mongo, LevelService levels, ServerEconomyService economy, PersonService people) {
        this.mongo = mongo;
        this.levels = levels;
        this.economy = economy;
        this.people = people;
    }

    /** 战斗读取入口：命中缓存时零 Mongo 往返；learn / reset / state 会刷新缓存。 */
    public synchronized TalentBonus bonus(long userId) {
        if (userId <= 0) return TalentBonus.NONE;
        TalentBonus cached = bonusCache.get(userId);
        if (cached != null) return cached;
        TalentBonus computed = aggregate(careerOf(userId), progress(userId));
        bonusCache.put(userId, computed);
        return computed;
    }

    public synchronized NativeTalentState state(long userId) {
        if (userId <= 0) throw new IllegalArgumentException("请先登录");
        return build(userId, true, "");
    }

    public synchronized NativeTalentState learn(long userId, String talentId) {
        if (userId <= 0) throw new IllegalArgumentException("请先登录");
        GameplayConfig.ensureLoaded();
        int career = careerOf(userId);
        TalentDef talent = findTalent(career, talentId);
        if (talent == null) return build(userId, false, "当前职业没有这个天赋");
        NativeTalentProgress progress = progress(userId);
        int rank = rankOf(progress, talent.id);
        if (rank >= talent.maxRank) return build(userId, false, "该天赋已满级");
        if (pointsRemaining(userId, progress) <= 0) return build(userId, false, "天赋点不足");
        progress.ranks.put(talent.id, rank + 1);
        progress.updatedAt = System.currentTimeMillis();
        mongo.save(progress);
        return build(userId, true, "");
    }

    public synchronized NativeTalentState reset(long userId) {
        if (userId <= 0) throw new IllegalArgumentException("请先登录");
        GameplayConfig.ensureLoaded();
        int cost = Math.max(0, GameplayConfig.level.talentResetEssenceCost);
        NativeTalentProgress progress = progress(userId);
        if (pointsUsed(progress) <= 0) return build(userId, false, "尚未投入天赋点");
        if (cost > 0 && !economy.spendMaterial(userId, ESSENCE_ITEM, cost, "native-talent:reset:" + userId))
            return build(userId, false, "灵魄不足，需要 " + cost);
        progress.ranks.clear();
        progress.updatedAt = System.currentTimeMillis();
        mongo.save(progress);
        return build(userId, true, "");
    }

    private NativeTalentState build(long userId, boolean accepted, String message) {
        GameplayConfig.ensureLoaded();
        NativeTalentProgress progress = progress(userId);
        int career = careerOf(userId);
        TalentBonus bonus = aggregate(career, progress);
        bonusCache.put(userId, bonus);

        NativeTalentState state = new NativeTalentState();
        state.accepted = accepted;
        state.message = message;
        state.career = career;
        state.pointsTotal = pointsTotal(userId);
        state.pointsUsed = pointsUsed(progress);
        state.pointsRemaining = state.pointsTotal - state.pointsUsed;
        state.resetEssenceCost = Math.max(0, GameplayConfig.level.talentResetEssenceCost);
        state.essence = essence(userId);
        state.attackPercent = bonus.attackPercent();
        state.defensePercent = bonus.defensePercent();
        state.critBonus = bonus.critBonus();
        state.skillBonus = bonus.skillBonus();
        state.ultimateBonus = bonus.ultimateBonus();
        state.guardReduction = bonus.guardReduction();
        state.cooldownReduction = bonus.cooldownReduction();
        CareerDef careerDef = careerDef(career);
        if (careerDef != null && careerDef.talents != null) {
            for (TalentDef talent : careerDef.talents) {
                NativeTalentRank item = new NativeTalentRank();
                item.talentId = talent.id;
                item.rank = rankOf(progress, talent.id);
                item.maxRank = talent.maxRank;
                state.ranks.add(item);
            }
        }
        return state;
    }

    /** 只统计当前职业的天赋；数值一律走 CombatMath.talentValue，不在此处重新推导公式。 */
    private static TalentBonus aggregate(int career, NativeTalentProgress progress) {
        CareerDef careerDef = careerDef(career);
        if (careerDef == null || careerDef.talents == null) return TalentBonus.NONE;
        double attackPercent = 0, defensePercent = 0, critBonus = 0, skillBonus = 0,
                ultimateBonus = 0, guardReduction = 0, cooldownReduction = 0;
        for (TalentDef talent : careerDef.talents) {
            int rank = rankOf(progress, talent.id);
            if (rank <= 0) continue;
            double value = CombatMath.talentValue(career, talent.id, rank);
            if (value == 0) continue;
            switch (talent.stat == null ? "" : talent.stat) {
                case "attackPercent" -> attackPercent += value;
                case "defensePercent" -> defensePercent += value;
                case "critChance" -> critBonus += value;
                case "skillMultiplier" -> skillBonus += value;
                case "ultimateMultiplier" -> ultimateBonus += value;
                case "guardReduction" -> guardReduction += value;
                case "cooldownReduction" -> cooldownReduction += value;
                default -> { }
            }
        }
        return new TalentBonus(attackPercent, defensePercent, critBonus, skillBonus, ultimateBonus, guardReduction, cooldownReduction);
    }

    private int pointsRemaining(long userId, NativeTalentProgress progress) {
        return pointsTotal(userId) - pointsUsed(progress);
    }

    private int pointsTotal(long userId) {
        NativeAdventureProgress adventure = mongo.findById(userId, NativeAdventureProgress.class);
        int chapters = adventure == null ? 0 : Integer.bitCount(adventure.chapterClearedMask);
        int ngLevel = adventure == null ? 0 : adventure.ngLevel;
        return CombatMath.talentPointsTotal(levelOf(userId), chapters, ngLevel);
    }

    private int levelOf(long userId) {
        Level level = levels.ofLevel(userId);
        return level == null ? 1 : level.getLevel();
    }

    /** 已用点数 = 存档里全部阶数之和（跨职业的历史加点同样占用点数）。 */
    private static int pointsUsed(NativeTalentProgress progress) {
        int used = 0;
        for (Integer rank : progress.ranks.values()) if (rank != null && rank > 0) used += rank;
        return used;
    }

    private static int rankOf(NativeTalentProgress progress, String talentId) {
        Integer rank = progress.ranks.get(talentId);
        return rank == null ? 0 : Math.max(0, rank);
    }

    private int essence(long userId) {
        return Math.max(0, economy.materialQuantity(userId, ESSENCE_ITEM));
    }

    /** 职业 = 人物职业：ATTACK → 0 裂空 / DEFENSE → 1 镇岳 / AGILITY → 2 影刃。 */
    private int careerOf(long userId) {
        Person person = people.getPersonById(userId);
        String profession = person == null ? null : person.getProfession();
        if ("DEFENSE".equals(profession)) return 1;
        if ("AGILITY".equals(profession)) return 2;
        return 0;
    }

    private static CareerDef careerDef(int career) {
        GameplayConfig.ensureLoaded();
        var careers = GameplayConfig.talent.careers;
        if (careers == null || careers.isEmpty()) return null;
        for (CareerDef def : careers) if (def.career == career) return def;
        return career >= 0 && career < careers.size() ? careers.get(career) : null;
    }

    private static TalentDef findTalent(int career, String talentId) {
        if (talentId == null || talentId.isBlank()) return null;
        CareerDef careerDef = careerDef(career);
        if (careerDef == null || careerDef.talents == null) return null;
        for (TalentDef talent : careerDef.talents) if (talentId.equals(talent.id)) return talent;
        return null;
    }

    private NativeTalentProgress progress(long userId) {
        NativeTalentProgress progress = mongo.findById(userId, NativeTalentProgress.class);
        if (progress == null) { progress = new NativeTalentProgress(); progress.userId = userId; }
        if (progress.ranks == null) progress.ranks = new HashMap<>();
        return progress;
    }

    /** 战斗只读快照：全部为比例值（0.15 = +15%）。 */
    public record TalentBonus(double attackPercent, double defensePercent, double critBonus,
                              double skillBonus, double ultimateBonus, double guardReduction,
                              double cooldownReduction) {
        public static final TalentBonus NONE = new TalentBonus(0, 0, 0, 0, 0, 0, 0);
    }
}
