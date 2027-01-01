@IsTest
private class P2SoslNoFixed {
    @IsTest
    static void check() {
        insert new Account(Name = 'Zebra');
        List<List<SObject>> r = [FIND 'Zebra' RETURNING Account(Id)];
        Assert.areEqual(0, r[0].size(), '0 ;; r[0].size()');
    }
}
