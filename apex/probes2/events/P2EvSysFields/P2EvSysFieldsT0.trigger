trigger P2EvSysFieldsT0 on Ping__e (after insert) {
    Ping__e e = Trigger.new[0];
    if (e.ReplayId != null && e.EventUuid != null && e.CreatedById == UserInfo.getUserId()) Trk.add('ok');
}
