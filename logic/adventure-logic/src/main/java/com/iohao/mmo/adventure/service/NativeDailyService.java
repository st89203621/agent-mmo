package com.iohao.mmo.adventure.service;

import com.iohao.mmo.adventure.entity.NativeAdventureProgress;
import com.iohao.mmo.adventure.entity.NativeDailyProgress;
import com.iohao.mmo.adventure.entity.NativeLifeProgress;
import com.iohao.mmo.adventure.entity.NativeRewardGrant;
import com.iohao.mmo.adventure.proto.NativeDailyQuest;
import com.iohao.mmo.adventure.proto.NativeDailyState;
import com.iohao.mmo.adventure.rules.CombatMath;
import com.iohao.mmo.adventure.rules.GameplayConfig;
import com.iohao.mmo.adventure.rules.GameplayConfig.DailyQuestTargetDef;
import com.iohao.mmo.adventure.rules.LootTable;
import org.springframework.data.mongodb.core.MongoTemplate;
import org.springframework.stereotype.Service;

import java.time.LocalDate;
import java.time.ZoneOffset;
import java.util.ArrayList;
import java.util.List;
import java.util.function.IntSupplier;

/**
 * 每日委托：唯一真源是 config/gameplay/level.json（经 GameplayConfig / LootTable / CombatMath 读取）。
 * dayKey = UTC 的 day-of-year（1..366），与客户端 DateTime.UtcNow.DayOfYear 对齐，跨天自动重置。
 * 进度一律是「接下时的累计基线」到「当前累计」的增量；本服务对探险存档只读，不写（避免与
 * NativeAdventureService 内存中的玩家存档互相覆盖）。
 */
@Service
public class NativeDailyService {

    private final MongoTemplate mongo;
    private final NativeAdventureRewards rewards;
    private final IntSupplier dayKey;

    @org.springframework.beans.factory.annotation.Autowired
    public NativeDailyService(MongoTemplate mongo, NativeAdventureRewards rewards) {
        this(mongo, rewards, NativeDailyService::utcDayOfYear);
    }

    NativeDailyService(MongoTemplate mongo, NativeAdventureRewards rewards, IntSupplier dayKey) {
        this.mongo = mongo;
        this.rewards = rewards;
        this.dayKey = dayKey;
    }

    /** UTC 的 day-of-year（1..366），与客户端 DateTime.UtcNow.DayOfYear 对齐。 */
    static int utcDayOfYear() {
        return LocalDate.now(ZoneOffset.UTC).getDayOfYear();
    }

    public synchronized NativeDailyState state(long userId) {
        if (userId <= 0) throw new IllegalArgumentException("请先登录");
        return build(userId, progress(userId), true, "");
    }

    public synchronized NativeDailyState accept(long userId, int kind) {
        if (userId <= 0) throw new IllegalArgumentException("请先登录");
        GameplayConfig.ensureLoaded();
        NativeDailyProgress progress = progress(userId);
        int index = indexOf(kind);
        if (index < 0) return build(userId, progress, false, "委托不存在");
        if ((progress.acceptedMask & (1 << index)) != 0) return build(userId, progress, false, "今日已接下");

        DailyQuestTargetDef def = quests().get(index);
        if (def.kind == 1) {
            // 净化委托：记录当日普通/精英/首领击杀的基线。
            NativeAdventureProgress adventure = mongo.findById(userId, NativeAdventureProgress.class);
            boolean today = adventure != null && adventure.dailyKillDayKey == progress.dayKey;
            progress.purgeBase.set(0, today ? adventure.dailyNormalKills : 0);
            progress.purgeBase.set(1, today ? adventure.dailyEliteKills : 0);
            progress.purgeBase.set(2, today ? adventure.dailyBossKills : 0);
        } else {
            progress.base.set(index, def.kind == 0 ? life(userId).fishTotal : life(userId).herbTotal);
        }
        progress.acceptedMask |= 1 << index;
        progress.updatedAt = System.currentTimeMillis();
        mongo.save(progress);
        return build(userId, progress, true, "");
    }

    public synchronized NativeDailyState claim(long userId, int kind) {
        if (userId <= 0) throw new IllegalArgumentException("请先登录");
        GameplayConfig.ensureLoaded();
        NativeDailyProgress progress = progress(userId);
        int index = indexOf(kind);
        if (index < 0) return build(userId, progress, false, "委托不存在");
        if ((progress.acceptedMask & (1 << index)) == 0) return build(userId, progress, false, "尚未接下委托");
        if ((progress.claimedMask & (1 << index)) != 0) return build(userId, progress, false, "今日已领取");
        DailyQuestTargetDef def = quests().get(index);
        if (progress(userId, progress, index, def) < def.target) return build(userId, progress, false, "尚未完成");

        // 先入账再置位：入账走语义化回执（sourceKey 含 dayKey），重放不会重复发放。
        NativeRewardGrant grant = new NativeRewardGrant();
        grant.gold = LootTable.dailyQuestReward(kind, 0);
        grant.essence = LootTable.dailyQuestReward(kind, 1);
        grant.experience = LootTable.dailyQuestReward(kind, 2);
        grant.sourceKey = "daily:" + progress.dayKey + ":" + kind;
        rewards.applyExternal(userId, grant);

        progress.claimedMask |= 1 << index;
        progress.updatedAt = System.currentTimeMillis();
        mongo.save(progress);
        return build(userId, progress, true, "");
    }

