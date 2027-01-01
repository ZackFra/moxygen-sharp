trigger P2TrgAddErrorT0 on Account (before insert) {
    Trigger.new[0].addError('nope');
}
