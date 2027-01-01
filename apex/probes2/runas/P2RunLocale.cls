@IsTest
private class P2RunLocale {
    @IsTest
    static void check() {
        User u = mk('one', 'GMT');
        System.runAs(u) {
        Assert.areEqual('en_US', UserInfo.getLocale(), '\'en_US\' ;; UserInfo.getLocale()');
        Assert.areEqual('en_US', UserInfo.getLanguage(), '\'en_US\' ;; UserInfo.getLanguage()');
        Assert.areEqual('one@example.com', UserInfo.getUserEmail(), '\'one@example.com\' ;; UserInfo.getUserEmail()');
        Assert.areEqual('Standard', UserInfo.getUserType(), '\'Standard\' ;; UserInfo.getUserType()');
        }
    }

    static User mk(String n, String tz) {
        User u = new User(LastName = n, Alias = n, Email = n + '@example.com', Username = n + '.p2probe@example.com.p2',
            TimeZoneSidKey = tz, LocaleSidKey = 'en_US', EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US', ProfileId = UserInfo.getProfileId());
        System.runAs(new User(Id = UserInfo.getUserId())) { insert u; }
        return u;
    }
}
