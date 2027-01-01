public class B implements Database.Batchable<Integer> {
    public Iterable<Integer> start(Database.BatchableContext bc) { return new List<Integer>{1}; }
    public void execute(Database.BatchableContext bc, List<Integer> scope) { }
    public void finish(Database.BatchableContext bc) { Trk.add(String.valueOf(bc.getJobId())); }
}
