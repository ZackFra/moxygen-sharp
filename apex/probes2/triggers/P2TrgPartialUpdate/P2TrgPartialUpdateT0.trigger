trigger P2TrgPartialUpdateT0 on Account (before update) {
    Account n = Trigger.new[0];
    Trk.text = n.Name + ':' + n.NumberOfEmployees + ':' + n.Description;
}
