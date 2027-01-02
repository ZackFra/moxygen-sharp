@IsTest
private class CoverageDateLiteralTest {
    static Integer count(String literal) {
        return Database.countQuery('SELECT COUNT() FROM Task WHERE Subject = \'lit\' AND ActivityDate = ' + literal);
    }
    @IsTest static void boundaries() {
        Date today = Date.today();
        Date quarter = Date.newInstance(today.year(), (today.month() - 1) / 3 * 3 + 1, 1);
        insert new List<Task>{
            new Task(Subject = 'lit', ActivityDate = today.addDays(1)),
            new Task(Subject = 'lit', ActivityDate = today.addDays(2))
        };
        Assert.areEqual(1, count('TOMORROW'));
        delete [SELECT Id FROM Task WHERE Subject = 'lit'];
        insert new List<Task>{
            new Task(Subject = 'lit', ActivityDate = quarter.addMonths(3)),
            new Task(Subject = 'lit', ActivityDate = quarter.addMonths(6)),
            new Task(Subject = 'lit', ActivityDate = quarter.addMonths(9))
        };
        Assert.areEqual(2, count('NEXT_N_FISCAL_QUARTERS:2'));
    }
    @IsTest static void catalogPicklist() {
        Assert.areEqual('Email', QuickText.Channel.getDescribe().getPicklistValues()[0].getValue());
    }
    class Job implements Database.Batchable<SObject> {
        public Database.QueryLocator start(Database.BatchableContext context) { return Database.getQueryLocator('SELECT Id FROM User LIMIT 1'); }
        public void execute(Database.BatchableContext context, List<SObject> scope) { }
        public void finish(Database.BatchableContext context) { }
    }
    @IsTest static void batchWorker() {
        Test.startTest();
        Id job = Database.executeBatch(new Job());
        Test.stopTest();
        AsyncApexJob worker = [SELECT Status, ParentJobId FROM AsyncApexJob WHERE JobType = 'BatchApexWorker'];
        Assert.areEqual('Completed', worker.Status);
        Assert.areEqual(job, worker.ParentJobId);
    }
    @IsTest static void catalogChild() {
        Schema.SObjectType child = ListEmail.SObjectType;
        String found;
        for (Schema.ChildRelationship c : Opportunity.SObjectType.getDescribe().getChildRelationships()) {
            if (c.getChildSObject() == child) found = c.getRelationshipName();
        }
        Assert.areEqual('ListEmails', found);
        String tasks;
        for (Schema.ChildRelationship c : child.getDescribe().getChildRelationships()) {
            if (c.getChildSObject() == Task.SObjectType) tasks = c.getRelationshipName();
        }
        Assert.areEqual('Tasks', tasks);
    }
}
