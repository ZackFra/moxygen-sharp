trigger P2TrgAddErrorUpdateT0 on Account (after update) {
    Trigger.new[0].addError('locked');
}
