package com.iohao.mmo.adventure.entity;

import org.springframework.data.annotation.Id;
import org.springframework.data.mongodb.core.mapping.Document;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.List;
import java.util.Map;

@Document("native_adventure_progress")
public class NativeAdventureProgress {
    @Id
    public long userId;
    public int realm;
    public int submap;
    public float x = -.65f;
    public float z;
    public float yaw;
    public int health;
    public boolean initialized;
    public long reviveAt;
    public long lastMoveSequence;
    public long lastActionSequence;
    public int memoryMask;
    public int bossMask;
    public int treasureMask;
    public boolean introComplete;
    public List<Integer> realmKills = new ArrayList<>(List.of(0, 0, 0, 0, 0, 0, 0));
    public Map<String, Long> cooldowns = new HashMap<>();
    public long rewardSequence;
    public List<NativeRewardGrant> pendingRewards = new ArrayList<>();
    public long updatedAt;
    public Map<String, NativeSubmapProgress> submaps = new HashMap<>();
    public int chapterClearedMask;
    public int ngLevel;
    /** 每日委托用：当日击杀统计的 dayKey（UTC day-of-year），跨天重置 */
    public int dailyKillDayKey;
    /** 每日委托用：当日普通怪击杀数（贡献封顶见 level.json 的 dailyKillCap） */
    public int dailyNormalKills;
    /** 每日委托用：当日精英击杀数（不设上限） */
    public int dailyEliteKills;
    /** 每日委托用：当日首领击杀数（不设上限） */
    public int dailyBossKills;
}
