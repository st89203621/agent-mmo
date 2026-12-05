package com.iohao.mmo.adventure.service;

import com.iohao.mmo.adventure.entity.NativeAdventureProgress;
import com.iohao.mmo.adventure.entity.NativeDailyProgress;
import com.iohao.mmo.adventure.entity.NativeLifeProgress;
import com.iohao.mmo.adventure.entity.NativeRewardGrant;
import com.iohao.mmo.adventure.proto.NativeDailyQuest;
import com.iohao.mmo.adventure.proto.NativeDailyState;
import com.iohao.mmo.adventure.rules.GameplayConfig;
import com.iohao.mmo.adventure.rules.LootTable;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;
import org.mockito.ArgumentCaptor;
import org.springframework.data.mongodb.core.MongoTemplate;

import java.util.List;
import java.util.concurrent.atomic.AtomicInteger;

import static org.junit.jupiter.api.Assertions.*;
import static org.mockito.ArgumentMatchers.*;
import static org.mockito.Mockito.*;

class NativeDailyServiceTest {

    private static final long USER = 7L;
    private static final int DAY = 339;

    private MongoTemplate mongo;
    private NativeAdventureRewards rewards;
    private NativeDailyProgress progress;
    private NativeLifeProgress life;
    private NativeAdventureProgress adventure;
    private AtomicInteger day;
    private NativeDailyService service;

    @BeforeEach
    void setup() {
        GameplayConfig.ensureLoaded();
        mongo = mock(MongoTemplate.class);
        rewards = mock(NativeAdventureRewards.class);
        day = new AtomicInteger(DAY);

        progress = new NativeDailyProgress();
        progress.userId = USER;
        life = new NativeLifeProgress();
        life.userId = USER;
        adventure = new NativeAdventureProgress();
        adventure.userId = USER;
        adventure.dailyKillDayKey = DAY;

        when(mongo.findById(eq(USER), eq(NativeDailyProgress.class))).thenReturn(progress);
        when(mongo.findById(eq(USER), eq(NativeLifeProgress.class))).thenReturn(life);
        when(mongo.findById(eq(USER), eq(NativeAdventureProgress.class))).thenReturn(adventure);
        when(mongo.save(any())).thenAnswer(call -> call.getArgument(0));

        service = new NativeDailyService(mongo, rewards, day::get);
    }

    @Test
    void stateComesFromConfigAndEveryQuestStartsUnaccepted() {
        NativeDailyState state = service.state(USER);
        assertTrue(state.accepted);
        assertEquals("", state.message);
        assertEquals(DAY, state.dayKey);
        assertEquals(GameplayConfig.level.dailyQuestCount, state.quests.size());
        assertEquals(List.of(0, 1, 2), state.quests.stream().map(quest -> quest.kind).toList());
        for (NativeDailyQuest quest : state.quests) {
            assertFalse(quest.accepted);
            assertFalse(quest.claimed);
            assertEquals(0, quest.progress);
            assertEquals(LootTable.dailyQuestTarget(quest.kind), quest.target);
            assertEquals(LootTable.dailyQuestReward(quest.kind, 0), quest.rewardCoins);
            assertEquals(LootTable.dailyQuestReward(quest.kind, 1), quest.rewardEssence);
            assertEquals(LootTable.dailyQuestReward(quest.kind, 2), quest.rewardExp);
        }
    }

    @Test
    void acceptRecordsTheBaselineAndProgressIsTheDelta() {
        int target = LootTable.dailyQuestTarget(0);
        life.fishTotal = 5;
        assertTrue(service.accept(USER, 0).accepted);
        assertEquals(5, progress.base.get(0));

        life.fishTotal = 7;
        NativeDailyQuest running = quest(service.state(USER), 0);
        assertTrue(running.accepted);
        assertFalse(running.claimed);
        assertEquals(2, running.progress);

        NativeDailyState unfinished = service.claim(USER, 0);
        assertFalse(unfinished.accepted);
        assertEquals("尚未完成", unfinished.message);
        verify(rewards, never()).applyExternal(anyLong(), any());

        life.fishTotal = 5 + target;
        assertEquals(target, quest(service.state(USER), 0).progress);
        NativeDailyState claimed = service.claim(USER, 0);
        assertTrue(claimed.accepted);
        assertTrue(quest(claimed, 0).claimed);

        ArgumentCaptor<NativeRewardGrant> grant = ArgumentCaptor.forClass(NativeRewardGrant.class);
        verify(rewards).applyExternal(eq(USER), grant.capture());
        assertEquals("daily:" + DAY + ":0", grant.getValue().sourceKey);
        assertEquals(LootTable.dailyQuestReward(0, 0), grant.getValue().gold);
        assertEquals(LootTable.dailyQuestReward(0, 1), grant.getValue().essence);
        assertEquals(LootTable.dailyQuestReward(0, 2), grant.getValue().experience);

        assertEquals("今日已领取", service.claim(USER, 0).message);
        assertEquals("今日已接下", service.accept(USER, 0).message);
        verify(rewards, times(1)).applyExternal(anyLong(), any());
    }

