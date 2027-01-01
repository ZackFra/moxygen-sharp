public class B implements Database.Batchable<Integer>, Iterable<Integer>, Iterator<Integer> {
    Integer i = 0;
    public Iterable<Integer> start(Database.BatchableContext bc) { return this; }
    public Iterator<Integer> iterator() { return this; }
    public Boolean hasNext() { return i < 2; }
    public Integer next() { return ++i; }
    public void execute(Database.BatchableContext bc, List<Integer> scope) { for (Integer n : scope) Trk.add(String.valueOf(n)); }
    public void finish(Database.BatchableContext bc) { }
}
