public class B implements Database.Batchable<String>, Database.Stateful {
    List<String> s = new List<String>();
    public Iterable<String> start(Database.BatchableContext bc) { s.add('start'); return new List<String>{'x', 'y'}; }
    public void execute(Database.BatchableContext bc, List<String> scope) { s.addAll(scope); }
    public void finish(Database.BatchableContext bc) { for (String it : s) Trk.add(it); }
}
