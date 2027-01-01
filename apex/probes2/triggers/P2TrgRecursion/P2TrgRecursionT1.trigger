trigger P2TrgRecursionT1 on Account (after insert) {
    update new Account(Id = Trigger.new[0].Id, NumberOfEmployees = 1);
}
