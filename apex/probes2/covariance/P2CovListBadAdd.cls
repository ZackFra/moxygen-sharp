@IsTest
private class P2CovListBadAdd {
    @IsTest
    static void check() {
        List<SObject> s = new List<Account>();
        { Boolean thrownFlag = false; try { s.add(new Contact(LastName = 'c')); } catch (TypeException caughtEx) { thrownFlag = true; } Assert.isTrue(thrownFlag, 'expected TypeException: s.add(new Contact(LastName = \'c\'));'); }
    }
}
