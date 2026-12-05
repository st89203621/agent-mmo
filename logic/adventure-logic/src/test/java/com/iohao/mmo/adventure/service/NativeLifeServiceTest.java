package com.iohao.mmo.adventure.service;

import com.iohao.mmo.adventure.entity.NativeAdventureProgress;
import com.iohao.mmo.adventure.entity.NativeLifeProgress;
import com.iohao.mmo.adventure.entity.NativeRewardGrant;
import com.iohao.mmo.adventure.entity.NativeSubmapProgress;
import com.iohao.mmo.adventure.rules.GameplayConfig;
import com.iohao.mmo.adventure.rules.GameplayConfig.FishDef;
import com.iohao.mmo.adventure.rules.GameplayConfig.RecipeDef;
import com.iohao.mmo.adventure.rules.LootTable;
import com.iohao.mmo.bag.service.ServerEconomyService;
import com.iohao.mmo.life.proto.NativeLifeState;
import org.bson.Document;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;
import org.mockito.ArgumentCaptor;
import org.springframework.data.mongodb.core.MongoTemplate;
import org.springframework.data.mongodb.core.query.Query;

import java.util.ArrayList;
import java.util.HashSet;
import java.util.List;
import java.util.Set;
import java.util.concurrent.atomic.AtomicLong;

import static org.junit.jupiter.api.Assertions.*;
import static org.mockito.ArgumentMatchers.*;
import static org.mockito.Mockito.*;

class NativeLifeServiceTest {

    private static final long USER = 7L;

    private MongoTemplate mongo;
    private ServerEconomyService economy;
    private NativeAdventureRewards rewards;
    private NativeLifeProgress progress;
    private NativeAdventureProgress adventure;
    private NativeLifeService service;
    private AtomicLong now;

    @BeforeEach
    void setup() {
        GameplayConfig.ensureLoaded();
        mongo = mock(MongoTemplate.class);
        economy = mock(ServerEconomyService.class);
        rewards = mock(NativeAdventureRewards.class);
        now = new AtomicLong(1_000_000L);

        progress = new NativeLifeProgress();
        progress.userId = USER;
        adventure = new NativeAdventureProgress();
        adventure.userId = USER;

        when(mongo.findById(eq(USER), eq(NativeLifeProgress.class))).thenReturn(progress);
        when(mongo.findById(eq(USER), eq(NativeAdventureProgress.class))).thenReturn(adventure);
        when(mongo.save(any())).thenAnswer(call -> call.getArgument(0));
        Document currency = new Document("userId", USER).append("gold", 1234);
        when(mongo.findOne(any(Query.class), eq(Document.class), eq("player_currency"))).thenReturn(currency);
        when(economy.materialQuantity(USER, NativeLifeService.ESSENCE_ITEM)).thenReturn(9);

        service = new NativeLifeService(mongo, economy, rewards, now::get);
    }

    @Test
    void freshStateIsEmptyAndCarriesCoinsAndEssence() {
        NativeLifeState state = service.state(USER);
        assertTrue(state.accepted);
        assertEquals("", state.message);
        assertEquals(List.of(0, 0, 0), state.fishStockByRarity);
        assertEquals(0, state.fishStock);
        assertEquals(0, state.herbs);
        assertEquals(0, state.fishTotal);
        assertEquals(0, state.foodBuff);
        assertEquals(1234, state.coins);
        assertEquals(9, state.essence);
    }

    @Test
    void fishReelAddsStockByRarityAndKeepsTheFishDexDeduplicated() {
        int[] expected = new int[3];
        Set<String> seen = new HashSet<>();
        for (int i = 1; i <= 40; i++) {
            NativeLifeState state = service.fishReel(USER, 0);
            assertTrue(state.accepted);
            int rarity = state.lastFishRarity;
            expected[rarity]++;
            assertEquals(fishName(0, rarity), state.lastFishName, "鱼名必须来自 life.json 的 realm+rarity 匹配项");
            assertEquals(i, state.fishTotal);
            assertEquals(i, state.fishStock);
            assertEquals(expected[rarity], state.fishStockByRarity.get(rarity));
            assertTrue(state.fishSpecies.contains(state.lastFishName));
            seen.add(state.lastFishName);
            assertEquals(seen.size(), state.fishSpecies.size(), "鱼谱不能重复录入");
            assertEquals(seen.size(), new HashSet<>(state.fishSpecies).size());
        }
        assertEquals(40, progress.fishTotal);
        verify(mongo, atLeastOnce()).save(any());
    }

