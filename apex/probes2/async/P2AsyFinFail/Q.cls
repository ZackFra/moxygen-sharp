public class Q implements Queueable, Finalizer {
    public class BoomException extends Exception {}
    public void execute(QueueableContext c) { System.attachFinalizer(this); throw new BoomException('boom'); }
    public void execute(FinalizerContext c) { Trk.add(String.valueOf(c.getResult()) + ':' + c.getException().getMessage()); }
}
