trigger P2TrgAddErrorDeleteT0 on Account (before delete) {
    Trigger.old[0].addError('locked');
}
