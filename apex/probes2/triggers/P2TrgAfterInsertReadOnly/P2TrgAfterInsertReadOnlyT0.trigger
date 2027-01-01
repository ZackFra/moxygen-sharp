trigger P2TrgAfterInsertReadOnlyT0 on Account (after insert) {
    try { Trigger.new[0].Description = 'x'; } catch (Exception e) { Trk.text = e.getTypeName(); }
}