    @Test
    void fishStockIsCappedPerRarityAndUnknownRealmIsRejected() {
        progress.fishStockByRarity.set(1, NativeLifeService.FISH_STOCK_CAP);
        for (int i = 0; i < 200; i++) service.fishReel(USER, 0);
        assertEquals(NativeLifeService.FISH_STOCK_CAP, progress.fishStockByRarity.get(1));

        NativeLifeProgress untouched = new NativeLifeProgress();
        untouched.userId = USER;
        when(mongo.findById(eq(USER), eq(NativeLifeProgress.class))).thenReturn(untouched);
        NativeLifeState rejected = service.fishReel(USER, 7);
        assertFalse(rejected.accepted);
        assertEquals("钓场不存在", rejected.message);
        assertEquals(0, untouched.fishTotal);
        assertEquals(List.of(0, 0, 0), untouched.fishStockByRarity);
    }

    @Test
    void gatheringCountsBothTheStockAndTheLifetimeTotal() {
        NativeLifeState state = service.gather(USER, 2);
        assertTrue(state.accepted);
        assertEquals(1, state.herbs);
        assertEquals(1, state.herbTotal);
        assertEquals(2, state.realm);
        service.gather(USER, 2);
        assertEquals(2, progress.herbs);
        assertEquals(2, progress.herbTotal);
    }

    @Test
    void cookingIsRejectedWithoutTouchingAnyMaterial() {
        NativeLifeState noFish = service.cook(USER, "soup");
        assertFalse(noFish.accepted);
        assertEquals("鲜鱼不足", noFish.message);
        assertEquals(0, progress.cookCount);

        progress.fishStockByRarity = new ArrayList<>(List.of(2, 0, 0));
        NativeLifeState noHerb = service.cook(USER, "soup");
        assertFalse(noHerb.accepted);
        assertEquals("灵草不足", noHerb.message);
        assertEquals(List.of(2, 0, 0), progress.fishStockByRarity);
        assertEquals(0, progress.herbs);
        assertEquals(0, progress.cookCount);

        NativeLifeState unknown = service.cook(USER, "no_such_recipe");
        assertFalse(unknown.accepted);
        assertEquals("没有这道料理", unknown.message);
        assertFalse(service.cook(USER, null).accepted);
        verify(mongo, never()).save(any());
    }

    @Test
    void cookingSpendsCommonFishFirstAndStartsTheFoodBuff() {
        RecipeDef soup = recipe("soup");
        progress.fishStockByRarity = new ArrayList<>(List.of(1, 2, 3));
        progress.herbs = 5;

        NativeLifeState state = service.cook(USER, "soup");
        assertTrue(state.accepted);
        assertEquals(List.of(0, 1, 3), state.fishStockByRarity, "先扣普通再扣稀有再扣珍稀");
        assertEquals(4, state.fishStock);
        assertEquals(5 - soup.herbCost, state.herbs);
        assertEquals(1, state.cookCount);
        assertEquals(soup.buffType, state.foodBuff);
        assertEquals(soup.buffSeconds, state.foodBuffRemaining, 1e-6);
    }

    @Test
    void foodBuffDecaysLazilyAndClearsWhenItExpires() {
        RecipeDef cake = recipe("cake");
        progress.herbs = cake.herbCost;
        assertTrue(service.cook(USER, "cake").accepted);
        assertEquals(cake.buffType, progress.foodBuff);

        now.addAndGet(100_000L);
        NativeLifeState running = service.state(USER);
        assertEquals(cake.buffType, running.foodBuff);
        assertEquals(cake.buffSeconds - 100, running.foodBuffRemaining, 1e-6);

        now.addAndGet(1_000_000L);
        NativeLifeState expired = service.state(USER);
        assertEquals(0, expired.foodBuff);
        assertEquals(0, expired.foodBuffRemaining, 1e-9);
        assertEquals(0, progress.foodBuff);
    }

