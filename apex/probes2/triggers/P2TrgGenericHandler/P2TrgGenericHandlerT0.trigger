trigger P2TrgGenericHandlerT0 on Account (before insert) {
    Hnd.run(Trigger.new);
}
