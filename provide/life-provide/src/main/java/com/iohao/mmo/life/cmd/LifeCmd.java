package com.iohao.mmo.life.cmd;

import com.iohao.game.action.skeleton.core.CmdInfo;
import com.iohao.mmo.common.provide.cmd.CmdModule;

/** 生活模块命令（钓鱼 / 采集 / 烹饪 / 成就），服务端权威结算。 */
public interface LifeCmd {
    int cmd = CmdModule.lifeCmd;

    /** 生活状态 */
    int lifeState = 1;
    /** 收竿（钓起一尾鱼） */
    int fishReel = 2;
    /** 采集灵草 */
    int gather = 3;
    /** 烹饪料理 */
    int cook = 4;
    /** 领取生活成就 */
    int claimAchievement = 5;

    static CmdInfo of(int subCmd) {
        return CmdInfo.of(cmd, subCmd);
    }
}
