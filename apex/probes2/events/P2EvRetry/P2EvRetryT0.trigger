trigger P2EvRetryT0 on Ping__e (after insert) {
    Integer n = EventBus.TriggerContext.currentContext().retries;
    Trk.add(String.valueOf(n));
    if (n < 1) throw new EventBus.RetryableException('again');
}
