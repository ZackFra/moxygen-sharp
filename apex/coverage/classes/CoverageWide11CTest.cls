@IsTest
private class CoverageWide11CTest {
    static String log = '';

    @future
    static void later(String tag) {
        log += 'U' + tag;
    }

    class Job implements Queueable, Finalizer {
        public void execute(QueueableContext context) {
            log += 'Q';
            System.attachFinalizer(this);
        }
        public void execute(FinalizerContext context) {
            log += 'F';
            later('f');
        }
    }

    @future
    static void chain() {
        log += 'U';
        System.enqueueJob(new Job());
    }

    static CoverageDefaults__mdt load(String name) {
        return [SELECT Chk__c, Txt__c, Num__c, Pct__c, Day__c, Stamp__c, Expr__c, Pick__c FROM CoverageDefaults__mdt WHERE DeveloperName = :name];
    }

    @IsTest
    static void omittedMetadataFieldsTakeDefaults() {
        for (CoverageDefaults__mdt row : new List<CoverageDefaults__mdt>{ load('Bare'), CoverageDefaults__mdt.getInstance('Bare') }) {
            Assert.areEqual(true, row.Chk__c);
            Assert.areEqual('hello', row.Txt__c);
            Assert.areEqual(7.5, row.Num__c);
            Assert.areEqual(2500, row.Pct__c);
            Assert.areEqual(Date.newInstance(2020, 1, 2), row.Day__c);
            Assert.areEqual(Datetime.newInstanceGmt(2020, 1, 2, 3, 4, 5), row.Stamp__c);
            Assert.areEqual(5, row.Expr__c);
            Assert.areEqual('B', row.Pick__c);
        }
    }

    @IsTest
    static void givenMetadataValuesAreKept() {
        CoverageDefaults__mdt blank = load('Nil');
        Assert.isNull(blank.Txt__c);
        Assert.isNull(blank.Num__c);
        Assert.isNull(blank.Pick__c);
        CoverageDefaults__mdt given = load('Set');
        Assert.areEqual(false, given.Chk__c);
        Assert.areEqual('set', given.Txt__c);
        Assert.areEqual(7.5, given.Num__c);
    }

    @IsTest
    static void futureFromFinalizerStaysQueued() {
        Test.startTest();
        chain();
        Test.stopTest();
        Assert.areEqual('UQF', log);
    }

    @IsTest
    static void queriedFieldsStayOnTheirObject() {
        CoverageDefaults__mdt row = [SELECT Id FROM CoverageDefaults__mdt WHERE W11Label__c = 'hello' LIMIT 1];
        Assert.isNotNull(row);
        Assert.isFalse(CoverageMeta__mdt.SObjectType.getDescribe().fields.getMap().containsKey('w11label__c'));
    }

    @IsTest
    static void storedDatetimesKeepWholeSeconds() {
        Datetime stamp = Datetime.newInstance(1600000000789L);
        Event meeting = new Event(Subject = 'x', StartDateTime = stamp, DurationInMinutes = 5);
        insert meeting;
        Datetime stored = [SELECT StartDateTime FROM Event WHERE Id = :meeting.Id].StartDateTime;
        Assert.areEqual(1600000000789L, meeting.StartDateTime.getTime());
        Assert.areEqual(1600000000000L, stored.getTime());
        Assert.isTrue(stored < stamp);
        Assert.isTrue(stored != stamp);
        Assert.isTrue(stored.equals(stamp));
        System.assertEquals(stamp, stored);
        Assert.areEqual(1, [SELECT COUNT() FROM Event WHERE StartDateTime = :stamp]);
        meeting.StartDateTime = Datetime.newInstance(1600000100456L);
        update meeting;
        Assert.areEqual(1600000100000L, [SELECT StartDateTime FROM Event WHERE Id = :meeting.Id].StartDateTime.getTime());
    }

    @IsTest
    static void clockHasMilliseconds() {
        Long start = System.currentTimeMillis();
        Assert.isTrue(Math.abs(Datetime.now().getTime() - start) < 5000);
        Boolean precise = false;
        for (Integer i = 0; i < 100000 && !precise; i++) precise = System.now().millisecond() != 0 || Datetime.now().millisecond() != 0;
        Assert.isTrue(precise);
    }
}
