public virtual class CoverageLangCompatBatch implements Database.Batchable<SObject> {
    public enum CompatPhase { QUEUED, RUNNING, FINISHED }
    public Integer sharedTotal = 0;
    public static Integer staticSeed;
    public static String staticLog = '';

    static { staticSeed = 40; staticLog += 'a'; }
    static { staticSeed += 2; staticLog += 'b'; }

    { sharedTotal = 100; }

    public CoverageLangCompatBatch() { this(1); }
    public CoverageLangCompatBatch(Integer extra) { sharedTotal += extra; }

    public static Integer helperValue() { return 9; }

    public Database.QueryLocator start(Database.BatchableContext context) {
        return Database.getQueryLocator('SELECT Id, Phone FROM Contact WHERE LastName = \'LangCompat\'');
    }

    public void execute(Database.BatchableContext context, List<Contact> scope) {
        for (Contact row : scope) {
            row.Phone = '555';
        }
        update scope;
    }

    public void finish(Database.BatchableContext context) {}
}
