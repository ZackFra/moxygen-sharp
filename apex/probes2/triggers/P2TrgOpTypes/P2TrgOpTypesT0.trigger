trigger P2TrgOpTypesT0 on Account (before update, after update, before delete, after delete, after undelete) {
    Trk.rec();
}
