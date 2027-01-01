trigger P2TrgAddErrorFieldStrT0 on Account (before insert) {
    Trigger.new[0].addError('Industry', 'bad');
}
