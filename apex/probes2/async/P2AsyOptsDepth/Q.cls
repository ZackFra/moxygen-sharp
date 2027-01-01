public class Q implements Queueable {
    public void execute(QueueableContext c) { Trk.add(AsyncInfo.getMaximumQueueableStackDepth() + ':' + AsyncInfo.getCurrentQueueableStackDepth() + ':' + AsyncInfo.hasMaxStackDepth()); }
}
