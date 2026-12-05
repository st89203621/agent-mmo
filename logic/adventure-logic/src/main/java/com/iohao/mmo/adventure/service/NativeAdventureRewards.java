package com.iohao.mmo.adventure.service;

import com.iohao.mmo.adventure.entity.NativeAdventureProgress;
import com.iohao.mmo.adventure.entity.NativeRewardEquipSpec;
import com.iohao.mmo.adventure.entity.NativeRewardGrant;
import com.iohao.mmo.adventure.proto.NativeRewardEquip;
import com.iohao.mmo.adventure.proto.NativeRewardItem;
import com.iohao.mmo.adventure.proto.NativeRewardMessage;
import com.iohao.mmo.adventure.rules.GameplayConfig;
import com.iohao.mmo.adventure.rules.LootTable;
import com.iohao.mmo.bag.service.EconomyGrant;
import com.iohao.mmo.bag.service.ServerEconomyService;
import com.iohao.mmo.equip.entity.ElseEquipProperty;
import com.iohao.mmo.equip.entity.Equip;
import com.iohao.mmo.equip.entity.FixedEquipProperty;
import com.iohao.mmo.level.entity.Level;
import com.iohao.mmo.level.service.LevelService;
import lombok.RequiredArgsConstructor;
import org.bson.Document;
import org.springframework.data.mongodb.core.MongoTemplate;
import org.springframework.data.mongodb.core.query.Criteria;
import org.springframework.data.mongodb.core.query.Query;
import org.springframework.data.mongodb.core.query.Update;
import org.springframework.stereotype.Service;

import java.util.ArrayList;
import java.util.List;

@Service
@RequiredArgsConstructor
public class NativeAdventureRewards {
    private static final String RECEIPT = "nativeAdventureRewardSequence";
    private static final String RECEIPTS = "native_reward_receipt";
    private final MongoTemplate mongo;
    private final ServerEconomyService economy;
    private final LevelService levels;

    // The ordered outbox is saved with journey progress before any economic mutation.
    public List<NativeRewardMessage> drain(NativeAdventureProgress progress) {
        List<NativeRewardMessage> result = new ArrayList<>();
        while (!progress.pendingRewards.isEmpty()) {
            NativeRewardGrant reward = progress.pendingRewards.getFirst();
            apply(progress.userId, reward);
            result.add(message(progress.userId, reward));
            progress.pendingRewards.removeFirst();
            mongo.save(progress);
        }
        return result;
    }

    void apply(long userId, NativeRewardGrant reward) {
        String key = reward.sourceKey;
        if (key == null || key.isBlank()) { grant(userId, reward); return; }
        // 语义化幂等：回执已存在说明该事件发放过，跳过全部经济/装备/经验发放。
        Query receipt = Query.query(Criteria.where("_id").is(userId + ":" + key));
        if (mongo.exists(receipt, RECEIPTS)) return;
        grant(userId, reward);
        mongo.upsert(receipt, new Update().setOnInsert("userId", userId).setOnInsert("sourceKey", key)
                .setOnInsert("sequence", reward.sequence).setOnInsert("createdAt", System.currentTimeMillis()), RECEIPTS);
    }

    /**
     * 生活玩法 / 每日委托等外部奖励的入账入口：与 {@link #apply} 共用同一份语义化回执（native_reward_receipt）
     * 与同一条经济入账路径（economy.grant + Level 经验），但经验不写探险的顺序水位
     * （nativeAdventureRewardSequence），避免外部奖励的序号干扰探险奖励的顺序回执。
     */
    void applyExternal(long userId, NativeRewardGrant reward) {
        String key = reward.sourceKey;
        if (key == null || key.isBlank()) throw new IllegalArgumentException("外部奖励必须带语义化 sourceKey");
        Query receipt = Query.query(Criteria.where("_id").is(userId + ":" + key));
        if (mongo.exists(receipt, RECEIPTS)) return;
        grantExternal(userId, reward);
        mongo.upsert(receipt, new Update().setOnInsert("userId", userId).setOnInsert("sourceKey", key)
                .setOnInsert("sequence", reward.sequence).setOnInsert("createdAt", System.currentTimeMillis()), RECEIPTS);
    }

