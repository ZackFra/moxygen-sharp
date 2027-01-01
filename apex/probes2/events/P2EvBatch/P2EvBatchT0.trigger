trigger P2EvBatchT0 on Ping__e (after insert) {
    for (Ping__e e : Trigger.new) Trk.add(e.Msg__c);
}
