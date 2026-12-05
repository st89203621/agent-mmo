package com.iohao.mmo.adventure.proto;

import com.baidu.bjf.remoting.protobuf.annotation.ProtobufClass;
import com.iohao.game.widget.light.protobuf.ProtoFileMerge;
import com.iohao.mmo.FileMerge;

@ProtobufClass
@ProtoFileMerge(fileName = FileMerge.fileName, filePackage = FileMerge.filePackage)
public class NativeChapterNode {
    public int id;
    public String name;
    public String story;
    public String badge;
    public int state;
    public int requiredLevel;
    public int realm;
    public int memories;
    public int chests;
    public int rewardCoins;
    public int rewardEssence;
    public int rewardExperience;
    public int rewardEquipQuality;
}
