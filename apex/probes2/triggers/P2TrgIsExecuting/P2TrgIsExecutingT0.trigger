trigger P2TrgIsExecutingT0 on Account (before insert) {
    Trk.flag = Trigger.isExecuting;
}
