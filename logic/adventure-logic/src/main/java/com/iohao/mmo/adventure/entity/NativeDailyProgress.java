package com.iohao.mmo.adventure.entity;

import org.springframework.data.annotation.Id;
import org.springframework.data.mongodb.core.mapping.Document;

import java.util.ArrayList;
import java.util.List;

/**
 * 每日委托存档。dayKey = UTC 的 day-of-year（1..366），与客户端 DateTime.UtcNow.DayOfYear 对齐；
 * 跨天自动重置（acceptedMask / claimedMask / 基线全部清零）。
 */
@Document("native_daily_progress")
public class NativeDailyProgress {
    @Id
    public long userId;
    public int dayKey;
    /** 位掩码，bit i = 第 i 条委托已接下 */
    public int acceptedMask;
    /** 位掩码，bit i = 第 i 条委托已领取 */
    public int claimedMask;
    /** 接下委托时的累计基线：kind 0 = 累计钓鱼尾数，kind 2 = 累计采草株数 */
    public List<Integer> base = new ArrayList<>(List.of(0, 0, 0));
    /** 净化委托接下时的当日击杀基线：普通 / 精英 / 首领 */
    public List<Integer> purgeBase = new ArrayList<>(List.of(0, 0, 0));
    public long updatedAt;
}
