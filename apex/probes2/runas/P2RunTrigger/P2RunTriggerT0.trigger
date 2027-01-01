trigger P2RunTriggerT0 on Account (before insert) {
    Trigger.new[0].Description = UserInfo.getUserName();
}
