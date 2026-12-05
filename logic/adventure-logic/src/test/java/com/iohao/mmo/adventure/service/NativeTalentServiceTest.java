package com.iohao.mmo.adventure.service;

import com.iohao.mmo.adventure.entity.NativeAdventureProgress;
import com.iohao.mmo.adventure.entity.NativeTalentProgress;
import com.iohao.mmo.adventure.rules.CombatMath;
import com.iohao.mmo.adventure.rules.GameplayConfig;
import com.iohao.mmo.adventure.rules.GameplayConfig.TalentDef;
import com.iohao.mmo.bag.service.ServerEconomyService;
import com.iohao.mmo.level.entity.Level;
import com.iohao.mmo.level.service.LevelService;
import com.iohao.mmo.person.entity.Person;
import com.iohao.mmo.person.service.PersonService;
import com.iohao.mmo.talent.proto.NativeTalentRank;
import com.iohao.mmo.talent.proto.NativeTalentState;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;
import org.springframework.data.mongodb.core.MongoTemplate;

import static org.junit.jupiter.api.Assertions.*;
import static org.mockito.ArgumentMatchers.*;
import static org.mockito.Mockito.*;

class NativeTalentServiceTest {

    private static final long USER = 7L;

    private MongoTemplate mongo;
    private LevelService levels;
    private ServerEconomyService economy;
    private PersonService people;
    private NativeTalentService service;
    private NativeTalentProgress progress;
    private NativeAdventureProgress adventure;
    private Level level;

    @BeforeEach
    void setup() {
        GameplayConfig.ensureLoaded();
        mongo = mock(MongoTemplate.class);
        levels = mock(LevelService.class);
        economy = mock(ServerEconomyService.class);
        people = mock(PersonService.class);

        progress = new NativeTalentProgress();
        progress.userId = USER;
        adventure = new NativeAdventureProgress();
        adventure.userId = USER;
        level = new Level();
        level.setId(USER);
        level.setLevel(25);

        when(mongo.findById(eq(USER), eq(NativeTalentProgress.class))).thenReturn(progress);
        when(mongo.findById(eq(USER), eq(NativeAdventureProgress.class))).thenReturn(adventure);
        when(mongo.save(any())).thenAnswer(call -> call.getArgument(0));
        when(levels.ofLevel(USER)).thenReturn(level);
        when(economy.materialQuantity(USER, NativeTalentService.ESSENCE_ITEM)).thenReturn(40);
        when(economy.spendMaterial(eq(USER), eq(NativeTalentService.ESSENCE_ITEM), anyInt(), anyString())).thenReturn(true);

        service = new NativeTalentService(mongo, levels, economy, people);
        career(0);
    }

    @Test
    void pointsComeFromLevelChaptersAndNewGameAndAreCapped() {
        adventure.chapterClearedMask = 0b111;
        adventure.ngLevel = 2;
        NativeTalentState state = service.state(USER);
        assertEquals(CombatMath.talentPointsTotal(25, 3, 2), state.pointsTotal);
        assertEquals(0, state.pointsUsed);
        assertEquals(state.pointsTotal, state.pointsRemaining);
        assertEquals(0, state.career);
        assertEquals(GameplayConfig.level.talentResetEssenceCost, state.resetEssenceCost);
        assertEquals(40, state.essence);
        assertEquals(3, state.ranks.size(), "当前职业的三条天赋都要回给客户端");

        level.setLevel(120);
        adventure.chapterClearedMask = 0x7f;
        adventure.ngLevel = 5;
        assertEquals(GameplayConfig.level.talentMaxPoints, service.state(USER).pointsTotal);
    }

