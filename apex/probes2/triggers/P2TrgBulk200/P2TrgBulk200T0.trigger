trigger P2TrgBulk200T0 on Account (after insert) {
    Trk.rec();
}