    private void grantExternal(long userId, NativeRewardGrant reward) {
        java.util.Map<String, Integer> items = new java.util.HashMap<>();
        if (reward.essence > 0) items.put("material_003", reward.essence);
        economy.grant(userId, new EconomyGrant(sourceId(userId, reward), reward.gold, 0, items));
        levels.ofLevel(userId);
        if (reward.experience > 0) {
            mongo.updateFirst(Query.query(Criteria.where("_id").is(userId)),
                    new Update().inc("exp", reward.experience), Level.class);
            levels.addExpWithAutoLevelUp(userId, 0);
        }
    }

    private void grant(long userId, NativeRewardGrant reward) {
        List<NativeRewardEquipSpec> equips = specs(reward);
        for (int index = 0; index < equips.size(); index++) grantEquip(userId, reward, equips.get(index), index);
        java.util.Map<String,Integer> items = new java.util.HashMap<>();
        if (reward.ore > 0) items.put("material_002", reward.ore);
        if (reward.essence > 0) items.put("material_003", reward.essence);
        if (reward.goldenBeans > 0) items.put("golden_bean", reward.goldenBeans);
        for (int index = 0; index < equips.size(); index++) items.put(equipId(userId, reward, index), 1);
        economy.grant(userId, new EconomyGrant(sourceId(userId, reward), reward.gold, 0, items));
        levels.ofLevel(userId);
        mongo.updateFirst(receiptQuery("_id", userId, reward.sequence),
                new Update().inc("exp", reward.experience).set(RECEIPT, reward.sequence), Level.class);
        levels.addExpWithAutoLevelUp(userId, 0);
    }

    private static Query receiptQuery(String key, long userId, long sequence) {
        return Query.query(new Criteria().andOperator(Criteria.where(key).is(userId),
                new Criteria().orOperator(Criteria.where(RECEIPT).exists(false), Criteria.where(RECEIPT).lt(sequence))));
    }

    private void grantEquip(long userId, NativeRewardGrant reward, NativeRewardEquipSpec spec, int index) {
        GameplayConfig.ensureLoaded();
        int slot = clamp(spec.slot, 0, GameplayConfig.equipment.slots.size() - 1);
        int tier = clamp(spec.quality, 1, GameplayConfig.equipment.qualities.size());
        int enhance = clamp(spec.enhance, 0, GameplayConfig.equipment.enhanceMaxLevel);
        int level = Math.max(1, spec.level);
        FixedEquipProperty fixed = FixedEquipProperty.builder()
                .physicsAttack(LootTable.equipStatValue(slot, 0, tier, enhance))
                .hp(LootTable.equipStatValue(slot, 1, tier, enhance))
                .physicsDefense(LootTable.equipStatValue(slot, 2, tier, enhance)).build();
        Equip equip = Equip.builder().id(equipId(userId, reward, index)).userId(userId)
                .itemTypeId(equipType(slot)).position(slot).level(level)
                .grade(1).quality(tier).attrTotal(20 + level * 4).undistributedAttr(20 + level * 4)
                .totalAttrMin(20 + level * 4).totalAttrMax(40 + level * 6)
                .fixedEquipProperty(fixed).fixedEquipPropertyMin(fixed).fixedEquipPropertyMax(fixed)
                .elseEquipProperty(affixProperty(spec)).build();
        Document doc = new Document();
        mongo.getConverter().write(equip, doc);
        Update insert = new Update();
        doc.forEach((key, value) -> { if (!"_id".equals(key)) insert.setOnInsert(key, value); });
        mongo.upsert(Query.query(Criteria.where("_id").is(equip.getId())), insert, Equip.class);
    }

    /** 词条落到 Equip 的可分配属性上；会心/寻宝/渔获/采撷在 Equip 实体上没有对应字段，暂不入库。 */
    private static ElseEquipProperty affixProperty(NativeRewardEquipSpec spec) {
        ElseEquipProperty property = ElseEquipProperty.resetElseEquipProperty();
        if (spec.affixes == null) return property;
        for (String affixId : spec.affixes) {
            int value = (int) Math.floor(LootTable.affixValue(affixId) + .5);
            String stat = affixStat(affixId);
            if ("attack".equals(stat)) property.setPower(property.getPower() + value);
            else if ("health".equals(stat)) property.setConstitution(property.getConstitution() + value);
            else if ("defense".equals(stat)) property.setEndurance(property.getEndurance() + value);
        }
        return property;
    }

