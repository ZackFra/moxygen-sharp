trigger P2TrgAfterInsertIdT0 on Account (after insert) {
    Trk.flag = Trigger.new[0].Id != null && Trigger.newMap.containsKey(Trigger.new[0].Id);
}
