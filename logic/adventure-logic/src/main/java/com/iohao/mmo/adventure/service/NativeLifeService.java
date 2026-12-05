package com.iohao.mmo.adventure.service;

import com.iohao.mmo.adventure.entity.NativeAdventureProgress;
import com.iohao.mmo.adventure.entity.NativeLifeProgress;
import com.iohao.mmo.adventure.entity.NativeRewardGrant;
import com.iohao.mmo.adventure.entity.NativeSubmapProgress;
import com.iohao.mmo.adventure.rules.GameplayConfig;
import com.iohao.mmo.adventure.rules.GameplayConfig.AchievementDef;
import com.iohao.mmo.adventure.rules.GameplayConfig.FishDef;
import com.iohao.mmo.adventure.rules.GameplayConfig.RecipeDef;
import com.iohao.mmo.adventure.rules.LootTable;
import com.iohao.mmo.bag.service.ServerEconomyService;
import com.iohao.mmo.life.proto.NativeLifeState;
import org.bson.Document;
import org.springframework.data.mongodb.core.MongoTemplate;
import org.springframework.data.mongodb.core.query.Criteria;
import org.springframework.data.mongodb.core.query.Query;
import org.springframework.stereotype.Service;

import java.util.ArrayList;
import java.util.LinkedHashSet;
import java.util.List;
import java.util.concurrent.ThreadLocalRandom;
import java.util.function.LongSupplier;

import static com.iohao.mmo.adventure.service.NativeAdventureCatalog.validRealm;

/**
 * 生活玩法（钓鱼 / 采集 / 烹饪 / 成就）：唯一真源是 config/gameplay/life.json（经 GameplayConfig / LootTable 读取）。
 * 服务端没有 tick，料理剩余时间按 buffUpdatedAt 与当前时间做惰性衰减。
 * 银两 / 灵魄的读写方式与 NativeTalentService / NativeAdventureService 保持一致：
 * 读灵魄走 economy.materialQuantity(material_003)，读银两走 player_currency.gold，发放走 NativeAdventureRewards 的语义化回执。
 */
@Service
public class NativeLifeService {

    /** 灵魄（成就奖励发放的材料）。 */
    public static final String ESSENCE_ITEM = "material_003";

    /** 单一稀有度鱼库存上限（与客户端一致）。 */
    static final int FISH_STOCK_CAP = 99;

    private final MongoTemplate mongo;
    private final ServerEconomyService economy;
    private final NativeAdventureRewards rewards;
    private final LongSupplier clock;

    @org.springframework.beans.factory.annotation.Autowired
    public NativeLifeService(MongoTemplate mongo, ServerEconomyService economy, NativeAdventureRewards rewards) {
        this(mongo, economy, rewards, System::currentTimeMillis);
    }

    NativeLifeService(MongoTemplate mongo, ServerEconomyService economy, NativeAdventureRewards rewards, LongSupplier clock) {
        this.mongo = mongo;
        this.economy = economy;
        this.rewards = rewards;
        this.clock = clock;
    }

    public synchronized NativeLifeState state(long userId) {
        if (userId <= 0) throw new IllegalArgumentException("请先登录");
        return build(userId, progress(userId), true, "", 0, "", 0);
    }

    public synchronized NativeLifeState fishReel(long userId, int realm) {
        if (userId <= 0) throw new IllegalArgumentException("请先登录");
        GameplayConfig.ensureLoaded();
        NativeLifeProgress progress = progress(userId);
        if (!validRealm(realm)) return build(userId, progress, false, "钓场不存在", realm, "", 0);
        int rarity = LootTable.rollFishRarity(false, ThreadLocalRandom.current().nextDouble());
        String name = fishName(realm, rarity);
        if (name == null) return build(userId, progress, false, "这片水域没有鱼", realm, "", 0);
        int slot = Math.max(0, Math.min(2, rarity));
        progress.fishStockByRarity.set(slot, Math.min(FISH_STOCK_CAP, progress.fishStockByRarity.get(slot) + 1));
        progress.fishTotal++;
        if (!progress.fishSpecies.contains(name)) progress.fishSpecies.add(name);
        progress.updatedAt = clock.getAsLong();
        mongo.save(progress);
        return build(userId, progress, true, "", realm, name, rarity);
    }

