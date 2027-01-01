public class ProbeQ implements Queueable {
    String n;
    public ProbeQ(String n) { this.n = n; }
    public void execute(QueueableContext ctx) { insert new Account(Name = n); }
}
