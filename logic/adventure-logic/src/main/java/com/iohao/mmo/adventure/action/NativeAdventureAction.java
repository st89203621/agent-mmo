package com.iohao.mmo.adventure.action;

import com.iohao.game.action.skeleton.annotation.ActionController;
import com.iohao.game.action.skeleton.annotation.ActionMethod;
import com.iohao.game.action.skeleton.core.flow.FlowContext;
import com.iohao.mmo.adventure.cmd.AdventureCmd;
import com.iohao.mmo.adventure.proto.*;
import com.iohao.mmo.adventure.service.NativeAdventureService;
import com.iohao.mmo.adventure.service.NativeDailyService;
import lombok.RequiredArgsConstructor;
import org.springframework.stereotype.Component;

@Component
@RequiredArgsConstructor
@ActionController(AdventureCmd.cmd)
public class NativeAdventureAction {
    private final NativeAdventureService service;
    private final NativeDailyService daily;
    @ActionMethod(AdventureCmd.nativeEnter)
    public NativeWorldSnapshot nativeEnter(NativeWorldRequest request, FlowContext context) { return service.enter(context.getUserId(), request); }
    @ActionMethod(AdventureCmd.nativeMove)
    public NativeWorldSnapshot nativeMove(NativeMoveRequest request, FlowContext context) { return service.move(context.getUserId(), request); }
    @ActionMethod(AdventureCmd.nativeSnapshot)
    public NativeWorldSnapshot nativeSnapshot(FlowContext context) { return service.snapshot(context.getUserId()); }
    @ActionMethod(AdventureCmd.nativeAction)
    public NativeWorldSnapshot nativeAction(NativeCombatRequest request, FlowContext context) { return service.action(context.getUserId(), request); }
    @ActionMethod(AdventureCmd.nativeInteract)
    public NativeWorldSnapshot nativeInteract(NativeInteractRequest request, FlowContext context) { return service.interact(context.getUserId(), request); }
    @ActionMethod(AdventureCmd.nativeRevive)
    public NativeWorldSnapshot nativeRevive(FlowContext context) { return service.revive(context.getUserId()); }
    @ActionMethod(AdventureCmd.nativeLeave)
    public NativeWorldSnapshot nativeLeave(FlowContext context) { return service.leave(context.getUserId()); }
    @ActionMethod(AdventureCmd.nativeChapterState)
    public NativeWorldSnapshot nativeChapterState(FlowContext context) { return service.chapterState(context.getUserId()); }
    @ActionMethod(AdventureCmd.nativeChapterClaim)
    public NativeWorldSnapshot nativeChapterClaim(NativeChapterRequest request, FlowContext context) {
        return service.claimChapterFirstClear(context.getUserId(), request == null ? 0 : request.chapter);
    }
    @ActionMethod(AdventureCmd.nativeDailyState)
    public NativeDailyState nativeDailyState(FlowContext context) { return daily.state(context.getUserId()); }
    @ActionMethod(AdventureCmd.nativeDailyAccept)
    public NativeDailyState nativeDailyAccept(NativeDailyRequest request, FlowContext context) {
        return daily.accept(context.getUserId(), request == null ? -1 : request.kind);
    }
    @ActionMethod(AdventureCmd.nativeDailyClaim)
    public NativeDailyState nativeDailyClaim(NativeDailyRequest request, FlowContext context) {
        return daily.claim(context.getUserId(), request == null ? -1 : request.kind);
    }
}
