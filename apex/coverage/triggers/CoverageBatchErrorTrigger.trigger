trigger CoverageBatchErrorTrigger on BatchApexErrorEvent (after insert) {
    CoveragePlatformSupport.batchError = Trigger.new[0].Message;
}
