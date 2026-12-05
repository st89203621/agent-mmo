package com.iohao.mmo.talent.proto;

import com.baidu.bjf.remoting.protobuf.annotation.ProtobufClass;
import com.iohao.game.widget.light.protobuf.ProtoFileMerge;
import com.iohao.mmo.FileMerge;

@ProtobufClass
@ProtoFileMerge(fileName = FileMerge.fileName, filePackage = FileMerge.filePackage)
public class NativeTalentState {
    public boolean accepted;
    public String message;
    public int career;
    public int pointsTotal;
    public int pointsUsed;
    public int pointsRemaining;
    public int resetEssenceCost;
    public int essence;
    public double attackPercent;
    public double defensePercent;
    public double critBonus;
    public double skillBonus;
    public double ultimateBonus;
    public double guardReduction;
    public double cooldownReduction;
    public java.util.List<NativeTalentRank> ranks = new java.util.ArrayList<>();
}
