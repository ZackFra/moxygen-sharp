trigger P2TrgBeforeInsertNoIdT0 on Account (before insert) {
    Trk.flag = Trigger.new[0].Id == null && Trigger.newMap == null && Trigger.old == null && Trigger.oldMap == null;
}
