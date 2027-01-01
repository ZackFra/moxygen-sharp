public class Q implements Queueable, Finalizer {
    public void execute(QueueableContext c) { System.attachFinalizer(this); }
    public void execute(FinalizerContext c) { if (c.getException() == null && c.getResult() == ParentJobResult.SUCCESS && c.getRequestId() != null) Trk.add('none'); }
}
