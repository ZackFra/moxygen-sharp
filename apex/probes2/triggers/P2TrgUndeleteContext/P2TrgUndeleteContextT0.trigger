trigger P2TrgUndeleteContextT0 on Account (after undelete) {
    Trk.flag = Trigger.old == null && Trigger.newMap.containsKey(Trigger.new[0].Id);
    Trk.calls = Trigger.new[0].NumberOfEmployees;
}
