trigger P2TrgOldMapT0 on Account (after update) {
    Account n = Trigger.new[0];
    Trk.text = Trigger.oldMap.get(n.Id).Name + '>' + n.Name;
}
