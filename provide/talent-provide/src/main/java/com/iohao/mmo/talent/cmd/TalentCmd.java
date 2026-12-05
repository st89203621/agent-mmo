package com.iohao.mmo.talent.cmd;

import com.iohao.game.action.skeleton.core.CmdInfo;
import com.iohao.mmo.common.provide.cmd.CmdModule;

/** 天赋模块命令（职业天赋树：加点 / 重置）。 */
public interface TalentCmd {
    int cmd = CmdModule.talentCmd;

    /** 天赋状态 */
    int talentState = 1;
    /** 学习（升级）一个天赋 */
    int learn = 2;
    /** 重置全部天赋（消耗灵魄） */
    int reset = 3;

    static CmdInfo of(int subCmd) {
        return CmdInfo.of(cmd, subCmd);
    }
}
