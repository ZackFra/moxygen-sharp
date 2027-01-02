@IsTest
private class CoverageWide18BTest {
    static Integer lim = 1;

    static String err(String soql) {
        try { Database.query(soql); } catch (QueryException e) { return e.getMessage(); }
        return 'ok';
    }

    @IsTest
    static void unsetCheckboxesReadFalse() {
        Contact c = new Contact();
        Assert.isFalse(c.DoNotCall);
        Assert.isNull(c.get('DoNotCall'));
        Assert.isFalse(c.isSet('DoNotCall'));
        Assert.isFalse(new Contact(DoNotCall = null).DoNotCall);
        Assert.isFalse(new Account().StdFlag__c);
        Assert.isFalse(new Invoice__c().Rush__c);
        Assert.isNotNull([SELECT EmailEncodingKey FROM User WHERE Id = :UserInfo.getUserId()].EmailEncodingKey);
    }

    @IsTest
    static void activityAccountStaysInDatabase() {
        Account a = new Account(Name = 'Zq');
        insert a;
        Task t = new Task(Subject = 's', WhatId = a.Id);
        insert t;
        Assert.isNull(t.AccountId);
        Assert.areEqual(a.Id, [SELECT AccountId FROM Task WHERE Id = :t.Id].AccountId);
    }

    @IsTest
    static void unknownRelationshipsFailWithoutRows() {
        Assert.isTrue(err('SELECT Nope.Name FROM Account').startsWith('Didn\'t understand relationship \'Nope\' in field path.'));
        Assert.isTrue(err('SELECT (SELECT Id FROM Nope) FROM Account').startsWith('Didn\'t understand relationship \'Nope\' in FROM part of query call.'));
        Assert.isTrue(err('SELECT Id FROM Account WHERE Nope.Name = \'a\'').startsWith('Didn\'t understand relationship'));
        Assert.isTrue(err('SELECT Wide18BNope__r.Name FROM Wide16B__c').startsWith('Didn\'t understand relationship'));
        Assert.isTrue(err('SELECT (SELECT Id FROM Wide18BNopes__r) FROM Wide16B__c').startsWith('Didn\'t understand relationship'));
        Assert.areEqual('ok', err('SELECT Owner.Name, L__r.Name, (SELECT Id FROM Wide16BL__r), (SELECT Id FROM Notes) FROM Wide16B__c'));
        Assert.areEqual('ok', err('SELECT Parent.Owner.Name, (SELECT Id FROM Contacts), (SELECT Id FROM Histories) FROM Account'));
    }

    @IsTest
    static void unresolvedBindsFail() {
        Assert.areEqual('Variable does not exist: missing18', err('SELECT Id FROM Account LIMIT :missing18'));
        Assert.areEqual('Variable does not exist: missing18', err('SELECT COUNT(Id) FROM Account WHERE Name = :missing18'));
        try {
            Database.countQuery('SELECT COUNT() FROM Account LIMIT :missing18');
            Assert.fail('expected an error');
        } catch (QueryException e) {
            Assert.areEqual('Variable does not exist: missing18', e.getMessage());
        }
        Integer n = 1;
        Assert.areEqual(0, Database.query('SELECT Id FROM Account LIMIT :n').size());
        Assert.areEqual(0, Database.query('SELECT Id FROM Account LIMIT :lim').size());
    }

    @IsTest
    static void decimalFieldsCannotBeGrouped() {
        Assert.areEqual('field \'Amount\' can not be grouped in a query call', err('SELECT Amount, COUNT(Id) FROM Opportunity GROUP BY Amount'));
        Assert.areEqual('field \'N__c\' can not be grouped in a query call', err('SELECT N__c, COUNT(Id) FROM Wide16B__c GROUP BY N__c'));
        Assert.areEqual('ok', err('SELECT NumberOfEmployees, COUNT(Id) FROM Account GROUP BY NumberOfEmployees'));
    }

    @IsTest
    static void recalculatesQueriedRows() {
        Wide16B__c r = new Wide16B__c(Name = 'a', N__c = 3);
        insert r;
        Wide16B__c s = [SELECT N__c FROM Wide16B__c WHERE Id = :r.Id];
        Formula.recalculateFormulas(new List<SObject>{ s });
        Assert.areEqual('6.00', String.valueOf(s.get('F__c')));
        Wide16B__c bare = [SELECT Id FROM Wide16B__c WHERE Id = :r.Id];
        Formula.recalculateFormulas(new List<SObject>{ bare });
        Assert.areEqual('6', String.valueOf(bare.get('F__c')));
    }

    @IsTest
    static void textFormOmitsRelatedRecords() {
        Account a = new Account(Name = 'Zq');
        insert a;
        Contact c = new Contact(LastName = 'Zc', AccountId = a.Id);
        insert c;
        String text = String.valueOf([SELECT LastName, Account.Name FROM Contact WHERE Id = :c.Id]);
        Assert.isTrue(text.contains('AccountId='));
        Assert.isFalse(text.contains('Zq'));
        Assert.areEqual('Contact:{LastName=Zc}', String.valueOf((Contact) JSON.deserialize('{"LastName":"Zc","Account":{"Name":"Zq"}}', Contact.class)));
    }
}