    @Test
    void learnConsumesAPointAndIncrementsRank() {
        NativeTalentState first = service.learn(USER, "atk_t3");
        assertTrue(first.accepted);
        assertEquals("", first.message);
        assertEquals(1, rank(first, "atk_t3"));
        assertEquals(1, first.pointsUsed);
        assertEquals(first.pointsTotal - 1, first.pointsRemaining);
        assertEquals(CombatMath.talentValue(0, "atk_t3", 1), first.attackPercent, 1e-9);
        assertEquals(1, progress.ranks.get("atk_t3"));
        verify(mongo, atLeastOnce()).save(any());

        NativeTalentState second = service.learn(USER, "atk_t3");
        assertTrue(second.accepted);
        assertEquals(2, rank(second, "atk_t3"));
        assertEquals(2, second.pointsUsed);
        assertEquals(CombatMath.talentValue(0, "atk_t3", 2), second.attackPercent, 1e-9);
    }

    @Test
    void talentIsCappedAtConfiguredMaxRank() {
        int maxRank = maxRank(0, "atk_t1");
        for (int i = 0; i < maxRank; i++) assertTrue(service.learn(USER, "atk_t1").accepted);
        NativeTalentState capped = service.learn(USER, "atk_t1");
        assertFalse(capped.accepted);
        assertEquals("该天赋已满级", capped.message);
        assertEquals(maxRank, rank(capped, "atk_t1"));
        assertEquals(maxRank, capped.pointsUsed);
        assertEquals(maxRank, progress.ranks.get("atk_t1"));
    }

    @Test
    void talentOfAnotherCareerOrUnknownIdIsRejectedWithoutMutation() {
        career(1);
        NativeTalentState rejected = service.learn(USER, "atk_t1");
        assertFalse(rejected.accepted);
        assertEquals("当前职业没有这个天赋", rejected.message);
        assertEquals(0, rejected.pointsUsed);
        assertTrue(progress.ranks.isEmpty());

        assertFalse(service.learn(USER, "no_such_talent").accepted);
        assertFalse(service.learn(USER, null).accepted);
        assertEquals("当前职业没有这个天赋", service.learn(USER, " ").message);
        assertTrue(progress.ranks.isEmpty());
        verify(mongo, never()).save(any());
    }

    @Test
    void learningIsRejectedWhenNoTalentPointIsLeft() {
        level.setLevel(1);
        NativeTalentState rejected = service.learn(USER, "atk_t1");
        assertEquals(0, rejected.pointsTotal);
        assertFalse(rejected.accepted);
        assertEquals("天赋点不足", rejected.message);
        assertTrue(progress.ranks.isEmpty());
        verify(mongo, never()).save(any());
    }

    @Test
    void resetSpendsEssenceAndClearsEveryRank() {
        service.learn(USER, "atk_t1");
        service.learn(USER, "atk_t3");
        assertEquals(2, progress.ranks.size());

        NativeTalentState reset = service.reset(USER);
        assertTrue(reset.accepted);
        assertTrue(progress.ranks.isEmpty());
        assertEquals(0, reset.pointsUsed);
        assertEquals(reset.pointsTotal, reset.pointsRemaining);
        assertEquals(0, reset.skillBonus, 1e-9);
        assertEquals(0, reset.attackPercent, 1e-9);
        verify(economy).spendMaterial(eq(USER), eq(NativeTalentService.ESSENCE_ITEM),
                eq(GameplayConfig.level.talentResetEssenceCost), anyString());
    }

    @Test
    void resetWithoutAnyRankIsRejectedAndSpendsNothing() {
        NativeTalentState rejected = service.reset(USER);
        assertFalse(rejected.accepted);
        assertEquals("尚未投入天赋点", rejected.message);
        verify(economy, never()).spendMaterial(anyLong(), anyString(), anyInt(), anyString());
    }

    @Test
    void resetWithoutEnoughEssenceKeepsEveryRank() {
        service.learn(USER, "atk_t2");
        when(economy.spendMaterial(eq(USER), eq(NativeTalentService.ESSENCE_ITEM), anyInt(), anyString())).thenReturn(false);

        NativeTalentState rejected = service.reset(USER);
        assertFalse(rejected.accepted);
        assertEquals("灵魄不足，需要 " + GameplayConfig.level.talentResetEssenceCost, rejected.message);
        assertEquals(1, progress.ranks.size());
        assertEquals(1, rank(rejected, "atk_t2"));
        assertEquals(1, rejected.pointsUsed);
    }

