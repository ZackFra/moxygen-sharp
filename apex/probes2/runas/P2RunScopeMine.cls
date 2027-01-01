@IsTest
private class P2RunScopeMine {
    @IsTest
    static void check() {
        User u = mk('one', 'GMT');
        insert new Account(Name = 'mine');
        System.runAs(u) {
        insert new Account(Name = 'theirs');
        List<Account> r = [SELECT Name FROM Account USING SCOPE mine];
        Assert.areEqual(1, r.size(), '1 ;; r.size()');
        Assert.areEqual('theirs', r[0].Name, '\'theirs\' ;; r[0].Name');
        }
    }

    static User mk(String n, String tz) {
        User u = new User(LastName = n, Alias = n, Email = n + '@example.com', Username = n + '.p2probe@example.com.p2',
            TimeZoneSidKey = tz, LocaleSidKey = 'en_US', EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US', ProfileId = UserInfo.getProfileId());
        System.runAs(new User(Id = UserInfo.getUserId())) { insert u; }
        return u;
    }
}
