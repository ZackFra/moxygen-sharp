public class Q implements Queueable, Finalizer {
    public void execute(QueueableContext c) { System.attachFinalizer(this); }
    public void execute(FinalizerContext c) { Trk.add(String.valueOf(c.getResult()) + ':' + c.getAsyncApexJobId()); }
}
