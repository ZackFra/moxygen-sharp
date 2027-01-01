public class Q implements Queueable {
    public void execute(QueueableContext c) { Trk.add(AsyncInfo.getMinimumQueueableDelayInMinutes() + ':' + AsyncInfo.hasMaxStackDepth()); }
}
