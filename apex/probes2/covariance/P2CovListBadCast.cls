@IsTest
private class P2CovListBadCast {
    @IsTest
    static void check() {
        List<SObject> s = new List<Account>();
        { Boolean thrownFlag = false; try { List<Contact> c = (List<Contact>) s; } catch (TypeException ex_) { thrownFlag = true; } Assert.isTrue(thrownFlag, 'expected TypeException: List<Contact> c = (List<Contact>) s;'); }
    }
}
