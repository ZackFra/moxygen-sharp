trigger P2TrgBulkSizeMatchesT0 on Account (after insert) {
    if (Trigger.size == Trigger.new.size() && Trigger.size == Trigger.newMap.size()) Trk.calls++;
}
