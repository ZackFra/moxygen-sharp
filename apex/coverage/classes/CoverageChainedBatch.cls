public class CoverageChainedBatch implements Database.Batchable<Integer> {
    Integer depth;
    public CoverageChainedBatch(Integer depth) { this.depth = depth; }
    public Iterable<Integer> start(Database.BatchableContext context) { return new List<Integer>{ 1 }; }
    public void execute(Database.BatchableContext context, List<Integer> scope) { insert new Account(Name = 'run' + depth); }
    public void finish(Database.BatchableContext context) {
        if (depth == 0) System.scheduleBatch(new CoverageChainedBatch(1), 'chain', 5);
    }
}
