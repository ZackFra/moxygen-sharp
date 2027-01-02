trigger Wide13BCampaign on Campaign (before insert, after insert, before update, after update, before delete, after delete) {
    Wide13BLog.run();
}
