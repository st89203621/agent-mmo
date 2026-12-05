package com.iohao.mmo.adventure.proto;

import com.baidu.bjf.remoting.protobuf.annotation.ProtobufClass;
import com.iohao.game.widget.light.protobuf.ProtoFileMerge;
import com.iohao.mmo.FileMerge;

@ProtobufClass
@ProtoFileMerge(fileName = FileMerge.fileName, filePackage = FileMerge.filePackage)
public class NativeDailyState {
    public boolean accepted;
    public String message;
    public int dayKey;
    public java.util.List<NativeDailyQuest> quests = new java.util.ArrayList<>();
}
