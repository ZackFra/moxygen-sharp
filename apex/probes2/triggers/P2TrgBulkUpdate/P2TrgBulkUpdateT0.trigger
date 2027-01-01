trigger P2TrgBulkUpdateT0 on Account (before update) {
    Trk.rec();
}
