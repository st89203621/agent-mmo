package com.iohao.mmo.bag.service;

/** Internal trusted economy boundary used by server gameplay modules. */
public interface ServerEconomyService {
    EconomyGrantResult grant(long userId, EconomyGrant grant);
    boolean spendGold(long userId, int amount, String sourceId);
    /** 扣除指定材料；数量不足时返回 false 且不改动背包（原子条件更新）。 */
    boolean spendMaterial(long userId, String itemTypeId, int quantity, String sourceId);
    /** 读取指定材料的当前数量；没有该材料时返回 0。 */
    int materialQuantity(long userId, String itemTypeId);
}
