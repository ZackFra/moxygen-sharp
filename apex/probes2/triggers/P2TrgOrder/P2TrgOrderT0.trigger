trigger P2TrgOrderT0 on Account (before insert, after insert) {
    Trk.rec();
}
