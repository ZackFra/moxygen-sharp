@IsTest
private class P2RunCurrent {
    @IsTest
    static void check() {
        System.runAs(new User(Id = UserInfo.getUserId())) { Assert.areEqual(UserInfo.getProfileId(), [SELECT ProfileId FROM User WHERE Id = :UserInfo.getUserId()].ProfileId, 'UserInfo.getProfileId() ;; [SELECT ProfileId FROM User WHERE Id = :UserInfo.getUserId()].ProfileId'); }
    }

    static User mk(String n, String tz) {
        User u = new User(LastName = n, Alias = n, Email = n + '@example.com', Username = n + '.p2probe@example.com.p2',
            TimeZoneSidKey = tz, LocaleSidKey = 'en_US', EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US', ProfileId = UserInfo.getProfileId());
        System.runAs(new User(Id = UserInfo.getUserId())) { insert u; }
        return u;
    }
}
