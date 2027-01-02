@IsTest
private class CoverageDuplicateRuleTest {
    private static DupItem__c coded(String code) { return new DupItem__c(Name = 'Item', Code__c = code); }
    private static DupItem__c mailed(String mail) { return new DupItem__c(Name = 'Item', Mail__c = mail); }
    private static Database.DMLOptions allow() {
        Database.DMLOptions o = new Database.DMLOptions();
        o.DuplicateRuleHeader.AllowSave = true;
        o.DuplicateRuleHeader.runAsCurrentUser = true;
        o.optAllOrNone = false;
        return o;
    }

    @IsTest
    static void blocksInsertAndUpdate() {
        DupItem__c first = coded('A1');
        insert first;
        Database.SaveResult sr = Database.insert(coded('a1'), false);
        Assert.isFalse(sr.isSuccess());
        Database.Error err = sr.getErrors()[0];
        Assert.areEqual(StatusCode.DUPLICATES_DETECTED, err.getStatusCode());
        Assert.areEqual('Code taken', err.getMessage());
        Assert.isTrue(err instanceof Database.DuplicateError);
        Datacloud.DuplicateResult dup = ((Database.DuplicateError) err).getDuplicateResult();
        Assert.areEqual('Block_Code', dup.getDuplicateRule());
        Assert.areEqual('DupItem__c', dup.getDuplicateRuleEntityType());
        Assert.isFalse(dup.isAllowSave());
        Datacloud.MatchResult match = dup.getMatchResults()[0];
        Assert.areEqual('By_Code', match.getRule());
        Assert.areEqual('DupItem__c', match.getEntityType());
        Assert.areEqual('ExactMatchEngine', match.getMatchEngine());
        Assert.areEqual(1, match.getSize());
        Assert.isTrue(match.isSuccess());
        Datacloud.MatchRecord rec = match.getMatchRecords()[0];
        Assert.areEqual(first.Id, rec.getRecord().Id);
        Assert.areEqual(100, rec.getMatchConfidence());
        Assert.areEqual('SAME', rec.getFieldDiffs()[0].getDifference());
        Assert.areEqual('Code__c', rec.getFieldDiffs()[0].getName());

        Assert.isFalse(Database.insert(coded('A1'), allow()).isSuccess());
        try {
            insert coded('A1');
            Assert.fail('expected DmlException');
        } catch (DmlException e) {
            Assert.areEqual(StatusCode.DUPLICATES_DETECTED, e.getDmlType(0));
        }

        DupItem__c second = coded('B2');
        insert second;
        Assert.isFalse(Database.update(new DupItem__c(Id = second.Id, Code__c = 'A1'), false).isSuccess());
        Assert.isFalse(Database.upsert(coded('A1'), false).isSuccess());
        Assert.isTrue(Database.update(new DupItem__c(Id = second.Id, Note__c = 'x'), false).isSuccess());

        DupItem__c skipped = coded('A1');
        skipped.Kind__c = 'skip';
        insert skipped;
        insert new List<DupItem__c>{ new DupItem__c(Name = 'blank'), new DupItem__c(Name = 'blank') };

        List<Database.SaveResult> mixed = Database.insert(new List<DupItem__c>{ coded('A1'), coded('C3') }, false);
        Assert.isFalse(mixed[0].isSuccess());
        Assert.isTrue(mixed[1].isSuccess());
        Assert.areEqual(1, [SELECT COUNT() FROM DupItem__c WHERE Code__c = 'C3']);
    }

    @IsTest
    static void alertHonorsHeader() {
        DupItem__c first = mailed('a@x.com');
        insert first;
        Database.SaveResult sr = Database.insert(mailed('a@x.com'), false);
        Assert.isFalse(sr.isSuccess());
        Assert.isTrue(((Database.DuplicateError) sr.getErrors()[0]).getDuplicateResult().isAllowSave());
        Assert.isTrue(Database.insert(mailed('a@x.com'), allow()).isSuccess());
        Assert.areEqual(1, [SELECT COUNT() FROM DuplicateRecordSet]);
        Assert.areEqual(2, [SELECT COUNT() FROM DuplicateRecordItem]);

        DupItem__c viaOptions = mailed('a@x.com');
        viaOptions.setOptions(allow());
        insert viaOptions;

        DupItem__c other = mailed('b@x.com');
        insert other;
        other.Mail__c = 'a@x.com';
        update other;
        Assert.areEqual(3, [SELECT COUNT() FROM DuplicateRecordSet]);
    }

    @IsTest
    static void findsDuplicates() {
        DupItem__c first = new DupItem__c(Name = 'One', Company__c = 'Acme Widgets Inc', Kind__c = 'k');
        insert first;
        DupOther__c other = new DupOther__c(Name = 'Other', Address__c = 'z@x.com');
        insert other;

        List<SObject> probes = new List<SObject>{
            new DupItem__c(Company__c = 'The Acme Widgets Corporation', Kind__c = 'k'),
            mailed('z@x.com'),
            mailed('none@x.com')
        };
        List<Datacloud.FindDuplicatesResult> found = Datacloud.FindDuplicates.findDuplicates(probes);
        Assert.areEqual(3, found.size());
        Assert.isTrue(found[0].isSuccess());
        Datacloud.DuplicateResult dup = found[0].getDuplicateResults()[0];
        Assert.areEqual('Mail seen', dup.getErrorMessage());
        Assert.areEqual('FuzzyMatchEngine', dup.getMatchResults()[0].getMatchEngine());
        Assert.areEqual(first.Id, dup.getMatchResults()[0].getMatchRecords()[0].getRecord().Id);
        Datacloud.MatchResult cross = found[1].getDuplicateResults()[0].getMatchResults()[1];
        Assert.areEqual('DupOther__c', cross.getEntityType());
        Assert.areEqual(other.Id, cross.getMatchRecords()[0].getRecord().Id);
        Assert.areEqual(0, found[2].getDuplicateResults()[0].getMatchResults()[0].getSize());

        List<Datacloud.FindDuplicatesResult> byId = Datacloud.FindDuplicatesByIds.findDuplicatesByIds(new List<Id>{ first.Id });
        Assert.areEqual(0, byId[0].getDuplicateResults()[0].getMatchResults()[0].getSize());

        try {
            Datacloud.FindDuplicates.findDuplicates(new List<SObject>{ new Opportunity(Name = 'x') });
            Assert.fail('expected HandledException');
        } catch (HandledException e) {
            Assert.isTrue(e.getMessage().contains('doesn\'t support the Opportunity object'));
        }
    }

    @IsTest
    static void formatDropsTrailingZeros() {
        Double d = 4;
        Decimal value = d;
        Assert.areEqual('4.0 1.50', String.format('{0} {1}', new List<Object>{ value, 1.50 }));
    }
}