    private static String affixStat(String affixId) {
        GameplayConfig.ensureLoaded();
        for (var affix : GameplayConfig.equipment.affixes) if (affix.id.equals(affixId)) return affix.stat;
        return "";
    }

    /** 装备库目前只有武器与衣甲两类 itemTypeId，饰品/灵饰沿用现有 id（见报告）。 */
    private static String equipType(int slot) { return slot == 1 ? "armor_005" : "weapon_006"; }

    private static String equipName(int slot, int tier) {
        GameplayConfig.ensureLoaded();
        var slots = GameplayConfig.equipment.slots;
        var qualities = GameplayConfig.equipment.qualities;
        return qualities.get(clamp(tier, 1, qualities.size()) - 1).name + slots.get(clamp(slot, 0, slots.size() - 1)).name;
    }

    private static int clamp(int value, int min, int max) { return value < min ? min : (value > max ? max : value); }

    /** 旧存档里的 grant 只有 equipment* 字段，这里补一份规格以兼容。 */
    private static List<NativeRewardEquipSpec> specs(NativeRewardGrant reward) {
        if (reward.equips != null && !reward.equips.isEmpty()) return reward.equips;
        if (!reward.equipment) return List.of();
        NativeRewardEquipSpec legacy = new NativeRewardEquipSpec();
        legacy.slot = reward.equipmentSlot; legacy.quality = reward.equipmentQuality;
        legacy.level = reward.equipmentLevel; legacy.enhance = 0;
        return List.of(legacy);
    }

    /** sourceKey 决定装备 id：同一事件重放得到同一个 id，不同事件不撞 id。 */
    static String equipId(long userId, NativeRewardGrant reward, int index) {
        String key = reward.sourceKey;
        String base = key == null || key.isBlank() ? Long.toString(reward.sequence) : stableKey(key);
        return "native_drop_" + userId + "_" + base + (index > 0 ? "_" + index : "");
    }

    static String equipId(long userId, NativeRewardGrant reward) { return equipId(userId, reward, 0); }

    private static String sourceId(long userId, NativeRewardGrant reward) {
        String key = reward.sourceKey;
        return "native-adventure:" + userId + ":" + (key == null || key.isBlank() ? Long.toString(reward.sequence) : stableKey(key));
    }

    /** 物品 id 与装备 _id 只接受 [a-zA-Z0-9_-]，超长或含其它字符时截断并追加稳定哈希。 */
    static String stableKey(String sourceKey) {
        String clean = sourceKey.replaceAll("[^a-zA-Z0-9_-]", "_");
        if (clean.equals(sourceKey) && clean.length() <= 32) return clean;
        String head = clean.length() > 24 ? clean.substring(0, 24) : clean;
        return head + "_" + Integer.toHexString(sourceKey.hashCode());
    }

    static NativeRewardMessage message(long userId, NativeRewardGrant reward) {
        NativeRewardMessage message = new NativeRewardMessage();
        String key = reward.sourceKey;
        message.id = "native_" + userId + "_" + (key == null || key.isBlank() ? Long.toString(reward.sequence) : key);
        message.gold = reward.gold;
        message.experience = reward.experience;
        addItem(message, "material_002", "精炼矿石", reward.ore, false);
        addItem(message, "material_003", "灵魂碎片", reward.essence, true);
        addItem(message, "golden_bean", "金豆子", reward.goldenBeans, true);
        List<NativeRewardEquipSpec> equips = specs(reward);
        for (int index = 0; index < equips.size(); index++) {
            NativeRewardEquipSpec spec = equips.get(index);
            String id = equipId(userId, reward, index);
            if (index == 0) message.equipmentId = id;
            NativeRewardEquip equip = new NativeRewardEquip();
            equip.equipId = id; equip.slot = spec.slot; equip.quality = spec.quality;
            equip.level = spec.level; equip.name = equipName(spec.slot, spec.quality);
            message.equips.add(equip);
            addItem(message, equipType(spec.slot), equip.name, 1, spec.quality > 1);
        }
        return message;
    }

    private static void addItem(NativeRewardMessage reward, String type, String name, int quantity, boolean important) {
        if (quantity <= 0) return;
        NativeRewardItem item = new NativeRewardItem();
        item.itemTypeId = type; item.name = name; item.quantity = quantity; item.important = important;
        reward.items.add(item);
    }
}
