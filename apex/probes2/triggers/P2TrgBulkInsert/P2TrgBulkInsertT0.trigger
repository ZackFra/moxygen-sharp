trigger P2TrgBulkInsertT0 on Account (before insert) {
    Trk.rec();
}
