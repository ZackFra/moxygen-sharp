@IsTest
private class P2CovListBadCast {
    @IsTest
    static void check() {
        List<SObject> s = new List<Account>();
        { Boolean thrown_ = false; try { List<Contact> c = (List<Contact>) s; } catch (TypeException ex_) { thrown_ = true; } Assert.isTrue(thrown_, 'expected TypeException: List<Contact> c = (List<Contact>) s;'); }
    }
}
