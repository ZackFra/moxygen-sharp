trigger P2EvAfterCommitT0 on Pong__e (after insert) {
    Trk.add(Trigger.new[0].Msg__c);
}
