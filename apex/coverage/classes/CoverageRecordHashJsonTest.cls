@IsTest
private class CoverageRecordHashJsonTest {
    class Kids {
        final List<SObject> records;
        final Boolean done = true;
        final Integer totalSize;
        Kids(List<SObject> records) { this.records = records; this.totalSize = records.size(); }
    }

    @IsTest
    static void hashFollowsContent() {
        Object a = new Account(Name = 'a', NumberOfEmployees = 1);
        Object b = new Account(Name = 'b', NumberOfEmployees = 1);
        Object c = new Account(NumberOfEmployees = 1, Name = 'a');
        Assert.areNotEqual(a.hashCode(), b.hashCode());
        Assert.areEqual(a.hashCode(), c.hashCode());
    }

    @IsTest
    static void childrenThroughJson() {
        String name;
        for (ChildRelationship rel : CoverageMeta__mdt.SObjectType.getDescribe(SObjectDescribeOptions.FULL).getChildRelationships()) {
            if (rel.getChildSObject() == CoverageMetaLink__mdt.SObjectType) name = rel.getRelationshipName();
        }
        Assert.areEqual('ParentLinks__r', name);
        CoverageMeta__mdt meta = new CoverageMeta__mdt();
        meta.DeveloperName = null;
        String body = JSON.serialize(meta).removeEnd('}') + ',"' + name + '" : ' + JSON.serialize(new Kids(new List<CoverageMetaLink__mdt>{ new CoverageMetaLink__mdt(DeveloperName = 'k') })) + '}';
        CoverageMeta__mdt back = (CoverageMeta__mdt) JSON.deserialize(body, CoverageMeta__mdt.class);
        Assert.areEqual(1, back.ParentLinks__r.size(), body);
        Assert.areEqual('k', back.ParentLinks__r[0].DeveloperName);
    }

    @IsTest
    static void emptyDynamicQueryKeepsType() {
        Assert.areEqual(CoveragePrefix__c.SObjectType, Database.query('SELECT Id FROM CoveragePrefix__c').getSObjectType());
    }

    @IsTest
    static void datetimeParsingAndText() {
        Assert.areEqual(1577872800000L, Datetime.valueOfGmt('2020-01-01 10:00:00.5').getTime());
        Assert.areEqual(Datetime.newInstance(2020, 1, 1, 10, 0, 0), Datetime.valueOf('2020-01-01 10:00:00'));
        for (String bad : new List<String>{ '2020-01-01', '2020-01-01T10:00:00', '2020-01-01 10:00' }) {
            Boolean failed = false;
            try { Datetime.valueOf(bad); } catch (TypeException e) { failed = true; }
            Assert.isTrue(failed, bad);
        }
        Object flag = true;
        Assert.areEqual('true', String.valueOf(flag));
        Object t = Time.newInstance(1, 2, 3, 4);
        Assert.areEqual('01:02:03.004Z', String.valueOf(t));
        Assert.areEqual('x01:02:03.004Z', 'x' + Time.newInstance(1, 2, 3, 4));
    }

    class Holder {
        final transient Account held;
        Holder(Account a) { this.held = a; }
        Boolean below(Integer n) { return this.held.AnnualRevenue < n; }
        Decimal limitOr(Decimal fallback) { return this.held.AnnualRevenue != null && this.held.AnnualRevenue <= 5 ? this.held.AnnualRevenue : fallback; }
    }

    @IsTest
    static void nullInstanceFieldReadsAsNull() {
        Assert.areEqual(7, new Holder(null).limitOr(7));
        Assert.isFalse(new Holder(null).below(7));
        Assert.areEqual(3, new Holder(new Account(AnnualRevenue = 3)).limitOr(7));
    }

    @IsTest
    static void ownerlessSettingIsOrgDefault() {
        upsert new CoverageSetting__c(Enabled__c = true, Flag__c = 'On');
        Assert.isTrue(CoverageSetting__c.getInstance().Enabled__c);
        Assert.areEqual('On', CoverageSetting__c.getOrgDefaults().Flag__c);
    }
}
