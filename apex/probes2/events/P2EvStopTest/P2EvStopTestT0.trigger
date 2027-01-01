trigger P2EvStopTestT0 on Ping__e (after insert) {
    for (Ping__e e : Trigger.new) insert new Account(Name = e.Msg__c, NumberOfEmployees = e.N__c.intValue());
}
