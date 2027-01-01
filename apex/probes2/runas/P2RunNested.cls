@IsTest
private class P2RunNested {
    @IsTest
    static void check() {
        User u = mk('one', 'GMT');
        User v = mk('two', 'GMT');
        System.runAs(u) {
        System.runAs(v) { Assert.areEqual(v.Id, UserInfo.getUserId(), 'v.Id ;; UserInfo.getUserId()'); }
        Assert.areEqual(u.Id, UserInfo.getUserId(), 'u.Id ;; UserInfo.getUserId()');
        }
    }

    static User mk(String n, String tz) {
        User u = new User(LastName = n, Alias = n, Email = n + '@example.com', Username = n + '.p2probe@example.com.p2',
            TimeZoneSidKey = tz, LocaleSidKey = 'en_US', EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US', ProfileId = UserInfo.getProfileId());
        System.runAs(new User(Id = UserInfo.getUserId())) { insert u; }
        return u;
    }
}
