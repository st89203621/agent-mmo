package com.iohao.mmo.adventure.entity;

import org.springframework.data.annotation.Id;
import org.springframework.data.mongodb.core.mapping.Document;

import java.util.HashMap;
import java.util.Map;

/** 天赋加点存档：key = talentId，value = 已投入阶数（跨职业保留，重置时清空）。 */
@Document("native_talent_progress")
public class NativeTalentProgress {
    @Id
    public long userId;
    public Map<String, Integer> ranks = new HashMap<>();
    public long updatedAt;
}