    private NativeDailyState build(long userId, NativeDailyProgress progress, boolean accepted, String message) {
        GameplayConfig.ensureLoaded();
        NativeDailyState state = new NativeDailyState();
        state.accepted = accepted;
        state.message = message;
        state.dayKey = progress.dayKey;
        List<DailyQuestTargetDef> defs = quests();
        for (int index = 0; index < defs.size(); index++) {
            DailyQuestTargetDef def = defs.get(index);
            NativeDailyQuest quest = new NativeDailyQuest();
            quest.kind = def.kind;
            quest.id = def.id;
            quest.title = def.title;
            quest.desc = def.desc;
            quest.target = def.target;
            quest.accepted = (progress.acceptedMask & (1 << index)) != 0;
            quest.claimed = (progress.claimedMask & (1 << index)) != 0;
            quest.progress = quest.accepted ? progress(userId, progress, index, def) : 0;
            quest.rewardCoins = LootTable.dailyQuestReward(def.kind, 0);
            quest.rewardEssence = LootTable.dailyQuestReward(def.kind, 1);
            quest.rewardExp = LootTable.dailyQuestReward(def.kind, 2);
            state.quests.add(quest);
        }
        return state;
    }

    /** progress = clamp(当前累计 − 基线, 0, target)。 */
    private int progress(long userId, NativeDailyProgress progress, int index, DailyQuestTargetDef def) {
        int value = switch (def.kind) {
            case 0 -> life(userId).fishTotal - base(progress, index);
            case 1 -> purgeDelta(userId, progress);
            case 2 -> life(userId).herbTotal - base(progress, index);
            default -> 0;
        };
        return Math.max(0, Math.min(Math.max(0, def.target), value));
    }

    /**
     * 净化进度 = min(普通怪击杀增量, 当日剩余额度) + 精英击杀增量 + 首领击杀增量。
     * 普通怪当日贡献封顶 level.json 的 dailyKillCap（接下时的剩余额度用 CombatMath.dailyKillRemaining 计算），
     * 精英 / 首领不设上限。
     */
    private int purgeDelta(long userId, NativeDailyProgress progress) {
        NativeAdventureProgress adventure = mongo.findById(userId, NativeAdventureProgress.class);
        if (adventure == null || adventure.dailyKillDayKey != progress.dayKey) return 0;
        int normalDelta = Math.max(0, adventure.dailyNormalKills - purgeBase(progress, 0));
        int eliteDelta = Math.max(0, adventure.dailyEliteKills - purgeBase(progress, 1));
        int bossDelta = Math.max(0, adventure.dailyBossKills - purgeBase(progress, 2));
        return Math.min(normalDelta, CombatMath.dailyKillRemaining(purgeBase(progress, 0))) + eliteDelta + bossDelta;
    }

    private static List<DailyQuestTargetDef> quests() {
        GameplayConfig.ensureLoaded();
        List<DailyQuestTargetDef> all = GameplayConfig.level.dailyQuestTargets;
        if (all == null || all.isEmpty()) return List.of();
        int count = Math.max(0, GameplayConfig.level.dailyQuestCount);
        return all.subList(0, Math.min(count, all.size()));
    }

    private static int indexOf(int kind) {
        List<DailyQuestTargetDef> defs = quests();
        for (int index = 0; index < defs.size(); index++) if (defs.get(index).kind == kind) return index;
        return -1;
    }

    private static int base(NativeDailyProgress progress, int index) {
        return index < progress.base.size() ? Math.max(0, progress.base.get(index)) : 0;
    }

    private static int purgeBase(NativeDailyProgress progress, int index) {
        return index < progress.purgeBase.size() ? Math.max(0, progress.purgeBase.get(index)) : 0;
    }

    private NativeLifeProgress life(long userId) {
        NativeLifeProgress life = mongo.findById(userId, NativeLifeProgress.class);
        return life == null ? new NativeLifeProgress() : life;
    }

    /** 跨天自动重置：dayKey 变化时清空已接 / 已领与全部基线。 */
    private NativeDailyProgress progress(long userId) {
        NativeDailyProgress progress = mongo.findById(userId, NativeDailyProgress.class);
        if (progress == null) { progress = new NativeDailyProgress(); progress.userId = userId; }
        if (progress.base == null || progress.base.size() != 3) progress.base = new ArrayList<>(List.of(0, 0, 0));
        if (progress.purgeBase == null || progress.purgeBase.size() != 3) progress.purgeBase = new ArrayList<>(List.of(0, 0, 0));
        int today = dayKey.getAsInt();
        if (progress.dayKey != today) {
            progress.dayKey = today;
            progress.acceptedMask = 0;
            progress.claimedMask = 0;
            progress.base = new ArrayList<>(List.of(0, 0, 0));
            progress.purgeBase = new ArrayList<>(List.of(0, 0, 0));
            progress.updatedAt = System.currentTimeMillis();
            mongo.save(progress);
        }
        return progress;
    }
}
