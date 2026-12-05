package com.iohao.mmo.adventure.entity;

import org.springframework.data.annotation.Id;
import org.springframework.data.mongodb.core.mapping.Document;

import java.util.ArrayList;
import java.util.List;

/** 生活玩法存档（钓鱼 / 采集 / 烹饪 / 成就）。鱼库存按稀有度分三档：普通 / 稀有 / 珍稀。 */
@Document("native_life_progress")
public class NativeLifeProgress {
    @Id
    public long userId;
    /** 固定 3 项，普通/稀有/珍稀 */
    public List<Integer> fishStockByRarity = new ArrayList<>(List.of(0, 0, 0));
    public int herbs;
    public int cookCount;
    /** 已录入鱼谱的鱼名 */
    public List<String> fishSpecies = new ArrayList<>();
    /** 累计钓得尾数（成就进度，不随消耗减少） */
    public int fishTotal;
    /** 累计采得株数 */
    public int herbTotal;
    /** 0 无 / 1 攻击 / 2 移速 / 3 回复 */
    public int foodBuff;
    /** 烹饪时的料理时长（秒）；剩余时间 = foodBuffRemaining - (now - buffUpdatedAt)/1000 */
    public double foodBuffRemaining;
    public long buffUpdatedAt;
    /** 位掩码，bit i = 第 i 个成就已领 */
    public int achievementClaimed;
    public long updatedAt;
}
