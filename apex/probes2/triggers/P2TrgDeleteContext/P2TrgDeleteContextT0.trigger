trigger P2TrgDeleteContextT0 on Account (after delete) {
    Trk.flag = Trigger.new == null && Trigger.newMap == null && Trigger.old.size() == 1 && Trigger.oldMap.containsKey(Trigger.old[0].Id);
}