    @Test
    void claimRequiresAnAcceptedQuestAndAKnownKind() {
        assertEquals("尚未接下委托", service.claim(USER, 2).message);
        assertEquals("委托不存在", service.claim(USER, 9).message);
        assertEquals("委托不存在", service.accept(USER, -1).message);
        assertEquals("委托不存在", service.accept(USER, 9).message);
        verify(rewards, never()).applyExternal(anyLong(), any());
    }

    @Test
    void questsResetOnANewUtcDay() {
        int target = LootTable.dailyQuestTarget(0);
        life.fishTotal = 0;
        assertTrue(service.accept(USER, 0).accepted);
        life.fishTotal = target;
        assertTrue(service.claim(USER, 0).accepted);
        assertTrue(quest(service.state(USER), 0).claimed);

        day.set(DAY + 1);
        NativeDailyState next = service.state(USER);
        assertEquals(DAY + 1, next.dayKey);
        NativeDailyQuest quest = quest(next, 0);
        assertFalse(quest.accepted);
        assertFalse(quest.claimed);
        assertEquals(0, quest.progress);
        assertEquals(0, progress.acceptedMask);
        assertEquals(0, progress.claimedMask);
        assertEquals(List.of(0, 0, 0), progress.base);

        assertTrue(service.accept(USER, 0).accepted);
        assertEquals(0, quest(service.state(USER), 0).progress, "新的一天按接下时的累计值重新计算基线");
        life.fishTotal += target;
        assertEquals(target, quest(service.state(USER), 0).progress);
    }

    @Test
    void purgeNormalKillsAreCappedByTheRemainingDailyAllowance() {
        int cap = GameplayConfig.level.dailyKillCap;
        int target = LootTable.dailyQuestTarget(1);
        adventure.dailyNormalKills = cap;
        assertTrue(service.accept(USER, 1).accepted);
        assertEquals(cap, progress.purgeBase.get(0));

        adventure.dailyNormalKills = cap * 2;
        assertEquals(0, quest(service.state(USER), 1).progress, "接下时普通怪额度已用尽，之后的普通怪不再贡献");
        assertEquals("尚未完成", service.claim(USER, 1).message);

        // 首领不设上限。
        adventure.dailyBossKills = target;
        assertEquals(target, quest(service.state(USER), 1).progress);
        assertTrue(service.claim(USER, 1).accepted);
    }

    @Test
    void purgeCountsNormalEliteAndBossKillsAndCapsTheNormalPart() {
        int target = LootTable.dailyQuestTarget(1);
        assertTrue(service.accept(USER, 1).accepted);
        adventure.dailyNormalKills = 1;
        adventure.dailyEliteKills = 2;
        adventure.dailyBossKills = 1;
        assertEquals(target, quest(service.state(USER), 1).progress, "min(普通增量, 额度) + 精英增量 + 首领增量");
        assertTrue(service.claim(USER, 1).accepted);

        ArgumentCaptor<NativeRewardGrant> grant = ArgumentCaptor.forClass(NativeRewardGrant.class);
        verify(rewards).applyExternal(eq(USER), grant.capture());
        assertEquals("daily:" + DAY + ":1", grant.getValue().sourceKey);
        assertEquals(LootTable.dailyQuestReward(1, 2), grant.getValue().experience);
    }

    @Test
    void killsRecordedOnAnotherDayDoNotCount() {
        adventure.dailyKillDayKey = DAY - 1;
        adventure.dailyNormalKills = 50;
        adventure.dailyEliteKills = 50;
        adventure.dailyBossKills = 50;
        assertTrue(service.accept(USER, 1).accepted);
        assertEquals(List.of(0, 0, 0), progress.purgeBase);
        assertEquals(0, quest(service.state(USER), 1).progress);
    }

    @Test
    void herbQuestUsesTheLifetimeHerbTotal() {
        life.herbTotal = 4;
        assertTrue(service.accept(USER, 2).accepted);
        life.herbTotal = 4 + LootTable.dailyQuestTarget(2);
        assertEquals(LootTable.dailyQuestTarget(2), quest(service.state(USER), 2).progress);
        assertTrue(service.claim(USER, 2).accepted);
    }

    private static NativeDailyQuest quest(NativeDailyState state, int kind) {
        return state.quests.stream().filter(item -> item.kind == kind).findFirst()
                .orElseThrow(() -> new IllegalArgumentException("缺少委托 " + kind));
    }
}
