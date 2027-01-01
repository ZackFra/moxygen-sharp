trigger P2TrgAddErrorAfterT0 on Account (after insert) {
    insert new Contact(LastName = 'side');
    if (Trigger.new[0].Name == 'bad') Trigger.new[0].addError('bad');
}
