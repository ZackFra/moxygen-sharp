trigger P2TrgMergeDeleteT0 on Account (after delete) {
    Trk.text = String.valueOf(Trigger.old[0].MasterRecordId);
}
