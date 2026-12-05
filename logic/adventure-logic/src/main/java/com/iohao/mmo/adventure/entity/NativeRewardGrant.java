package com.iohao.mmo.adventure.entity;

public class NativeRewardGrant {
    public long sequence;
    public int gold;
    public int experience;
    public int ore;
    public int essence;
    public int goldenBeans;
    public boolean equipment;
    public int equipmentLevel;
    public int equipmentQuality;
    public int equipmentSlot;
    /** 语义化幂等键（空则退回按 sequence 幂等），回执落在 native_reward_receipt。 */
    public String sourceKey;
    public java.util.List<NativeRewardEquipSpec> equips = new java.util.ArrayList<>();
}
