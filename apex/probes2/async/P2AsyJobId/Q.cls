public class Q implements Queueable {
    public void execute(QueueableContext c) { if (System.isQueueable() && !System.isBatch()) Trk.add(String.valueOf(c.getJobId())); }
}
