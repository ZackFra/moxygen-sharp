trigger P2TrgRecursionT0 on Account (after update) {
    Trk.calls++;
    Account n = Trigger.new[0];
    if (n.NumberOfEmployees < 3) update new Account(Id = n.Id, NumberOfEmployees = n.NumberOfEmployees + 1);
}
