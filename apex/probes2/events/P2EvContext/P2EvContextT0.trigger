trigger P2EvContextT0 on Ping__e (after insert) {
    if (Trigger.isAfter && Trigger.isInsert) Trk.add(String.valueOf(Trigger.operationType));
}
