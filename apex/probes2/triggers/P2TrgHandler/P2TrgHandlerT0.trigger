trigger P2TrgHandlerT0 on Account (before insert) {
    new Hnd().run(Trigger.new);
}
