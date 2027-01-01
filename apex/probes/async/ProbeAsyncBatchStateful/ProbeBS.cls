public class ProbeBS implements Database.Batchable<SObject>, Database.Stateful {
    Integer seen = 0;
    public Iterable<SObject> start(Database.BatchableContext bc) { return [SELECT Id FROM Account]; }
    public void execute(Database.BatchableContext bc, List<SObject> scope) { seen += scope.size(); }
    public void finish(Database.BatchableContext bc) { insert new Account(Name = 'total', NumberOfEmployees = seen); }
}
