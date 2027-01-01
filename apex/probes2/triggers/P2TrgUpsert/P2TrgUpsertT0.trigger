trigger P2TrgUpsertT0 on Account (before insert, before update) {
    Trk.rec();
}
