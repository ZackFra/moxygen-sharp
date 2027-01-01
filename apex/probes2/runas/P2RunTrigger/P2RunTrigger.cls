@IsTest
private class P2RunTrigger {
    @IsTest
    static void check() {
        User u = mk('one', 'GMT');
        System.runAs(u) { insert new Account(Name = 'x'); }
        Assert.areEqual(u.Username, [SELECT Description FROM Account].Description, 'u.Username ;; [SELECT Description FROM Account].Description');
    }

    static User mk(String n, String tz) {
        User u = new User(LastName = n, Alias = n, Email = n + '@example.com', Username = n + '.p2probe@example.com.p2',
            TimeZoneSidKey = tz, LocaleSidKey = 'en_US', EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US', ProfileId = UserInfo.getProfileId());
        System.runAs(new User(Id = UserInfo.getUserId())) { insert u; }
        return u;
    }
}
