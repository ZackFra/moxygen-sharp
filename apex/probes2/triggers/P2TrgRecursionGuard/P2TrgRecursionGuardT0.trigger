trigger P2TrgRecursionGuardT0 on Account (after insert, after update) {
    Trk.calls++;
    if (Trk.flag) return;
    Trk.flag = true;
    update new Account(Id = Trigger.new[0].Id, Description = 'once');
}
