@IsTest
private class P2RunZone {
    @IsTest
    static void check() {
        User u = mk('one', 'Asia/Tokyo');
        System.runAs(u) {
        Assert.areEqual('Asia/Tokyo', UserInfo.getTimeZone().getID(), '\'Asia/Tokyo\' ;; UserInfo.getTimeZone().getID()');
        Assert.areEqual(9, Datetime.newInstanceGmt(2024, 1, 1, 0, 0, 0).hour(), '9 ;; Datetime.newInstanceGmt(2024, 1, 1, 0, 0, 0).hour()');
        Assert.areEqual(3, Datetime.newInstanceGmt(2024, 1, 1, 18, 0, 0).hour(), '3 ;; Datetime.newInstanceGmt(2024, 1, 1, 18, 0, 0).hour()');
        Assert.areEqual(2, Datetime.newInstanceGmt(2024, 1, 1, 18, 0, 0).day(), '2 ;; Datetime.newInstanceGmt(2024, 1, 1, 18, 0, 0).day()');
        }
    }

    static User mk(String n, String tz) {
        User u = new User(LastName = n, Alias = n, Email = n + '@example.com', Username = n + '.p2probe@example.com.p2',
            TimeZoneSidKey = tz, LocaleSidKey = 'en_US', EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US', ProfileId = UserInfo.getProfileId());
        System.runAs(new User(Id = UserInfo.getUserId())) { insert u; }
        return u;
    }
}
