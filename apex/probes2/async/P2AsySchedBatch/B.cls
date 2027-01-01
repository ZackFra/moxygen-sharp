public class B implements Database.Batchable<String> {
    public Iterable<String> start(Database.BatchableContext bc) { return new List<String>(); }
    public void execute(Database.BatchableContext bc, List<String> scope) { }
    public void finish(Database.BatchableContext bc) { }
}
