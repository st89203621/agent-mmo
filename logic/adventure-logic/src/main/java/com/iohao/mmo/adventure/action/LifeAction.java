package com.iohao.mmo.adventure.action;

import com.iohao.game.action.skeleton.annotation.ActionController;
import com.iohao.game.action.skeleton.annotation.ActionMethod;
import com.iohao.game.action.skeleton.core.flow.FlowContext;
import com.iohao.mmo.adventure.service.NativeLifeService;
import com.iohao.mmo.life.cmd.LifeCmd;
import com.iohao.mmo.life.proto.NativeLifeRequest;
import com.iohao.mmo.life.proto.NativeLifeState;
import lombok.RequiredArgsConstructor;
import org.springframework.stereotype.Component;

/**
 * 生活玩法动作。必须留在 com.iohao.mmo.adventure.action 包内：
 * AdventureLogicServer 按 AdventureAction 所在包扫描构建骨架。
 */
@Component
@RequiredArgsConstructor
@ActionController(LifeCmd.cmd)
public class LifeAction {
    private final NativeLifeService service;

    @ActionMethod(LifeCmd.lifeState)
    public NativeLifeState lifeState(FlowContext ctx) { return service.state(ctx.getUserId()); }

    @ActionMethod(LifeCmd.fishReel)
    public NativeLifeState fishReel(NativeLifeRequest request, FlowContext ctx) {
        return service.fishReel(ctx.getUserId(), request == null ? 0 : request.realm);
    }

    @ActionMethod(LifeCmd.gather)
    public NativeLifeState gather(NativeLifeRequest request, FlowContext ctx) {
        return service.gather(ctx.getUserId(), request == null ? 0 : request.realm);
    }

    @ActionMethod(LifeCmd.cook)
    public NativeLifeState cook(NativeLifeRequest request, FlowContext ctx) {
        return service.cook(ctx.getUserId(), request == null ? null : request.recipeId);
    }

    @ActionMethod(LifeCmd.claimAchievement)
    public NativeLifeState claimAchievement(NativeLifeRequest request, FlowContext ctx) {
        return service.claimAchievement(ctx.getUserId(), request == null ? -1 : request.index);
    }
}
