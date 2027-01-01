@IsTest
private class P2TstInvocable {
    @IsTest
    static void check() {
        Assert.areEqual('X', Inv.run(new List<String>{'x'})[0], '\'X\' ;; Inv.run(new List<String>{\'x\'})[0]');
    }
}
