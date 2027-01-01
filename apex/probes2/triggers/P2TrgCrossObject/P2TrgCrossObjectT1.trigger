trigger P2TrgCrossObjectT1 on Contact (before insert) {
    Trk.rec();
}
