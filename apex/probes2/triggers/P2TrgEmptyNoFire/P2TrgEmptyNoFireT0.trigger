trigger P2TrgEmptyNoFireT0 on Account (before insert) {
    Trk.rec();
}