    public synchronized NativeLifeState gather(long userId, int realm) {
        if (userId <= 0) throw new IllegalArgumentException("请先登录");
        GameplayConfig.ensureLoaded();
        NativeLifeProgress progress = progress(userId);
        progress.herbs++;
        progress.herbTotal++;
        progress.updatedAt = clock.getAsLong();
        mongo.save(progress);
        return build(userId, progress, true, "", realm, "", 0);
    }

    public synchronized NativeLifeState cook(long userId, String recipeId) {
        if (userId <= 0) throw new IllegalArgumentException("请先登录");
        GameplayConfig.ensureLoaded();
        NativeLifeProgress progress = progress(userId);
        RecipeDef recipe = findRecipe(recipeId);
        if (recipe == null) return build(userId, progress, false, "没有这道料理", 0, "", 0);
        if (stock(progress) < recipe.fishCost) return build(userId, progress, false, "鲜鱼不足", 0, "", 0);
        if (progress.herbs < recipe.herbCost) return build(userId, progress, false, "灵草不足", 0, "", 0);
        // 扣鱼顺序与客户端一致：先扣普通(rarity 0) 再稀有(1) 再珍稀(2)。
        int need = recipe.fishCost;
        for (int rarity = 0; rarity < progress.fishStockByRarity.size() && need > 0; rarity++) {
            int have = progress.fishStockByRarity.get(rarity);
            int take = Math.min(have, need);
            progress.fishStockByRarity.set(rarity, have - take);
            need -= take;
        }
        progress.herbs -= recipe.herbCost;
        progress.cookCount++;
        progress.foodBuff = recipe.buffType;
        progress.foodBuffRemaining = recipe.buffSeconds;
        progress.buffUpdatedAt = clock.getAsLong();
        progress.updatedAt = progress.buffUpdatedAt;
        mongo.save(progress);
        return build(userId, progress, true, "", 0, "", 0);
    }

    public synchronized NativeLifeState claimAchievement(long userId, int index) {
        if (userId <= 0) throw new IllegalArgumentException("请先登录");
        GameplayConfig.ensureLoaded();
        NativeLifeProgress progress = progress(userId);
        List<AchievementDef> achievements = GameplayConfig.life.achievements;
        if (achievements == null || index < 0 || index >= achievements.size())
            return build(userId, progress, false, "成就不存在", 0, "", 0);
        AchievementDef achievement = achievements.get(index);
        if ((progress.achievementClaimed & (1 << index)) != 0)
            return build(userId, progress, false, "已领取", 0, "", 0);
        String rejection = rejection(userId, progress, achievement);
        if (rejection != null) return build(userId, progress, false, rejection, 0, "", 0);

        // 先入账再置位：入账走语义化回执，重放不会重复发放；入账失败时成就保持未领取，客户端可以重试。
        NativeRewardGrant grant = new NativeRewardGrant();
        grant.gold = LootTable.achievementReward(achievement.id, false);
        grant.essence = LootTable.achievementReward(achievement.id, true);
        grant.sourceKey = "life:achievement:" + userId + ":" + achievement.id;
        rewards.applyExternal(userId, grant);

        progress.achievementClaimed |= 1 << index;
        progress.updatedAt = clock.getAsLong();
        mongo.save(progress);
        return build(userId, progress, true, "", 0, "", 0);
    }

    /** 完成判定与客户端一致；返回 null 表示已达成，否则返回拒绝原因。 */
    private String rejection(long userId, NativeLifeProgress progress, AchievementDef achievement) {
        return switch (achievement.id) {
            case "first_fish" -> progress.fishTotal >= 1 ? null : "尚未达成";
            case "fish_dex3" -> new LinkedHashSet<>(progress.fishSpecies).size() >= 3 ? null : "尚未达成";
            case "fish_10" -> progress.fishTotal >= 10 ? null : "尚未达成";
            case "herb_10" -> progress.herbTotal >= 10 ? null : "尚未达成";
            case "cook_3" -> progress.cookCount >= 3 ? null : "尚未达成";
            case "boss_1" -> {
                NativeAdventureProgress adventure = mongo.findById(userId, NativeAdventureProgress.class);
                if (adventure == null) yield "尚未击败守护者";
                yield bossDefeated(adventure) ? null : "尚未达成";
            }
            default -> "尚未达成";
        };
    }

