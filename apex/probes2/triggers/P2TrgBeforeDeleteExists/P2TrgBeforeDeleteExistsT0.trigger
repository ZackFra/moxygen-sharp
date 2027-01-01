trigger P2TrgBeforeDeleteExistsT0 on Account (before delete) {
    Trk.calls = [SELECT COUNT() FROM Account WHERE Id IN :Trigger.oldMap.keySet()];
}
