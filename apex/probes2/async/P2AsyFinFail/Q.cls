public class Q implements Queueable, Finalizer {
    public class Boom extends Exception {}
    public void execute(QueueableContext c) { System.attachFinalizer(this); throw new Boom('boom'); }
    public void execute(FinalizerContext c) { Trk.add(String.valueOf(c.getResult()) + ':' + c.getException().getMessage()); }
}