    @Test
    void achievementIsRejectedUntilReachedAndCannotBeClaimedTwice() {
        NativeLifeState early = service.claimAchievement(USER, 0);
        assertFalse(early.accepted);
        assertEquals("尚未达成", early.message);
        assertEquals(0, progress.achievementClaimed);
        verify(rewards, never()).applyExternal(anyLong(), any());

        assertEquals("成就不存在", service.claimAchievement(USER, 99).message);
        assertEquals("成就不存在", service.claimAchievement(USER, -1).message);

        progress.fishTotal = 1;
        NativeLifeState claimed = service.claimAchievement(USER, 0);
        assertTrue(claimed.accepted);
        assertEquals(1, claimed.achievementClaimed);
        assertEquals(1, progress.achievementClaimed);

        ArgumentCaptor<NativeRewardGrant> grant = ArgumentCaptor.forClass(NativeRewardGrant.class);
        verify(rewards).applyExternal(eq(USER), grant.capture());
        assertEquals("life:achievement:" + USER + ":first_fish", grant.getValue().sourceKey);
        assertEquals(LootTable.achievementReward("first_fish", false), grant.getValue().gold);
        assertEquals(LootTable.achievementReward("first_fish", true), grant.getValue().essence);
        assertEquals(0, grant.getValue().experience);

        NativeLifeState again = service.claimAchievement(USER, 0);
        assertFalse(again.accepted);
        assertEquals("已领取", again.message);
        verify(rewards, times(1)).applyExternal(anyLong(), any());
    }

    @Test
    void everyAchievementUsesItsOwnCompletionRule() {
        progress.fishTotal = 10;
        progress.herbTotal = 10;
        progress.cookCount = 3;
        progress.fishSpecies = new ArrayList<>(List.of("樱川鲫", "花瓣鱼", "映月鲤"));
        for (int index = 0; index < 5; index++) {
            NativeLifeState state = service.claimAchievement(USER, index);
            assertTrue(state.accepted, "成就 " + index + " 应可领取");
        }
        assertEquals(0b11111, progress.achievementClaimed);

        progress.fishSpecies = new ArrayList<>(List.of("樱川鲫", "花瓣鱼"));
        progress.achievementClaimed = 0;
        assertEquals("尚未达成", service.claimAchievement(USER, 1).message);
    }

    @Test
    void guardianAchievementNeedsADefeatedRealmGuardian() {
        when(mongo.findById(eq(USER), eq(NativeAdventureProgress.class))).thenReturn(null);
        assertEquals("尚未击败守护者", service.claimAchievement(USER, 5).message);

        when(mongo.findById(eq(USER), eq(NativeAdventureProgress.class))).thenReturn(adventure);
        assertEquals("尚未达成", service.claimAchievement(USER, 5).message);

        adventure.bossMask = 1 << 2;
        assertTrue(service.claimAchievement(USER, 5).accepted);
        assertEquals(1 << 5, progress.achievementClaimed);

        // 子地图里击败的守护者同样计入。
        NativeLifeProgress fresh = new NativeLifeProgress();
        fresh.userId = USER;
        NativeAdventureProgress submapOnly = new NativeAdventureProgress();
        submapOnly.userId = USER;
        NativeSubmapProgress submap = new NativeSubmapProgress();
        submap.bossDefeated = true;
        submapOnly.submaps.put("0_1", submap);
        when(mongo.findById(eq(USER), eq(NativeLifeProgress.class))).thenReturn(fresh);
        when(mongo.findById(eq(USER), eq(NativeAdventureProgress.class))).thenReturn(submapOnly);
        assertTrue(service.claimAchievement(USER, 5).accepted);
    }

    private static String fishName(int realm, int rarity) {
        for (FishDef fish : GameplayConfig.life.fish)
            if (fish.realm == realm && fish.rarity == rarity) return fish.name;
        throw new IllegalArgumentException("测试配置缺少鱼 " + realm + "/" + rarity);
    }

    private static RecipeDef recipe(String id) {
        for (RecipeDef recipe : GameplayConfig.life.recipes) if (recipe.id.equals(id)) return recipe;
        throw new IllegalArgumentException("测试配置缺少料理 " + id);
    }
}
