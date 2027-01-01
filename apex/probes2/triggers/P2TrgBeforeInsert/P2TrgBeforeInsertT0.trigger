trigger P2TrgBeforeInsertT0 on Account (before insert) {
    for (Account a : Trigger.new) a.Description = 'set';
}
