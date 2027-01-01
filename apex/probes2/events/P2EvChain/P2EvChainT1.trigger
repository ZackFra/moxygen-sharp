trigger P2EvChainT1 on Pong__e (after insert) {
    Trk.add(Trigger.new[0].Msg__c);
}
