public class Q implements Queueable {
    public void execute(QueueableContext c) { System.attachFinalizer(new F()); }
    public class F implements Finalizer { public void execute(FinalizerContext c) { insert new Account(Name = 'f'); } }
}
