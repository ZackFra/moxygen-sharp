public class Q implements Queueable {
    public List<String> items = new List<String>();
    public void execute(QueueableContext c) { for (String it : items) Trk.add(it); }
}
