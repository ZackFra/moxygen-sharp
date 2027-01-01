@IsTest
private class P2SoqlOwner {
    @IsTest
    static void check() {
        insert new Account(Name = 'x');
        Account r = [SELECT Owner.Username, CreatedBy.Id, LastModifiedBy.Username FROM Account];
        Assert.areEqual(UserInfo.getUserName(), r.Owner.Username, 'UserInfo.getUserName() ;; r.Owner.Username');
        Assert.areEqual(UserInfo.getUserId(), r.CreatedBy.Id, 'UserInfo.getUserId() ;; r.CreatedBy.Id');
        Assert.areEqual(UserInfo.getUserName(), r.LastModifiedBy.Username, 'UserInfo.getUserName() ;; r.LastModifiedBy.Username');
    }
}
