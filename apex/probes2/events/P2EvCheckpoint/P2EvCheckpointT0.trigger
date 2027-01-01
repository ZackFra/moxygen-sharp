trigger P2EvCheckpointT0 on Ping__e (after insert) {
    Trk.add(Trigger.new[0].Msg__c);
    EventBus.TriggerContext.currentContext().setResumeCheckpoint(Trigger.new[0].ReplayId);
}
