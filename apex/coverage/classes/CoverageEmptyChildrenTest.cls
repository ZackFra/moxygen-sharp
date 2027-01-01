@IsTest
private class CoverageEmptyChildrenTest {
    @IsTest
    static void unsetChildrenReadAsEmpty() {
        Account a = new Account();
        Assert.isTrue(a.Contacts.isEmpty());
        Assert.isNull(a.getSObjects('Contacts'));
        Assert.areEqual(0, a.Nodes__r.size());
        Assert.areEqual(0, new CoverageNode__c().Downs__r.size());
        for (CoverageMetaLink__mdt link : new CoverageMeta__mdt().ParentLinks__r) Assert.fail('unexpected child');
    }
}
