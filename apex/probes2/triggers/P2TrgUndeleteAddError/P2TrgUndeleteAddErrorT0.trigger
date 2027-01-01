trigger P2TrgUndeleteAddErrorT0 on Account (after undelete) {
    Trigger.new[0].addError('no');
}
