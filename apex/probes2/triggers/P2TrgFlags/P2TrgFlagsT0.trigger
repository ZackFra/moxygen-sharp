trigger P2TrgFlagsT0 on Account (before insert, after update, after delete, after undelete) {
    String s = Trigger.isBefore ? 'B' : (Trigger.isAfter ? 'A' : '?');
    if (Trigger.isInsert) s += 'I';
    if (Trigger.isUpdate) s += 'U';
    if (Trigger.isDelete) s += 'D';
    if (Trigger.isUndelete) s += 'R';
    Trk.log.add(s);
}
