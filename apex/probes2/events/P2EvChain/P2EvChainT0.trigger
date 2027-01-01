trigger P2EvChainT0 on Ping__e (after insert) {
    EventBus.publish(new Pong__e(Msg__c = Trigger.new[0].Msg__c));
}