    /** 至少击败过一位大区守护者：主世界看 bossMask，子地图看各子图的 bossDefeated。 */
    private static boolean bossDefeated(NativeAdventureProgress adventure) {
        if (adventure.bossMask != 0) return true;
        if (adventure.submaps == null) return false;
        for (NativeSubmapProgress submap : adventure.submaps.values())
            if (submap != null && submap.bossDefeated) return true;
        return false;
    }

    private NativeLifeState build(long userId, NativeLifeProgress progress, boolean accepted, String message,
                                  int realm, String lastFishName, int lastFishRarity) {
        double remaining = remaining(progress);
        NativeLifeState state = new NativeLifeState();
        state.accepted = accepted;
        state.message = message;
        state.realm = realm;
        state.fishStockByRarity.addAll(progress.fishStockByRarity);
        state.fishStock = stock(progress);
        state.herbs = progress.herbs;
        state.cookCount = progress.cookCount;
        state.fishSpecies.addAll(progress.fishSpecies);
        state.fishTotal = progress.fishTotal;
        state.herbTotal = progress.herbTotal;
        state.foodBuff = progress.foodBuff;
        state.foodBuffRemaining = remaining;
        state.achievementClaimed = progress.achievementClaimed;
        state.lastFishName = lastFishName == null ? "" : lastFishName;
        state.lastFishRarity = lastFishRarity;
        state.coins = coins(userId);
        state.essence = essence(userId);
        return state;
    }

    /** 惰性衰减：服务端没有 tick，剩余时间 = 烹饪时的时长 - (now - buffUpdatedAt)。过期时清空料理增益并落库。 */
    private double remaining(NativeLifeProgress progress) {
        if (progress.foodBuff <= 0) return 0;
        double left = progress.foodBuffRemaining - Math.max(0, clock.getAsLong() - progress.buffUpdatedAt) / 1000d;
        if (left > 0) return left;
        progress.foodBuff = 0;
        progress.foodBuffRemaining = 0;
        progress.buffUpdatedAt = 0;
        progress.updatedAt = clock.getAsLong();
        mongo.save(progress);
        return 0;
    }

    private static int stock(NativeLifeProgress progress) {
        int total = 0;
        for (Integer value : progress.fishStockByRarity) total += value == null ? 0 : Math.max(0, value);
        return total;
    }

    private static String fishName(int realm, int rarity) {
        for (FishDef fish : GameplayConfig.life.fish)
            if (fish.realm == realm && fish.rarity == rarity) return fish.name;
        return null;
    }

    private static RecipeDef findRecipe(String recipeId) {
        if (recipeId == null || recipeId.isBlank()) return null;
        for (RecipeDef recipe : GameplayConfig.life.recipes)
            if (recipeId.equals(recipe.id)) return recipe;
        return null;
    }

    private int essence(long userId) {
        return Math.max(0, economy.materialQuantity(userId, ESSENCE_ITEM));
    }

    /** 银两读法与 BagService 的入账口径一致：player_currency.gold。 */
    private int coins(long userId) {
        Document currency = mongo.findOne(Query.query(Criteria.where("userId").is(userId)), Document.class, "player_currency");
        if (currency == null) return 0;
        Object gold = currency.get("gold");
        return gold instanceof Number number ? Math.max(0, number.intValue()) : 0;
    }

    private NativeLifeProgress progress(long userId) {
        NativeLifeProgress progress = mongo.findById(userId, NativeLifeProgress.class);
        if (progress == null) { progress = new NativeLifeProgress(); progress.userId = userId; }
        if (progress.fishStockByRarity == null || progress.fishStockByRarity.size() != 3)
            progress.fishStockByRarity = new ArrayList<>(List.of(0, 0, 0));
        if (progress.fishSpecies == null) progress.fishSpecies = new ArrayList<>();
        return progress;
    }
}
