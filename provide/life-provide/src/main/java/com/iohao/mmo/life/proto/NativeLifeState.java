package com.iohao.mmo.life.proto;

import com.baidu.bjf.remoting.protobuf.annotation.ProtobufClass;
import com.iohao.game.widget.light.protobuf.ProtoFileMerge;
import com.iohao.mmo.FileMerge;

@ProtobufClass
@ProtoFileMerge(fileName = FileMerge.fileName, filePackage = FileMerge.filePackage)
public class NativeLifeState {
    public boolean accepted;
    public String message;
    public int realm;
    public int fishStock;
    /** 固定 3 项，普通/稀有/珍稀 */
    public java.util.List<Integer> fishStockByRarity = new java.util.ArrayList<>();
    public int herbs;
    public int cookCount;
    /** 已录入鱼谱的鱼名 */
    public java.util.List<String> fishSpecies = new java.util.ArrayList<>();
    /** 累计钓得尾数（成就进度，不随消耗减少） */
    public int fishTotal;
    /** 累计采得株数 */
    public int herbTotal;
    /** 0 无 / 1 攻击 / 2 移速 / 3 回复 */
    public int foodBuff;
    /** 秒 */
    public double foodBuffRemaining;
    /** 位掩码，bit i = 第 i 个成就已领 */
    public int achievementClaimed;
    public String lastFishName;
    public int lastFishRarity;
    public int coins;
    public int essence;
}
