trigger P2TrgSwitchOpT0 on Account (before insert, before update) {
    switch on Trigger.operationType {
        when BEFORE_INSERT { Trk.log.add('ins'); }
        when BEFORE_UPDATE { Trk.log.add('upd'); }
        when else { Trk.log.add('other'); }
    }
}
