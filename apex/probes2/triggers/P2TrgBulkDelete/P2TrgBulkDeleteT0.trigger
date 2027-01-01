trigger P2TrgBulkDeleteT0 on Account (after delete) {
    Trk.rec();
}
