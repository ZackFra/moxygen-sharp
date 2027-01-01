trigger P2TrgPartialToNullT0 on Account (after update) {
    Trk.flag = Trigger.new[0].Industry == null && Trigger.old[0].Industry == 'Energy';
}
