@IsTest
private class CoverageWide18MTest {
    @IsTest
    static void heapGrows() {
        Integer before = Limits.getHeapSize();
        Assert.isTrue(before > 0);
        List<Account> rows = new List<Account>();
        for (Integer i = 0; i < 50; i++) rows.add(new Account(Name = 'n' + i));
        insert rows;
        Assert.isTrue(Limits.getHeapSize() > before);
        Assert.isTrue(Limits.getHeapSize() < Limits.getLimitHeapSize());
    }

    @IsTest
    static void orgDomain() {
        String host = Url.getOrgDomainUrl().getHost();
        Assert.isTrue(host.endsWith('.my.salesforce.com'), host);
        Assert.areEqual(DomainCreator.getOrgMyDomainHostname(), host);
    }

    @IsTest
    static void notificationTypes() {
        CustomNotificationType t = [SELECT DeveloperName, IsDeleted, Desktop, CreatedDate FROM CustomNotificationType WHERE IsDeleted = false AND DeveloperName = 'Wide5B_Alert'];
        Assert.isFalse(t.IsDeleted);
        Assert.isNotNull(t.CreatedDate);
    }
}