    @Test
    void aggregatedBonusEqualsCombatMathSumAndIgnoresOtherCareers() {
        progress.ranks.put("atk_t1", 2);
        progress.ranks.put("atk_t2", 3);
        progress.ranks.put("atk_t3", 1);
        progress.ranks.put("def_t1", 2);

        NativeTalentState state = service.state(USER);
        assertEquals(CombatMath.talentValue(0, "atk_t1", 2), state.skillBonus, 1e-9);
        assertEquals(CombatMath.talentValue(0, "atk_t2", 3), state.ultimateBonus, 1e-9);
        assertEquals(CombatMath.talentValue(0, "atk_t3", 1), state.attackPercent, 1e-9);
        assertEquals(0, state.defensePercent, 1e-9);
        assertEquals(0, state.critBonus, 1e-9);
        assertEquals(0, state.guardReduction, 1e-9);
        assertEquals(0, state.cooldownReduction, 1e-9);
        assertEquals(8, state.pointsUsed, "跨职业的历史加点同样占用天赋点");
        assertEquals(3, state.ranks.size());

        NativeTalentService.TalentBonus bonus = service.bonus(USER);
        assertEquals(state.skillBonus, bonus.skillBonus(), 1e-9);
        assertEquals(state.ultimateBonus, bonus.ultimateBonus(), 1e-9);
        assertEquals(state.attackPercent, bonus.attackPercent(), 1e-9);

        // 切换职业后，state() 会刷新战斗用的加成缓存。
        career(1);
        NativeTalentState defense = service.state(USER);
        assertEquals(1, defense.career);
        assertEquals(CombatMath.talentValue(1, "def_t1", 2), defense.guardReduction, 1e-9);
        assertEquals(0, defense.skillBonus, 1e-9);
        assertEquals(CombatMath.talentValue(1, "def_t1", 2), service.bonus(USER).guardReduction(), 1e-9);
    }

    @Test
    void everyCareerAggregatesItsOwnConfiguredStats() {
        progress.ranks.put("agi_t1", 3);
        progress.ranks.put("agi_t2", 1);
        progress.ranks.put("agi_t3", 2);
        career(2);
        NativeTalentState state = service.state(USER);
        assertEquals(2, state.career);
        assertEquals(CombatMath.talentValue(2, "agi_t1", 3), state.cooldownReduction, 1e-9);
        assertEquals(CombatMath.talentValue(2, "agi_t2", 1), state.ultimateBonus, 1e-9);
        assertEquals(CombatMath.talentValue(2, "agi_t3", 2), state.critBonus, 1e-9);

        progress.ranks.clear();
        progress.ranks.put("def_t2", 2);
        progress.ranks.put("def_t3", 3);
        career(1);
        NativeTalentState defense = service.state(USER);
        assertEquals(CombatMath.talentValue(1, "def_t2", 2), defense.ultimateBonus, 1e-9);
        assertEquals(CombatMath.talentValue(1, "def_t3", 3), defense.defensePercent, 1e-9);
    }

    private void career(int index) {
        Person person = new Person();
        person.setId(USER);
        person.setProfession(index == 1 ? "DEFENSE" : index == 2 ? "AGILITY" : "ATTACK");
        when(people.getPersonById(USER)).thenReturn(person);
    }

    private static int rank(NativeTalentState state, String talentId) {
        return state.ranks.stream().filter(item -> talentId.equals(item.talentId))
                .mapToInt(item -> item.rank).findFirst().orElse(-1);
    }

    private static int maxRank(int career, String talentId) {
        for (TalentDef talent : GameplayConfig.talent.careers.get(career).talents)
            if (talent.id.equals(talentId)) return talent.maxRank;
        throw new IllegalArgumentException("测试配置缺少天赋 " + talentId);
    }
}
