@IsTest
private class P2RunIdentity {
    @IsTest
    static void check() {
        Id me = UserInfo.getUserId();
        User u = mk('one', 'GMT');
        System.runAs(u) {
        Assert.areEqual(u.Id, UserInfo.getUserId(), 'u.Id ;; UserInfo.getUserId()');
        Assert.areEqual(u.Username, UserInfo.getUserName(), 'u.Username ;; UserInfo.getUserName()');
        Assert.areEqual('one', UserInfo.getLastName(), '\'one\' ;; UserInfo.getLastName()');
        }
        Assert.areEqual(me, UserInfo.getUserId(), 'me ;; UserInfo.getUserId()');
    }

    static User mk(String n, String tz) {
        User u = new User(LastName = n, Alias = n, Email = n + '@example.com', Username = n + '.p2probe@example.com.p2',
            TimeZoneSidKey = tz, LocaleSidKey = 'en_US', EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US', ProfileId = UserInfo.getProfileId());
        System.runAs(new User(Id = UserInfo.getUserId())) { insert u; }
        return u;
    }
}
