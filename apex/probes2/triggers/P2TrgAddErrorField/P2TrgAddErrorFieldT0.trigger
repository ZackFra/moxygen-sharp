trigger P2TrgAddErrorFieldT0 on Account (before insert) {
    Trigger.new[0].Name.addError('bad name');
}
