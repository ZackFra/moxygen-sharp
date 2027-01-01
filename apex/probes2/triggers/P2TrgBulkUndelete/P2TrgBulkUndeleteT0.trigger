trigger P2TrgBulkUndeleteT0 on Account (after undelete) {
    Trk.rec();
}
