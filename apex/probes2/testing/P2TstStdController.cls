@IsTest
private class P2TstStdController {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'x');
        insert a;
        ApexPages.StandardController sc = new ApexPages.StandardController(a);
        Assert.areEqual(a.Id, sc.getId(), 'a.Id ;; sc.getId()');
        Assert.areEqual('x', ((Account) sc.getRecord()).Name, '\'x\' ;; ((Account) sc.getRecord()).Name');
    }
}
