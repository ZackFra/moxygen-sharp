trigger CoverageSignalTrigger on CoverageSignal__e (after insert) {
    CoveragePlatformSupport.handle(Trigger.new);
}
