trigger P2TrgPartialUpdateOldT0 on Account (after update) {
    Trk.text = Trigger.old[0].Industry;
}
