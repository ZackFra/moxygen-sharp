trigger P2TrgHasErrorsT0 on Account (before insert) {
    Boolean before = Trigger.new[0].hasErrors();
    Trigger.new[0].addError('e');
    Trk.flag = !before && Trigger.new[0].hasErrors() && Trigger.new[0].getErrors().size() == 1;
}
