@IsTest
private class P2CovListBadAdd {
    @IsTest
    static void check() {
        List<SObject> s = new List<Account>();
        { Boolean thrown_ = false; try { s.add(new Contact(LastName = 'c')); } catch (TypeException ex_) { thrown_ = true; } Assert.isTrue(thrown_, 'expected TypeException: s.add(new Contact(LastName = \'c\'));'); }
    }
}
