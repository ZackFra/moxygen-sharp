trigger P2TrgAfterDeleteGoneT0 on Account (after delete) {
    Trk.flag = [SELECT COUNT() FROM Account WHERE Id IN :Trigger.oldMap.keySet()] == 0;
}
