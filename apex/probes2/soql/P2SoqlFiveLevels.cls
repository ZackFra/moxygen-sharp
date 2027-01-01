@IsTest
private class P2SoqlFiveLevels {
    @IsTest
    static void check() {
        Account prev;
        for (Integer i = 0; i < 6; i++) { Account n = new Account(Name = 'L' + i, ParentId = prev?.Id); insert n; prev = n; }
        Account r = [SELECT Parent.Parent.Parent.Parent.Parent.Name FROM Account WHERE Name = 'L5'];
        Assert.areEqual('L0', r.Parent.Parent.Parent.Parent.Parent.Name, '\'L0\' ;; r.Parent.Parent.Parent.Parent.Parent.Name');
    }
}
