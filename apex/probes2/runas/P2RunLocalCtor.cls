@IsTest
private class P2RunLocalCtor {
    @IsTest
    static void check() {
        User u = mk('one', 'Asia/Tokyo');
        System.runAs(u) { Assert.areEqual(3, Datetime.newInstance(2024, 1, 1, 12, 0, 0).hourGmt(), '3 ;; Datetime.newInstance(2024, 1, 1, 12, 0, 0).hourGmt()'); }
    }

    static User mk(String n, String tz) {
        User u = new User(LastName = n, Alias = n, Email = n + '@example.com', Username = n + '.p2probe@example.com.p2',
            TimeZoneSidKey = tz, LocaleSidKey = 'en_US', EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US', ProfileId = UserInfo.getProfileId());
        System.runAs(new User(Id = UserInfo.getUserId())) { insert u; }
        return u;
    }
}
