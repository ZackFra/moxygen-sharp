trigger P2EvSysFieldsT0 on Ping__e (after insert) {
    Ping__e e = Trigger.new[0];
    User u = [SELECT Name, Alias, UserType, ProfileId FROM User WHERE Id = :UserInfo.getUserId()];
    if (e.ReplayId != null && e.EventUuid != null && e.CreatedById == Id.valueOf(e.Msg__c)
        && UserInfo.getUserType() == 'AutomatedProcess' && UserInfo.getName() == 'Automated Process'
        && u.Name == 'Automated Process' && u.Alias == 'autoproc' && u.UserType == 'AutomatedProcess'
        && u.ProfileId == UserInfo.getProfileId()
        && [SELECT COUNT() FROM Profile WHERE Id = :u.ProfileId] == 0) Trk.add('ok');
}
