package com.iohao.mmo.adventure.entity;

import java.util.ArrayList;
import java.util.List;

/** 掉落装备规格：槽位/品质/等级/强化/词条。由 NativeLootService 按 loot.json 掷出，NativeAdventureRewards 落库。 */
public class NativeRewardEquipSpec {
    public String equipId;
    public int slot;
    public int quality;
    public int level;
    public int enhance;
    public List<String> affixes = new ArrayList<>();
}
