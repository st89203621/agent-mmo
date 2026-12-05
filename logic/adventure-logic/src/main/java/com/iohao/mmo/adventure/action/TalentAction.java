package com.iohao.mmo.adventure.action;

import com.iohao.game.action.skeleton.annotation.ActionController;
import com.iohao.game.action.skeleton.annotation.ActionMethod;
import com.iohao.game.action.skeleton.core.flow.FlowContext;
import com.iohao.mmo.adventure.service.NativeTalentService;
import com.iohao.mmo.talent.cmd.TalentCmd;
import com.iohao.mmo.talent.proto.NativeTalentRequest;
import com.iohao.mmo.talent.proto.NativeTalentState;
import lombok.RequiredArgsConstructor;
import org.springframework.stereotype.Component;

/**
 * 天赋动作。必须留在 com.iohao.mmo.adventure.action 包内：
 * AdventureLogicServer 按 AdventureAction 所在包扫描构建骨架。
 */
@Component
@RequiredArgsConstructor
@ActionController(TalentCmd.cmd)
public class TalentAction {
    private final NativeTalentService service;

    @ActionMethod(TalentCmd.talentState)
    public NativeTalentState talentState(FlowContext ctx) { return service.state(ctx.getUserId()); }

    @ActionMethod(TalentCmd.learn)
    public NativeTalentState learn(NativeTalentRequest request, FlowContext ctx) {
        return service.learn(ctx.getUserId(), request == null ? null : request.talentId);
    }

    @ActionMethod(TalentCmd.reset)
    public NativeTalentState reset(FlowContext ctx) { return service.reset(ctx.getUserId()); }
}
