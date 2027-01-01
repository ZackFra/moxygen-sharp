trigger P2EvDeferredT0 on Ping__e (after insert) {
    Trk.add('x');
}
