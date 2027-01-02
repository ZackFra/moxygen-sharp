@IsTest
private class CoverageWide19MTest {
    static String keys(SObject row) {
        return String.join(new List<String>(row.getPopulatedFieldsAsMap().keySet()), ',');
    }

    static Account seed() {
        Account a = new Account(Name = 'Order', Phone = '1', Site = 's');
        insert a;
        insert new Contact(LastName = 'Kid', Email = 'kid@example.com', AccountId = a.Id);
        return a;
    }

    @IsTest static void fieldsFollowSelectOrder() {
        Account a = seed();
        Account q = [SELECT Site, Phone FROM Account WHERE Id = :a.Id];
        Assert.areEqual('Site,Phone,Id', keys(q));
        Assert.areEqual('Account:{Site=s, Phone=1, Id=' + a.Id + '}', String.valueOf(q));
        Assert.isTrue(JSON.serialize(q).contains('"Site":"s","Phone":"1","Id"'), JSON.serialize(q));
        Assert.areEqual('Site,Phone,Id', keys(q.clone(true)));
        q.Fax = '3';
        Assert.areEqual('Site,Phone,Id,Fax', keys(q));
        Assert.areEqual('Site,Id,Phone', keys([SELECT Site, Id, Phone FROM Account WHERE Id = :a.Id]));
        Assert.areEqual('Site,Phone,Id', keys([SELECT x.Site, x.Phone FROM Account x WHERE x.Id = :a.Id]));
        Assert.areEqual('Site,CreatedDate,Id', keys([SELECT Site, FORMAT(CreatedDate) FROM Account WHERE Id = :a.Id]));
    }

    @IsTest static void relatedRowsKeepTheirOrder() {
        Account a = seed();
        Contact c = [SELECT Account.Name, LastName FROM Contact];
        Assert.areEqual('AccountId,LastName,Id,Account', keys(c));
        Account q = [SELECT Site, (SELECT LastName, Email FROM Contacts), Phone FROM Account WHERE Id = :a.Id];
        Assert.areEqual('Site,Id,Phone,Contacts', keys(q));
        Assert.areEqual('AccountId,Id,LastName,Email', keys(q.Contacts[0]));
        Assert.areEqual(a.Id, q.Contacts[0].getPopulatedFieldsAsMap().get('AccountId'));
        update q.Contacts;
    }

    @IsTest static void activitiesListOnlySelectedFields() {
        Account a = seed();
        Task t = new Task(Subject = 's', WhatId = a.Id); insert t;
        Assert.areEqual('Subject,WhatId,Id', keys([SELECT Subject, WhatId FROM Task WHERE Id = :t.Id]));
        Assert.areEqual('Subject,AccountId,Id', keys([SELECT Subject, AccountId FROM Task WHERE Id = :t.Id]));
    }

    @IsTest static void runningUserHasRequiredFields() {
        User u = [SELECT EmailEncodingKey, CommunityNickname, DigestFrequency FROM User WHERE Id = :UserInfo.getUserId()];
        Assert.areEqual('UTF-8', u.EmailEncodingKey);
        Assert.isNotNull(u.CommunityNickname);
        Assert.areEqual('D', u.DigestFrequency);
    }
}
