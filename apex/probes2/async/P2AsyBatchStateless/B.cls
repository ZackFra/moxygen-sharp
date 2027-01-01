public class B implements Database.Batchable<String> {
    String s = 'init';
    public Iterable<String> start(Database.BatchableContext bc) { return new List<String>{'x'}; }
    public void execute(Database.BatchableContext bc, List<String> scope) { s = 'changed'; }
    public void finish(Database.BatchableContext bc) { Trk.add(s); }
}
