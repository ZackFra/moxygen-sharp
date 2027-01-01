trigger P2TrgCrossObjectT0 on Account (after insert) {
    Trk.rec();
    insert new Contact(LastName = 'c', AccountId = Trigger.new[0].Id);
}
