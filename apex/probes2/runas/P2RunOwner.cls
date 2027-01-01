@IsTest
private class P2RunOwner {
    @IsTest
    static void check() {
        User u = mk('one', 'GMT');
        System.runAs(u) { insert new Account(Name = 'x'); }
        Account a = [SELECT OwnerId, CreatedById, LastModifiedById FROM Account];
        Assert.areEqual(u.Id, a.OwnerId, 'u.Id ;; a.OwnerId');
        Assert.areEqual(u.Id, a.CreatedById, 'u.Id ;; a.CreatedById');
        Assert.areEqual(u.Id, a.LastModifiedById, 'u.Id ;; a.LastModifiedById');
    }

    static User mk(String n, String tz) {
        User u = new User(LastName = n, Alias = n, Email = n + '@example.com', Username = n + '.p2probe@example.com.p2',
            TimeZoneSidKey = tz, LocaleSidKey = 'en_US', EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US', ProfileId = UserInfo.getProfileId());
        System.runAs(new User(Id = UserInfo.getUserId())) { insert u; }
        return u;
    }
}
