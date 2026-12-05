package com.iohao.mmo.adventure.proto;

import com.baidu.bjf.remoting.protobuf.annotation.ProtobufClass;
import com.iohao.game.widget.light.protobuf.ProtoFileMerge;
import com.iohao.mmo.FileMerge;

@ProtobufClass
@ProtoFileMerge(fileName = FileMerge.fileName, filePackage = FileMerge.filePackage)
public class NativeDailyQuest {
    public int kind;
    public String id;
    public String title;
    public String desc;
    public int target;
    public int progress;
    public boolean accepted;
    public boolean claimed;
    public int rewardCoins;
    public int rewardEssence;
    public int rewardExp;
}
