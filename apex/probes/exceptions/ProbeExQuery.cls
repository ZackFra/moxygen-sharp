@IsTest
private class ProbeExQuery {
    @IsTest
    static void check() {
        Boolean hit = false;
        try { Account a = [SELECT Id FROM Account WHERE Name = 'no-such-account']; } catch (QueryException e) { hit = true; }
        Assert.isTrue(hit, 'isTrue(hit)');
    }
}
