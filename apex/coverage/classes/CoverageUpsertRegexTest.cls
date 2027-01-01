@IsTest
private class CoverageUpsertRegexTest {
    private static Schema.SObjectField externalId() {
        return CoverageRule__c.SObjectType.getDescribe().fields.getMap().get('ExternalId__c');
    }

    @IsTest
    static void externalIdUpsertHonorsAllOrNone() {
        Schema.SObjectField field = externalId();
        Database.UpsertResult rejected = Database.upsert(new CoverageRule__c(Name = 'Bad', Amount__c = -1, ExternalId__c = 'E1'), field, false);
        Assert.isFalse(rejected.isSuccess(), 'rejected row is reported');

        Database.UpsertResult created = Database.upsert(new CoverageRule__c(Name = 'Good', Amount__c = 5, ExternalId__c = 'E1'), field);
        Assert.isTrue(created.isCreated(), 'first upsert creates');

        Integer queries = Limits.getQueries();
        Integer statements = Limits.getDmlStatements();
        List<Database.UpsertResult> results = Database.upsert(new List<CoverageRule__c>{
            new CoverageRule__c(Amount__c = 6, ExternalId__c = 'E1'),
            new CoverageRule__c(Name = 'Bad', Amount__c = -1, ExternalId__c = 'E2'),
            new CoverageRule__c(Name = 'Other', Amount__c = 1, ExternalId__c = 'E3')
        }, field, false);
        Assert.areEqual(queries, Limits.getQueries(), 'external id matching uses no queries');
        Assert.areEqual(statements + 1, Limits.getDmlStatements(), 'list upsert is one statement');
        Assert.isTrue(results[0].isSuccess(), 'existing row updated');
        Assert.isFalse(results[0].isCreated(), 'existing row matched');
        Assert.areEqual(created.getId(), results[0].getId(), 'same id');
        Assert.isFalse(results[1].isSuccess(), 'invalid row rejected');
        Assert.isTrue(results[2].isCreated(), 'new row created');

        Database.UpsertResult again = Database.upsert(new CoverageRule__c(Amount__c = 7, ExternalId__c = 'E1'), field, true, AccessLevel.SYSTEM_MODE);
        Assert.areEqual(created.getId(), again.getId(), 'access level overload keeps the external id');
    }

    @IsTest
    static void matchesBacktracksAcrossAlternatives() {
        Assert.isTrue(Pattern.matches('a|ab', 'ab'), 'second alternative covers the input');
        Assert.isTrue(Pattern.matches('a*?', 'aaa'), 'lazy quantifier covers the input');
        Assert.isFalse(Pattern.matches('a|ab', 'abc'), 'no alternative covers the input');
    }

    @IsTest
    static void findContinuesAfterLookingAt() {
        Matcher matcher = Pattern.compile('a').matcher('aaa');
        Assert.isTrue(matcher.lookingAt(), 'prefix matches');
        Assert.isTrue(matcher.find(), 'next match');
        Assert.areEqual(1, matcher.start(), 'find resumes after the prefix');
    }

    @IsTest
    static void regionBoundsApplyToAnchors() {
        Matcher matcher = Pattern.compile('^b+$').matcher('abbc');
        matcher.region(1, 3);
        Assert.isTrue(matcher.find(), 'anchors apply at region bounds');
        Assert.areEqual(1, matcher.start(), 'start is relative to the full input');
        Assert.areEqual(3, matcher.end(), 'end is relative to the full input');
        matcher = Pattern.compile('b.*').matcher('abbc');
        matcher.region(1, 3);
        Assert.isTrue(matcher.find(), 'greedy match inside region');
        Assert.areEqual('bb', matcher.group(), 'match stops at region end');
    }

    @IsTest
    static void zeroWidthSplitKeepsCharacters() {
        List<String> parts = Pattern.compile('').split('abc');
        Assert.areEqual(3, parts.size(), 'one piece per character');
        Assert.areEqual('b', parts[1], 'middle character kept');
        Assert.areEqual(1, Pattern.compile(',').split('').size(), 'unmatched empty input stays one piece');
        Assert.areEqual('-a-b-', Pattern.compile('').matcher('ab').replaceAll('-'), 'zero-width replacement');
    }
}
