@IsTest
private class P2RunSetting {
    @IsTest
    static void check() {
        User u = mk('one', 'GMT');
        insert new Hier__c(SetupOwnerId = UserInfo.getOrganizationId(), Val__c = 'org');
        insert new Hier__c(SetupOwnerId = u.Id, Val__c = 'usr');
        Assert.areEqual('org', Hier__c.getInstance().Val__c, '\'org\' ;; Hier__c.getInstance().Val__c');
        System.runAs(u) { Assert.areEqual('usr', Hier__c.getInstance().Val__c, '\'usr\' ;; Hier__c.getInstance().Val__c'); }
    }

    static User mk(String n, String tz) {
        User u = new User(LastName = n, Alias = n, Email = n + '@example.com', Username = n + '.p2probe@example.com.p2',
            TimeZoneSidKey = tz, LocaleSidKey = 'en_US', EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US', ProfileId = UserInfo.getProfileId());
        System.runAs(new User(Id = UserInfo.getUserId())) { insert u; }
        return u;
    }
}
