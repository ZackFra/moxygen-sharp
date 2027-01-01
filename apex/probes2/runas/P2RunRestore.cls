@IsTest
private class P2RunRestore {
    @IsTest
    static void check() {
        Id me = UserInfo.getUserId();
        User u = mk('one', 'GMT');
        try { System.runAs(u) { throw new IllegalArgumentException('x'); } } catch (IllegalArgumentException e) { }
        Assert.areEqual(me, UserInfo.getUserId(), 'me ;; UserInfo.getUserId()');
    }

    static User mk(String n, String tz) {
        User u = new User(LastName = n, Alias = n, Email = n + '@example.com', Username = n + '.p2probe@example.com.p2',
            TimeZoneSidKey = tz, LocaleSidKey = 'en_US', EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US', ProfileId = UserInfo.getProfileId());
        System.runAs(new User(Id = UserInfo.getUserId())) { insert u; }
        return u;
    }
}
